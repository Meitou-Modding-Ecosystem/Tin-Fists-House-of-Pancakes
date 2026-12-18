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
    /// The Seat Guests job, made on first use (it asks the guests whether a group waits).
    /// </summary>
    Stewards? _stewards;

    /// <summary>
    /// The steward's post goal.
    /// </summary>
    readonly StewardPosts _posts = new();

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
    /// Whether the dishes in the world wait to be mended (<see cref="Dishes.Mend(World, IngredientCatalogue)"/>): set by a load.
    /// </summary>
    bool _mendDue = true;

    /// <summary>
    /// How often, in checks, the dishes are mended besides after a load: characters and buildings loaded later bring theirs.
    /// </summary>
    const int MendEveryChecks = 10;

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
    /// The open bills over the tables, as last published.
    /// </summary>
    ImmutableArray<TableBill> _tableBills = [];

    /// <summary>
    /// The guest kinds the debug row asked for, sent at the next slow step.
    /// </summary>
    readonly List<string> _sends = [];

    /// <summary>
    /// The save format's version: 1 the recipe book and the stoves, 2 adds the Serving Menu, 3 its largest group and the guests, 4 its groups a
    /// day and the guests' orders and meals, 5 the guests' chairs, 6 the squad meals, 7 a bill per stove in place of its one recipe, 8 the residents' turn.
    /// </summary>
    const byte Version = 8;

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
    /// Each stove's bill.
    /// </summary>
    public StoveBills Bills { get; } = new();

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
    public Stewards StewardJobs => _stewards ??= new Stewards(() => Guests);

    /// <summary>
    /// The guests.
    /// </summary>
    public Dining Guests => _dining ??= new Dining(data, purpose, StewardJobs, new DiningKitchen(Catalogue, NameOf, Ordered), decorations);

    /// <summary>
    /// The Serve Tables job.
    /// </summary>
    public Servers ServerJobs => _servers ??= new Servers(() => Guests);

    /// <summary>
    /// The squad meals.
    /// </summary>
    public Meals SquadMeals => _meals ??= Guests.Meals = new Meals(Guests, NameOf, purpose);

    /// <summary>
    /// A stove's bill, in order; empty when it has none.
    /// </summary>
    public IReadOnlyList<BillLine> Bill(string site) => Bills.Of(site);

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
        chooser.Jobs(Stewards.Type, StewardJobs);
        chooser.Jobs(Servers.Type, ServerJobs);
        chooser.Goal(Dining.Row, Guests);
        chooser.Goal(Meals.Row, SquadMeals);
        chooser.Goal(StewardPosts.Row, _posts);
    }

    /// <inheritdoc />
    public void SlowWorld(World world)
    {
        if (world.Tick % CheckEveryTicks != 0) return;

        MendDishes(world);
        _lamps.Step(world);
        CookJobs.Step(world);
        _bars.Show(world, CookJobs.Bars(world));
        StewardJobs.Step(world);
        _posts.Step(world);
        SendQueued(world);
        Chairs.KeepPrivate(world);
        FiefdomSeats.StandUp(world);
        Guests.Step(world, Menu, PancakesSettings.Current);
        ServerJobs.Step(world, Menu, PancakesSettings.Current);
        SquadMeals.Step(world);
        _waits = Guests.Waits(world);
        _rows = Guests.Rows(world).SetItems(MealRows(world));
        _stock = StandStock(world);
        _cookLines = CookLines(world);
        _plates = Plates.Of(world, Guests, SquadMeals, Catalogue);
        _tableBills = [.. Guests.OpenBills(world).Select(b => new TableBill(b.Table.Position, b.Worth))];
        _tick = world.Tick;
        _dirty = false;
        Publish();
    }

    /// <summary>
    /// Mends the world's dishes after a load and every <see cref="MendEveryChecks"/> checks.
    /// </summary>
    void MendDishes(World world)
    {
        if (!_mendDue && world.Tick % (CheckEveryTicks * MendEveryChecks) != 0) return;

        _mendDue = false;
        Dishes.Mend(world, Catalogue);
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
            case ToggleBillCommand toggle:
                return See(toggle.Key) is { } listed && Bills.Toggle(toggle.Site, listed.Key);
            case BillKeepCommand keep:
                return Bills.SetKeep(keep.Site, RecipeGrid.FromKey(keep.Key).Key, keep.Keep);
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
    /// Publishes the view the windows read.
    /// </summary>
    void Publish() => View = new KitchenView(
        Seed,
        [.. Book.Entries.Select(e => new RecipeView(e.Key, e.Shown, e.Favourite, e.LastOrdered))],
        Bills.View())
    {
        Menu = Menu.View(),
        Stock = _stock,
        Waits = _waits,
        Rows = _rows,
        CookLines = _cookLines,
        Plates = _plates,
        TableBills = _tableBills,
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
        Bills.Write(writer);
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

        if (version >= 7) Bills.Read(reader);
        else Bills.ReadSingle(reader);

        if (version >= 3) Guests.Read(reader, DiningFormat(version));
        if (version >= 6) SquadMeals.Read(reader);

        _mendDue = true;
        Publish();
    }

    /// <summary>
    /// The dining format a save version wrote: save 3 wrote format 1, 4 format 2, 5 to 7 format 3, 8 format 4.
    /// </summary>
    static int DiningFormat(byte version) => version >= 8 ? 4 : Math.Min(version - 2, 3);

    /// <inheritdoc />
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Book.Count);
        foreach (var entry in Book.Entries) hasher.Add(entry.Favourite);

        hasher.Add(Bills.Count);
        hasher.Add(CookJobs.Busy);
        hasher.Add(StewardJobs.OnDuty);
        hasher.Add(_posts.Count);
        hasher.Add(ServerJobs.OnDuty);
        Menu.Hash(ref hasher);
        Guests.Hash(ref hasher);
        SquadMeals.Hash(ref hasher);
    }

    #endregion
}

/// <summary>
/// What the windows read of the kitchen: the seed that names recipes, the recipe book and the stoves' bills (by site id).
/// </summary>
public sealed record KitchenView(ulong Seed, ImmutableArray<RecipeView> Recipes, ImmutableDictionary<string, ImmutableArray<BillLine>> Bills)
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
    /// What each table's open bill is worth, which the mod's labels show over it.
    /// </summary>
    public ImmutableArray<TableBill> TableBills { get; init; } = [];

    /// <summary>
    /// The world's tick the view was made at.
    /// </summary>
    public long Tick { get; init; }

    /// <summary>
    /// The view before the first tick.
    /// </summary>
    public static KitchenView Empty { get; } = new(0, [], ImmutableDictionary<string, ImmutableArray<BillLine>>.Empty);

    /// <summary>
    /// A stove's bill, empty when it has none.
    /// </summary>
    public ImmutableArray<BillLine> BillOf(string site) => Bills.GetValueOrDefault(site, []);

    /// <summary>
    /// The book's view of a recipe key, or null when it was never seen.
    /// </summary>
    public RecipeView? Find(string key) => Recipes.FirstOrDefault(r => r.Key == key);
}

/// <summary>
/// A table whose group has ordered and not yet paid: where it stands and what the orders are worth at full worth (<see cref="Dining.OpenBills"/>).
/// </summary>
public sealed record TableBill(System.Numerics.Vector3 At, long Worth);

/// <summary>
/// A recipe of the book as the windows show it.
/// </summary>
public sealed record RecipeView(string Key, string Name, bool Favourite, long LastOrdered);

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
/// Adds a recipe to the end of a stove's (by site id) bill, keeping it in the book, or takes it off when it is on it. An empty grid's key or a
/// full bill changes nothing.
/// </summary>
public sealed record ToggleBillCommand(string Site, string Key) : SimCommand;

/// <summary>
/// Sets how many of a bill line's dish a stove's cook keeps ready (0 to <see cref="StoveBills.MostKeep"/>).
/// </summary>
public sealed record BillKeepCommand(string Site, string Key, int Keep) : SimCommand;

/// <summary>
/// Sends a group of a guest kind to the restaurant now (the debug row).
/// </summary>
public sealed record SendGuestsCommand(string Kind) : SimCommand;
