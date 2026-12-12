using System.Collections.Immutable;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Trading;

namespace HouseOfPancakes;

/// <summary>
/// The mod's world state (docs/house-of-pancakes.md): the save's recipe book and the recipe each stove is set to. Changes come in as commands
/// from the windows, so every one lands between ticks and is saved with the world; the windows read the <see cref="View"/> published after each.
/// It runs the Cook job and prices dishes by their recipe. <paramref name="dishBase"/> is the Dish record's own trade value, which a dish's price
/// is scaled from (0: prices left alone).
/// </summary>
public sealed class PancakesSystem(IngredientCatalogue catalogue, long dishBase = 0)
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
    /// The work bars shown over cooks.
    /// </summary>
    readonly WorkBars _bars = new();

    /// <summary>
    /// Whether the book changed outside a command (a dish cooked), so the view is published at the next step.
    /// </summary>
    bool _dirty;

    /// <summary>
    /// What each Welcome stand's base holds of every ingredient, by stand site id (counted each slow step).
    /// </summary>
    ImmutableDictionary<string, ImmutableDictionary<string, int>> _stock = ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty;

    /// <summary>
    /// The save format's version: 1 the recipe book and the stoves, 2 adds the Serving Menu.
    /// </summary>
    const byte Version = 2;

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
    /// The recipe key a stove is set to, or null.
    /// </summary>
    public string? StoveRecipe(string site) => _stoves.GetValueOrDefault(site);

    /// <inheritdoc />
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        bool fresh = Seed != world.Seed;
        Seed = world.Seed;
        bool changed = false;
        foreach (var command in commands) changed |= Apply(command);

        if (changed || fresh) Publish();
    }

    /// <inheritdoc />
    public void Register(ChooserRegistry chooser) => chooser.Jobs(Cooks.Type, CookJobs);

    /// <inheritdoc />
    public void SlowWorld(World world)
    {
        if (world.Tick % CheckEveryTicks != 0) return;

        CookJobs.Step(world);
        _bars.Show(world, CookJobs.Bars(world));
        _stock = StandStock(world);
        _dirty = false;
        Publish();
    }

    /// <summary>
    /// Notes a dish of the recipe was cooked: it enters the book if it was never seen.
    /// </summary>
    public void Cooked(string key)
    {
        if (Book.Find(RecipeGrid.FromKey(key).Key) is null) _dirty |= See(key) is not null;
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
    /// Puts a recipe on the menu (keeping it in the book) or takes it off.
    /// </summary>
    bool Offer(string key, bool on)
    {
        if (!on) return Menu.Offer(RecipeGrid.FromKey(key).Key, false);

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
        [.. Book.Entries.Select(e => new RecipeView(e.Key, e.Shown, e.Favourite, e.LastOrdered))],
        _stoves.ToImmutableDictionary(StringComparer.Ordinal))
    {
        Menu = Menu.View(),
        Stock = _stock,
    };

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
    }

    /// <inheritdoc />
    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        byte version = reader.ReadByte();
        if (version > Version) throw new InvalidDataException($"Save version {version} is newer than this mod ({Version}).");

        Book.Read(reader);
        if (version >= 2) Menu.Read(reader);

        _stoves.Clear();
        int stoves = reader.ReadInt32();
        for (int i = 0; i < stoves; i++) _stoves[reader.ReadString()] = reader.ReadString();

        Publish();
    }

    /// <inheritdoc />
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Book.Count);
        foreach (var entry in Book.Entries) hasher.Add(entry.Favourite);

        hasher.Add(_stoves.Count);
        hasher.Add(CookJobs.Busy);
        Menu.Hash(ref hasher);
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
public sealed record RecipeView(string Key, string Name, bool Favourite, long LastOrdered);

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
/// Sets the recipe a stove (by site id) cooks; an empty grid's key clears it.
/// </summary>
public sealed record SetStoveRecipeCommand(string Site, string Key) : SimCommand;
