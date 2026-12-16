using System.Collections.Immutable;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Population;
using Meitou.Simulation.Trading;

namespace HouseOfPancakes;

/// <summary>
/// The mod's world state (docs/house-of-pancakes.md): the save's recipe book and the recipe each stove is set to. Changes come in as commands
/// from the windows, so every one lands between ticks and is saved with the world; the windows read the <see cref="View"/> published after each.
/// It runs the Cook, Seat Guests and Serve Tables jobs and the guests, and prices dishes by their recipe. <paramref name="dishBase"/> is the
/// Dish record's own trade value, which a dish's price is scaled from (0: prices left alone); <paramref name="data"/> the world's population
/// data guests are sent from (null: no guests come, as in tests of the kitchen alone).
/// </summary>
public sealed class PancakesSystem(
    IngredientCatalogue catalogue, long dishBase = 0, PopulationData? data = null, RngPurpose purpose = default, Decorations? decorations = null)
    : ITickSystem, IModSaveData, IStateHashed, IChooserOwner, ITradePriceFilter
{
    /// <summary>
    /// How often the cooks are walked on, in ticks.
    /// </summary>
    public const int CheckEveryTicks = 30;

    /// <summary>
    /// The Cook job's errands, made on first use (they plan through this system).
    /// </summary>
    Cooks? _cooks;

    /// <summary>
    /// The Seat Guests job.
    /// </summary>
    readonly Stewards _stewards = new();

    /// <summary>
    /// The guests, made on first use (they are seated by the stewards).
    /// </summary>
    Dining? _dining;

    /// <summary>
    /// The Serve Tables job, made on first use (it serves the guests).
    /// </summary>
    Servers? _servers;

    /// <summary>
    /// The squad meals, made on first use (they share the guests' tables).
    /// </summary>
    Meals? _meals;

    /// <summary>
    /// The work bars shown over cooks.
    /// </summary>
    readonly WorkBars _bars = new();

    /// <summary>
    /// Keeps the dishes under heat lamps fresh longer.
    /// </summary>
    readonly HeatLamps _lamps = new();

    /// <summary>
    /// The latest tick seen, which an order is noted at.
    /// </summary>
    long _tick;

    /// <summary>
    /// Whether the book changed outside a command (a dish cooked), so the view is published at the next step.
    /// </summary>
    bool _dirty;

    /// <summary>
    /// What each Welcome stand's base holds of every ingredient, by stand site id (counted each slow step).
    /// </summary>
    ImmutableDictionary<string, ImmutableDictionary<string, int>> _stock = ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty;

    /// <summary>
    /// What each guest waits for, by character (made each slow step).
    /// </summary>
    ImmutableDictionary<CharacterId, GuestWait> _waits = ImmutableDictionary<CharacterId, GuestWait>.Empty;

    /// <summary>
    /// The bars of each stand and dining table, by site id (made each slow step).
    /// </summary>
    ImmutableDictionary<string, ImmutableArray<DiningRow>> _rows = ImmutableDictionary<string, ImmutableArray<DiningRow>>.Empty;

    /// <summary>
    /// The stoves' Cook lines as last published.
    /// </summary>
    ImmutableDictionary<string, string> _cookLines = ImmutableDictionary<string, string>.Empty;

    /// <summary>
    /// The dishes on the tables as last published.
    /// </summary>
    ImmutableArray<Plate> _plates = [];

    /// <summary>
    /// The guest kinds the debug row asked for, sent at the next slow step.
    /// </summary>
    readonly List<string> _sends = [];

    /// <summary>
    /// The save format's version: 1 the recipe book and the stoves, 2 adds the Serving Menu, 3 its largest group and the guests, 4 its groups a
    /// day and the guests' orders and meals, 5 the guests' chairs, 6 the squad meals.
    /// </summary>
    const byte Version = 6;

    /// <summary>
    /// The recipe key each stove (by site id) is set to.
    /// </summary>
    readonly Dictionary<string, string> _stoves = new(StringComparer.Ordinal);

    /// <summary>
    /// The ingredients of the loaded data.
    /// </summary>
    public IngredientCatalogue Catalogue { get; } = catalogue;

    /// <summary>
    /// The Serving Menu.
    /// </summary>
    public ServingMenu Menu { get; } = new();

    /// <summary>
    /// The save's recipe book.
    /// </summary>
    public RecipeBook Book { get; } = new();

    /// <summary>
    /// The world's seed, which names its recipes (0 until the first tick).
    /// </summary>
    public ulong Seed { get; private set; }

    /// <summary>
    /// What the windows read on the host's thread: published after each change, never changed in place.
    /// </summary>
    public KitchenView View { get; private set; } = KitchenView.Empty;

    /// <summary>
    /// The Cook job.
    /// </summary>
    public Cooks CookJobs => _cooks ??= new Cooks(new CookPlan(this));

    /// <summary>
    /// The Seat Guests job.
    /// </summary>
    public Stewards StewardJobs => _stewards;

    /// <summary>
    /// The guests.
    /// </summary>
    public Dining Guests => _dining ??= new Dining(data, purpose, _stewards, new DiningKitchen(Catalogue, NameOf, Ordered), decorations);

    /// <summary>
    /// The Serve Tables job.
    /// </summary>
    public Servers ServerJobs => _servers ??= new Servers(() => Guests);

    /// <summary>
    /// The squad meals.
    /// </summary>
    public Meals SquadMeals => _meals ??= Guests.Meals = new Meals(Guests, NameOf, purpose);

    /// <summary>
    /// The recipe key a stove is set to, or null.
    /// </summary>
    public string? StoveRecipe(string site) => _stoves.GetValueOrDefault(site);

    /// <summary>
    /// How many extras of a recipe stoves' cooks keep ready: its book entry's, else the default.
    /// </summary>
    public int Extras(string key) => Book.Find(key)?.Extras ?? RecipeBook.DefaultExtras;

    /// <inheritdoc />
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _tick = world.Tick;
        bool fresh = Seed != world.Seed;
        Seed = world.Seed;
        bool changed = false;
        foreach (var command in commands)
        {
            if (command is SquadMealCommand meal) SquadMeals.Ask(world, meal.Table, meal.Diners);
            else changed |= Apply(command);
        }

        if (changed || fresh) Publish();
    }

    /// <inheritdoc />
    public void Register(ChooserRegistry chooser)
    {
        chooser.Jobs(Cooks.Type, CookJobs);
        chooser.Jobs(Stewards.Type, _stewards);
        chooser.Jobs(Servers.Type, ServerJobs);
        chooser.Goal(Dining.Row, Guests);
        chooser.Goal(Meals.Row, SquadMeals);
    }

    /// <inheritdoc />
    public void SlowWorld(World world)
    {
        if (world.Tick % CheckEveryTicks != 0) return;

        _lamps.Step(world);
        CookJobs.Step(world);
        _bars.Show(world, CookJobs.Bars(world));
        _stewards.Step(world);
        SendQueued(world);
        Chairs.KeepPrivate(world);
        Guests.Step(world, Menu, PancakesSettings.Current);
        ServerJobs.Step(world, Menu, PancakesSettings.Current);
        SquadMeals.Step(world);
        _waits = Guests.Waits(world);
        _rows = Guests.Rows(world).SetItems(MealRows(world));
        _stock = StandStock(world);
        _cookLines = CookLines(world);
        _plates = Plates.Of(world, Guests, SquadMeals, Catalogue);
        _tick = world.Tick;
        _dirty = false;
        Publish();
    }

    /// <summary>
    /// The bars of each dining table a squad meal holds: how many of the player's people eat there.
    /// </summary>
    IEnumerable<KeyValuePair<string, ImmutableArray<DiningRow>>> MealRows(World world) =>
        SquadMeals.Diners
            .GroupBy(d => d.Table, StringComparer.Ordinal)
            .Select(g => KeyValuePair.Create(g.Key, ImmutableArray.Create(
                new DiningRow("Eating here", $"{g.Count()} of yours", "Your people at a meal. An order of yours ends it."))));

    /// <summary>
    /// Sends the groups the debug row asked for.
    /// </summary>
    void SendQueued(World world)
    {
        foreach (string key in _sends)
        {
            var kind = GuestKinds.All.First(k => k.Key == key);
            if (Guests.SendNow(world, Menu, kind)) continue;

            world.Post($"No {kind.Name} could be sent. A Welcome stand needs a dining table near it.");
        }

        _sends.Clear();
    }

    /// <summary>
    /// Notes a dish of the recipe was cooked: it enters the book if it was never seen.
    /// </summary>
    public void Cooked(string key)
    {
        if (Book.Find(RecipeGrid.FromKey(key).Key) is null) _dirty |= See(key) is not null;
    }

    /// <summary>
    /// A recipe's name in the book, naming it now if it was never seen.
    /// </summary>
    string NameOf(string key)
    {
        var entry = See(key);
        _dirty |= entry is not null;
        return entry?.Shown ?? key;
    }

    /// <summary>
    /// Notes a guest ordered a recipe now: the stove's window lists it among the recipes ordered.
    /// </summary>
    void Ordered(string key)
    {
        if (See(key) is not { } entry) return;

        entry.LastOrdered = _tick;
        _dirty = true;
    }

    /// <inheritdoc />
    public long Price(World world, in TradeDeal deal, long price)
    {
        if (dishBase <= 0 || deal.Item is not { } item || Dishes.KeyOf(item) is not { } key) return price;

        long worth = DishValue.Worth(RecipeGrid.FromKey(key), Catalogue);
        return (long)Math.Round((double)price * worth / dishBase);
    }

    /// <summary>
    /// Applies one of the mod's commands; false for any other command.
    /// </summary>
    bool Apply(SimCommand command)
    {
        switch (command)
        {
            case SeeRecipeCommand see:
                See(see.Key);
                return true;
            case RenameRecipeCommand rename:
                if (See(rename.Key) is { } named) named.CustomName = rename.Name.Trim();
                return true;
            case FavouriteRecipeCommand favourite:
                if (See(favourite.Key) is { } starred) starred.Favourite = favourite.On;
                return true;
            case SetExtrasCommand extras:
                if (See(extras.Key) is { } kept) kept.Extras = Math.Clamp(extras.Extras, 0, RecipeBook.MostExtras);
                return true;
            case SetStoveRecipeCommand stove:
                SetStove(stove.Site, stove.Key);
                return true;
            case ApproveIngredientCommand approve:
                Menu.Approve(approve.Ingredient, approve.On);
                return true;
            case OfferDishCommand offer:
                return Offer(offer.Key, offer.On);
            case OpeningHoursCommand hours:
                Menu.SetHours(hours.OpensAt, hours.ClosesAt);
                return true;
            case LargestGroupCommand group:
                Menu.SetLargestGroup(group.Guests);
                return true;
            case GroupsPerDayCommand perDay:
                Menu.SetGroupsPerDay(perDay.Groups);
                return true;
            case SendGuestsCommand send:
                _sends.Add(send.Kind);
                return false;
            default:
                return false;
        }
    }

    /// <summary>
    /// The book's entry of a recipe key, naming it now if it was never seen; null for an empty grid.
    /// </summary>
    RecipeEntry? See(string key)
    {
        var grid = RecipeGrid.FromKey(key);
        return grid.IsEmpty ? null : Book.See(grid, Catalogue, Seed);
    }

    /// <summary>
    /// Puts a recipe on the menu (keeping it in the book) or takes it off. A recipe whose shape the menu already holds stays off it.
    /// </summary>
    bool Offer(string key, bool on)
    {
        if (!on) return Menu.Offer(RecipeGrid.FromKey(key).Key, false);
        if (ServingMenu.SameShape(Menu.Dishes, key, Catalogue) is not null) return false;

        return See(key) is { } entry && Menu.Offer(entry.Key, true);
    }

    /// <summary>
    /// Sets a stove's recipe, keeping it in the book; an empty grid clears it.
    /// </summary>
    void SetStove(string site, string key)
    {
        if (See(key) is null)
        {
            _stoves.Remove(site);
            return;
        }

        _stoves[site] = RecipeGrid.FromKey(key).Key;
    }

    /// <summary>
    /// Publishes the view the windows read.
    /// </summary>
    void Publish() => View = new KitchenView(
        Seed,
        [.. Book.Entries.Select(e => new RecipeView(e.Key, e.Shown, e.Favourite, e.LastOrdered, e.Extras))],
        _stoves.ToImmutableDictionary(StringComparer.Ordinal))
    {
        Menu = Menu.View(),
        Stock = _stock,
        Waits = _waits,
        Rows = _rows,
        CookLines = _cookLines,
        Plates = _plates,
        Tick = _tick,
    };

    /// <summary>
    /// Each player stove's Cook line (<see cref="Cooks.Status"/>), by site id.
    /// </summary>
    ImmutableDictionary<string, string> CookLines(World world) =>
        world.Buildings.All
            .Where(site => site.Record == Ids.Stove && site.Complete && !site.Destroyed && site.Owner == world.Player.Faction)
            .ToImmutableDictionary(site => site.Id, site => CookJobs.Status(world, site), StringComparer.Ordinal);

    /// <summary>
    /// The ingredients the windows list for cooking: the Serving Menu's approved ones, or every one until some are approved.
    /// </summary>
    public IEnumerable<Ingredient> Approved()
    {
        var approved = View.Menu.Approved;
        return approved.Count == 0 ? Catalogue.All : Catalogue.All.Where(i => approved.Contains(i.Id));
    }

    /// <summary>
    /// What each Welcome stand's base holds of every ingredient.
    /// </summary>
    ImmutableDictionary<string, ImmutableDictionary<string, int>> StandStock(World world)
    {
        var stock = ImmutableDictionary.CreateBuilder<string, ImmutableDictionary<string, int>>(StringComparer.Ordinal);
        foreach (var stand in world.Buildings.All.Where(s => s.Record == Ids.WelcomeStand && s.Complete && !s.Destroyed))
            stock[stand.Id] = Base.Holdings(world, stand, Catalogue);

        return stock.ToImmutable();
    }

    #region Save

    /// <inheritdoc />
    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        Book.Write(writer);
        Menu.Write(writer);
        writer.Write(_stoves.Count);
        foreach (var (site, key) in _stoves.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            writer.Write(site);
            writer.Write(key);
        }

        Guests.Write(writer);
        SquadMeals.Write(writer);
    }

    /// <inheritdoc />
    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        byte version = reader.ReadByte();
        if (version > Version) throw new InvalidDataException($"Save version {version} is newer than this mod ({Version}).");

        Book.Read(reader);
        if (version >= 2) Menu.Read(reader, group: version >= 3, perDay: version >= 4);

        _stoves.Clear();
        int stoves = reader.ReadInt32();
        for (int i = 0; i < stoves; i++) _stoves[reader.ReadString()] = reader.ReadString();

        if (version >= 3) Guests.Read(reader, Math.Min(version - 2, DiningSave.Version));   // save 3 wrote dining format 1, 4 and 5 the next ones
        if (version >= 6) SquadMeals.Read(reader);

        Publish();
    }

    /// <inheritdoc />
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Book.Count);
        foreach (var entry in Book.Entries)
        {
            hasher.Add(entry.Favourite);
            hasher.Add(entry.Extras);
        }

        hasher.Add(_stoves.Count);
        hasher.Add(CookJobs.Busy);
        hasher.Add(_stewards.OnDuty);
        hasher.Add(ServerJobs.OnDuty);
        Menu.Hash(ref hasher);
        Guests.Hash(ref hasher);
        SquadMeals.Hash(ref hasher);
    }

    #endregion
}

/// <summary>
/// What the windows read of the kitchen: the seed that names recipes, the recipe book and the stoves' recipes.
/// </summary>
public sealed record KitchenView(ulong Seed, ImmutableArray<RecipeView> Recipes, ImmutableDictionary<string, string> Stoves)
{
    /// <summary>
    /// The Serving Menu.
    /// </summary>
    public MenuView Menu { get; init; } = MenuView.Empty;

    /// <summary>
    /// What each Welcome stand's base holds of every ingredient, by stand site id.
    /// </summary>
    public ImmutableDictionary<string, ImmutableDictionary<string, int>> Stock { get; init; } =
        ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty;

    /// <summary>
    /// What each guest waits for, by character.
    /// </summary>
    public ImmutableDictionary<CharacterId, GuestWait> Waits { get; init; } = ImmutableDictionary<CharacterId, GuestWait>.Empty;

    /// <summary>
    /// The bars of each Welcome stand and dining table, by site id.
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<DiningRow>> Rows { get; init; } = ImmutableDictionary<string, ImmutableArray<DiningRow>>.Empty;

    /// <summary>
    /// What each stove's cook does, or why it does nothing, by site id.
    /// </summary>
    public ImmutableDictionary<string, string> CookLines { get; init; } = ImmutableDictionary<string, string>.Empty;

    /// <summary>
    /// The dishes on the tables, which the mod's frame draws.
    /// </summary>
    public ImmutableArray<Plate> Plates { get; init; } = [];

    /// <summary>
    /// The world's tick the view was made at.
    /// </summary>
    public long Tick { get; init; }

    /// <summary>
    /// The view before the first tick.
    /// </summary>
    public static KitchenView Empty { get; } = new(0, [], ImmutableDictionary<string, string>.Empty);

    /// <summary>
    /// The book's view of a recipe key, or null when it was never seen.
    /// </summary>
    public RecipeView? Find(string key) => Recipes.FirstOrDefault(r => r.Key == key);
}

/// <summary>
/// A recipe of the book as the windows show it.
/// </summary>
public sealed record RecipeView(string Key, string Name, bool Favourite, long LastOrdered, int Extras = RecipeBook.DefaultExtras);

/// <summary>
/// A dining table's Eat here button: the selected characters sit down there to a meal.
/// </summary>
public sealed record SquadMealCommand(string Table, ImmutableArray<CharacterId> Diners) : SimCommand;

/// <summary>
/// Keeps the recipe of this key in the book, naming it now if it was never seen.
/// </summary>
public sealed record SeeRecipeCommand(string Key) : SimCommand;

/// <summary>
/// Gives a recipe the player's own name ("" goes back to the made one).
/// </summary>
public sealed record RenameRecipeCommand(string Key, string Name) : SimCommand;

/// <summary>
/// Marks a recipe a favourite or not.
/// </summary>
public sealed record FavouriteRecipeCommand(string Key, bool On) : SimCommand;

/// <summary>
/// Sets how many extras of a recipe stoves' cooks keep ready (0 to <see cref="RecipeBook.MostExtras"/>), keeping the recipe in the book.
/// </summary>
public sealed record SetExtrasCommand(string Key, int Extras) : SimCommand;

/// <summary>
/// Sets the recipe a stove (by site id) cooks; an empty grid's key clears it.
/// </summary>
public sealed record SetStoveRecipeCommand(string Site, string Key) : SimCommand;

/// <summary>
/// Sends a group of a guest kind to the restaurant now (the debug row).
/// </summary>
public sealed record SendGuestsCommand(string Kind) : SimCommand;
