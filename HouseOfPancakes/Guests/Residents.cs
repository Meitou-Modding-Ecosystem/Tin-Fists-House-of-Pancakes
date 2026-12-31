using System.Numerics;
using HouseOfPancakes.Cooking;
using Meitou.Simulation;
using Meitou.Simulation.Factions;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The Fiefdom mod's townspeople as diners (docs/house-of-pancakes.md "Fiefdom"): a resident is a player-faction character whose squad Fiefdom
/// tags <c>home:</c> and gives its own purse. Off work (no job), near the Welcome stand and with the dearest menu dish's worth in its household's
/// purse, it may come to eat in place of an outside group, and pays its bill from that purse. The player's own squads never come this way.
/// </summary>
public static class Residents
{
    /// <summary>
    /// Fiefdom's manifest id, its key in a squad's mod tags.
    /// </summary>
    public const string ModId = "fiefdom";

    /// <summary>
    /// The start of Fiefdom's tag on a household squad.
    /// </summary>
    public const string HomeTag = "home:";

    /// <summary>
    /// A residents' group's kind (<see cref="Party.Kind"/>; not one of <see cref="GuestKinds.All"/>, as no template is spawned for it).
    /// </summary>
    public const string Kind = "residents";

    /// <summary>
    /// A residents' group's name in messages and panels.
    /// </summary>
    public const string Name = "Townsfolk";

    /// <summary>
    /// How near (ground plane) to the Welcome stand a resident must be to come: the town around the restaurant (Bathhouse's reach).
    /// </summary>
    public const float InviteReach = 3000;

    /// <summary>
    /// Whether a squad is a Fiefdom household with its own purse.
    /// </summary>
    public static bool IsHousehold(Squad? squad) =>
        squad is { OwnPurse: true } && squad.ModTags.TryGetValue(ModId, out var tag) && tag.StartsWith(HomeTag, StringComparison.Ordinal);

    /// <summary>
    /// The character's squad; null for none.
    /// </summary>
    public static Squad? SquadOf(World world, int slot) => world.Characters.Cold(slot) is { } cold ? world.Squads.Find(cold.SquadId) : null;

    /// <summary>
    /// Up to <paramref name="size"/> residents of <paramref name="faction"/> (the stand owner's) free to dine (<see cref="Free"/>), the household with
    /// the most of them first, then the rest by squad and slot; empty for none.
    /// </summary>
    public static List<CharacterId> Pick(World world, Vector3 stand, long price, int size, int faction, Func<CharacterId, bool> busy)
    {
        var table = world.Characters;
        var free = new List<(int Squad, int Slot)>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (Free(world, slot, stand, price, faction, busy)) free.Add((table.Cold(slot)!.SquadId, slot));
        }

        var households = free.GroupBy(f => f.Squad)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key);
        return [.. households
            .SelectMany(g => g.OrderBy(f => f.Slot))
            .Take(size)
            .Select(f => table.IdOf(f.Slot))];
    }

    /// <summary>
    /// Whether a character is a resident free to dine: of <paramref name="faction"/>, alive and up, in a Fiefdom household whose purse holds <paramref name="price"/>, holding no
    /// job (not assigned to work), within <see cref="InviteReach"/> of the stand and not <paramref name="busy"/> (a guest or a squad meal's diner).
    /// </summary>
    static bool Free(World world, int slot, Vector3 stand, long price, int faction, Func<CharacterId, bool> busy)
    {
        var table = world.Characters;
        if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true, Animal: null, Medical.Incapacitated: false, DiedTick: < 0 } cold)
            return false;
        if (cold.Faction != faction) return false;
        if (cold.Jobs.Count > 0 || SquadOf(world, slot) is not { } squad || !IsHousehold(squad) || squad.Money < price) return false;
        if (Base.Flat(table.Next[slot].Position, stand) > InviteReach) return false;

        return !busy(table.IdOf(slot));
    }

    /// <summary>
    /// Takes what a resident owes from its household's purse, as much as is in it; what was paid.
    /// </summary>
    public static long Take(World world, int slot, long owed)
    {
        if (SquadOf(world, slot) is not { } squad) return 0;

        long paid = Math.Clamp(owed, 0, Math.Max(0, squad.Money));
        squad.Money -= paid;
        return paid;
    }
}
