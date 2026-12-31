using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Network;

/// <summary>
/// Takes one of the restaurant's offered jobs (Cook, Seat Guests, Serve Tables) for the sender's selection, as a building's right-click menu row
/// does.
/// </summary>
/// <param name="Type">The offered job's type.</param>
/// <param name="Site">The piece's site id.</param>
public sealed record TakeOfferedJobCommand(TaskType Type, string Site) : SimCommand;

/// <summary>
/// The restaurant pieces' jobs on their right-click menus in multiplayer (docs/house-of-pancakes.md "Multiplayer"). The game's menu row sends its own
/// job order, which names the job's type; a Meitou server before the fix of MeitouClient fork PR 285 refuses a joined player's order naming a mod's
/// type, so the job is never given. A Harmony postfix on the menu's offered rows makes each of the mod's rows send
/// <see cref="TakeOfferedJobCommand"/> instead, which the server applies as the game would (<see cref="Apply"/>).
/// </summary>
public static class OfferedJobs
{
    #region Patch

    /// <summary>
    /// The build mode's offered rows for a building (<c>BuildMode.OfferedJobs(BuildingSnapshot)</c>), which the building's and a cage's
    /// right-click menus show.
    /// </summary>
    public const string MenuType = "Meitou.Game.Building.BuildMode", MenuRows = "OfferedJobs";

    /// <summary>
    /// The mod's offers, by caption, as the menu shows them.
    /// </summary>
    static Dictionary<string, ModJobOffer> s_offers = [];

    /// <summary>
    /// Queues the row's command for the running world.
    /// </summary>
    static Action<SimCommand> s_enqueue = _ => { };

    /// <summary>
    /// The running world's tick, for the row's command.
    /// </summary>
    static Func<long> s_tick = () => 0;

    /// <summary>
    /// Remembers the mod's offers and patches the menu's rows; logs when the running game has no such rows (renamed), which leaves the game's own.
    /// </summary>
    public static void Register(ModContext context, IReadOnlyList<ModJobOffer> offers)
    {
        Remember(offers, context.Enqueue, () => context.Tick);
        if (MenuTarget() is not { } target)
        {
            context.Log("offered job patch target missing in this game: a joined player's menu rows use the game's own order");
            return;
        }

        context.Harmony.Patch(target, postfix: new HarmonyMethod(typeof(OfferedJobs), nameof(RowsPostfix)));
    }

    /// <summary>
    /// Remembers the mod's offers and where the rows' commands go.
    /// </summary>
    public static void Remember(IReadOnlyList<ModJobOffer> offers, Action<SimCommand> enqueue, Func<long> tick)
    {
        s_offers = offers.ToDictionary(o => o.Caption);
        s_enqueue = enqueue;
        s_tick = tick;
    }

    /// <summary>
    /// The menu method to patch; null when the running game has none of that shape.
    /// </summary>
    public static MethodInfo? MenuTarget() =>
        typeof(ModContext).Assembly.GetType(MenuType) is { } menu
            && AccessTools.Method(menu, MenuRows, [typeof(BuildingSnapshot)]) is { ReturnType: var r } m
            && r == typeof(List<(string, Action)>)
            ? m
            : null;

    /// <summary>
    /// Sends the mod's command in place of the game's for each of the mod's rows.
    /// </summary>
    public static void Reroute(List<(string Caption, Action Give)> rows, string site)
    {
        for (int k = 0; k < rows.Count; k++)
        {
            if (!s_offers.TryGetValue(rows[k].Caption, out var offer)) continue;

            var type = offer.Type;
            rows[k] = (rows[k].Caption, () => s_enqueue(new TakeOfferedJobCommand(type, site) { Tick = s_tick() }));
        }
    }

    // Harmony binds a postfix's parameters by these names: __0 for the original's first, __result for its answer.
#pragma warning disable IDE1006

    /// <summary>
    /// The menu rows' postfix.
    /// </summary>
    static void RowsPostfix(BuildingSnapshot __0, List<(string, Action)> __result) => Reroute(__result, __0.Id);

#pragma warning restore IDE1006

    #endregion

    #region Applying

    /// <summary>
    /// Gives the job with the mod's offers as registered.
    /// </summary>
    public static void Apply(World world, TakeOfferedJobCommand command) => Apply(world, command, s_offers.Values);

    /// <summary>
    /// Gives the job as the game gives an offered one (<c>ProductionSystem.GiveOffered</c>): on a finished building of the sender's faction that
    /// the offer names, each character the sender orders (its selection) that is a living player character the offer is for takes the job there.
    /// </summary>
    public static void Apply(World world, TakeOfferedJobCommand command, IEnumerable<ModJobOffer> offers)
    {
        if (offers.FirstOrDefault(o => o.Type == command.Type) is not { } offer) return;
        if (world.Buildings.Find(command.Site) is not { Complete: true } site) return;
        if (!offer.OwnedBy(site.Owner, Commands.SeatFaction(world, command)) || !offer.On(site.Record)) return;

        var table = world.Characters;
        foreach (var id in world.Ordered(command, []))
        {
            if (!table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { IsPlayer: true, DiedTick: < 0 } cold) continue;
            if (offer.Takes(CharacterFacts.Animal(cold))) PermaJobs.GiveOffered(cold, offer.Type, site.Id);
        }
    }

    #endregion
}
