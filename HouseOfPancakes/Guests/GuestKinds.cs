using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace HouseOfPancakes.Guests;

/// <summary>
/// A kind of guest (docs/house-of-pancakes.md "Guests"): its key, its name in messages, the game squad template its groups copy and the faction that
/// sends them.
/// </summary>
public sealed record GuestKind(string Key, string Name, string Template, string Faction);

/// <summary>
/// The guest kinds: the groups Bathhouse sends (drifters, traders, bounty hunters, Shek), so both mods draw guests from the same people. Until the
/// reputation milestone every kind may come.
/// </summary>
public static class GuestKinds
{
    /// <summary>
    /// Every kind, in template id order (<see cref="Records.GuestRecords.Template"/> numbers them by place here, so never reorder them).
    /// </summary>
    public static readonly IReadOnlyList<GuestKind> All =
    [
        new("drifters", "Drifters", "3950-gamedata.base", "51707-rebirth.mod"),
        new("traders", "Traders", "1161-gamedata.base", "1088-gamedata.base"),
        new("hunters", "Bounty hunters", "5337-gamedata.base", "14508-gamedata.base"),
        new("shek", "Shek", "51336-rebirth.mod", "11624-Dialogue (10).mod"),
    ];

    /// <summary>
    /// The place of the kind with a key in <see cref="All"/>; -1 for none.
    /// </summary>
    public static int IndexOf(string key)
    {
        for (int k = 0; k < All.Count; k++)
        {
            if (All[k].Key == key) return k;
        }

        return -1;
    }

    /// <summary>
    /// The kinds that may come to <paramref name="player"/>'s restaurant: those whose faction exists and is at peace with it both ways.
    /// </summary>
    public static IEnumerable<GuestKind> Welcome(PopulationData data, int player) => All.Where(k => Welcome(data, k, player));

    /// <summary>
    /// Whether a kind's faction exists and is at peace with <paramref name="player"/>'s both ways.
    /// </summary>
    static bool Welcome(PopulationData data, GuestKind kind, int player)
    {
        int faction = data.FactionIndex(kind.Faction);
        if (faction < 0 || player < 0) return false;

        return !data.Relations.IsHostile(faction, player) && !data.Relations.IsHostile(player, faction);
    }
}
