using HouseOfPancakes.Kitchen;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;

namespace HouseOfPancakes.Network;

/// <summary>
/// The restaurant's commands across machines (docs/house-of-pancakes.md "Multiplayer"): each command type's codec and the check a server runs on one
/// a joined player sends. A player may change only their own faction's stoves, tables and Serving Menu; the recipe book is shared, so any player
/// may keep, name or star a recipe.
/// </summary>
public static class Commands
{
    /// <summary>
    /// The most characters a seat's selection may send at once: more than any squad.
    /// </summary>
    public const int MaxCharacters = 256;

    /// <summary>
    /// Registers every command type of the mod.
    /// </summary>
    public static void Register(ModContext context) => Register(new ContextSink(context));

    /// <summary>
    /// Hands every command type of the mod to <paramref name="sink"/>.
    /// </summary>
    public static void Register(ICommandSink sink)
    {
        Book(sink);
        Pieces(sink);
        Menu(sink);
        sink.Add("send-guests", Codec<SendGuestsCommand>.Of(static (w, c) => w.Write(c.Kind), ReadSend), static (_, c) => c.Seat == 0);
    }

    static SendGuestsCommand ReadSend(BinaryReader r, long tick) => new(r.ReadString()) { Tick = tick };

    #region Book

    /// <summary>
    /// The recipe book's buttons: the book is shared by every clan.
    /// </summary>
    static void Book(ICommandSink sink)
    {
        sink.Add("see-recipe", Codec<SeeRecipeCommand>.Of(static (w, c) => w.Write(c.Key), ReadSee),
            static (world, c) => Plays(world, c));
        sink.Add("rename-recipe", Codec<RenameRecipeCommand>.Of(WriteRename, ReadRename), static (world, c) => Plays(world, c));
        sink.Add("favourite-recipe", Codec<FavouriteRecipeCommand>.Of(WriteFavourite, ReadFavourite), static (world, c) => Plays(world, c));
    }

    static SeeRecipeCommand ReadSee(BinaryReader r, long tick) => new(r.ReadString()) { Tick = tick };

    static void WriteRename(BinaryWriter w, RenameRecipeCommand c)
    {
        w.Write(c.Key);
        w.Write(c.Name);
    }

    static RenameRecipeCommand ReadRename(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString()) { Tick = tick };

    static void WriteFavourite(BinaryWriter w, FavouriteRecipeCommand c)
    {
        w.Write(c.Key);
        w.Write(c.On);
    }

    static FavouriteRecipeCommand ReadFavourite(BinaryReader r, long tick) => new(r.ReadString(), r.ReadBoolean()) { Tick = tick };

    #endregion

    #region Pieces

    /// <summary>
    /// The stove window's bill and the dining table's buttons: each names a piece the sender's faction owns.
    /// </summary>
    static void Pieces(ICommandSink sink)
    {
        sink.Add("toggle-bill", Codec<ToggleBillCommand>.Of(WriteToggle, ReadToggle), static (world, c) => OwnsSite(world, c, c.Site));
        sink.Add("bill-keep", Codec<BillKeepCommand>.Of(WriteKeep, ReadKeep), static (world, c) => OwnsSite(world, c, c.Site));
        sink.Add("squad-meal", Codec<SquadMealCommand>.Of(static (w, c) => w.Write(c.Table), ReadMeal),
            static (world, c) => OwnsSite(world, c, c.Table));
        sink.Add("take-offered-job", Codec<TakeOfferedJobCommand>.Of(WriteJob, ReadJob), static (world, c) => OwnsSite(world, c, c.Site));
    }

    static SquadMealCommand ReadMeal(BinaryReader r, long tick) => new(r.ReadString()) { Tick = tick };

    static void WriteToggle(BinaryWriter w, ToggleBillCommand c)
    {
        w.Write(c.Site);
        w.Write(c.Key);
    }

    static ToggleBillCommand ReadToggle(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString()) { Tick = tick };

    static void WriteKeep(BinaryWriter w, BillKeepCommand c)
    {
        w.Write(c.Site);
        w.Write(c.Key);
        w.Write(c.Keep);
    }

    static BillKeepCommand ReadKeep(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), r.ReadInt32()) { Tick = tick };

    static void WriteJob(BinaryWriter w, TakeOfferedJobCommand c)
    {
        w.Write((int)c.Type);
        w.Write(c.Site);
    }

    static TakeOfferedJobCommand ReadJob(BinaryReader r, long tick) => new((TaskType)r.ReadInt32(), r.ReadString()) { Tick = tick };

    #endregion

    #region Menu

    /// <summary>
    /// The Serving Menu's switches: each changes the sender's own faction's restaurant.
    /// </summary>
    static void Menu(ICommandSink sink)
    {
        sink.Add("approve-ingredient", Codec<ApproveIngredientCommand>.Of(WriteApprove, ReadApprove), static (world, c) => Plays(world, c));
        sink.Add("offer-dish", Codec<OfferDishCommand>.Of(WriteOffer, ReadOffer), static (world, c) => Plays(world, c));
        sink.Add("opening-hours", Codec<OpeningHoursCommand>.Of(WriteHours, ReadHours), static (world, c) => Plays(world, c));
        sink.Add("largest-group", Codec<LargestGroupCommand>.Of(static (w, c) => w.Write(c.Guests),
            static (r, t) => new LargestGroupCommand(r.ReadInt32()) { Tick = t }), static (world, c) => Plays(world, c));
        sink.Add("groups-per-day", Codec<GroupsPerDayCommand>.Of(static (w, c) => w.Write(c.Groups),
            static (r, t) => new GroupsPerDayCommand(r.ReadInt32()) { Tick = t }), static (world, c) => Plays(world, c));
    }

    static void WriteApprove(BinaryWriter w, ApproveIngredientCommand c)
    {
        w.Write(c.Ingredient);
        w.Write(c.On);
    }

    static ApproveIngredientCommand ReadApprove(BinaryReader r, long tick) => new(r.ReadString(), r.ReadBoolean()) { Tick = tick };

    static void WriteOffer(BinaryWriter w, OfferDishCommand c)
    {
        w.Write(c.Key);
        w.Write(c.On);
    }

    static OfferDishCommand ReadOffer(BinaryReader r, long tick) => new(r.ReadString(), r.ReadBoolean()) { Tick = tick };

    static void WriteHours(BinaryWriter w, OpeningHoursCommand c)
    {
        w.Write(c.OpensAt);
        w.Write(c.ClosesAt);
    }

    static OpeningHoursCommand ReadHours(BinaryReader r, long tick) => new(r.ReadInt32(), r.ReadInt32()) { Tick = tick };

    #endregion

    #region Checks

    /// <summary>
    /// The faction of the seat <paramref name="command"/> came from, or -1.
    /// </summary>
    public static int SeatFaction(World world, SimCommand command) =>
        world.Players.SeatOf(command) is { Faction.Index: >= 0 and var faction } ? faction : -1;

    /// <summary>
    /// The faction a command acts for: its seat's, else the host's (a command of the world's own).
    /// </summary>
    public static int FactionOf(World world, SimCommand command) => SeatFaction(world, command) is >= 0 and var f ? f : world.Player.Faction;

    /// <summary>
    /// The characters a command sends: its seat's selection (a copy, at most <see cref="MaxCharacters"/>), else the host's.
    /// </summary>
    public static IReadOnlyList<CharacterId> SelectionOf(World world, SimCommand command) =>
        [.. (world.Players.SeatOf(command)?.Selection ?? world.Player.Selection).Take(MaxCharacters)];

    /// <summary>
    /// Whether the sender plays a faction.
    /// </summary>
    public static bool Plays(World world, SimCommand command) => SeatFaction(world, command) >= 0;

    /// <summary>
    /// Whether the building <paramref name="site"/> belongs to the sender's faction.
    /// </summary>
    public static bool OwnsSite(World world, SimCommand command, string site) =>
        SeatFaction(world, command) is >= 0 and var faction && world.Buildings.Find(site) is { } building && building.Owner == faction;

    #endregion
}

/// <summary>
/// Where the mod's command types go: the mod's context in the game, a list in the tests.
/// </summary>
public interface ICommandSink
{
    /// <summary>
    /// Takes the command type <typeparamref name="T"/> by <paramref name="name"/>, with its codec and its check.
    /// </summary>
    void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand;
}

/// <summary>
/// Registers command types with the mod's context.
/// </summary>
sealed class ContextSink(ModContext context) : ICommandSink
{
    public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
        context.RegisterCommand(name, codec, allow);
}

/// <summary>
/// A command codec from a writer and a reader.
/// </summary>
public sealed class Codec<T>(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) : ICommandCodec<T> where T : SimCommand
{
    /// <summary>
    /// The codec of <paramref name="write"/> and <paramref name="read"/>.
    /// </summary>
    public static Codec<T> Of(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) => new(write, read);

    public void Write(BinaryWriter writer, T command) => write(writer, command);

    public T Read(BinaryReader reader, long tick) => read(reader, tick);
}
