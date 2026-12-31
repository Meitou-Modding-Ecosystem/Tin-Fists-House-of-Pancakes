using HarmonyLib;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;

namespace HouseOfPancakes.Guests;

/// <summary>
/// Keeps the Fiefdom mod's visitors off seats closed to the public (docs/house-of-pancakes.md "Fiefdom"): Fiefdom seats a visiting group on any
/// free seat in a public building of its town, asking only the building's flag, so the restaurant's seats (<see cref="Chairs.KeepPrivate"/>)
/// drew them. A Harmony postfix on Fiefdom's seat list, found by name, drops every seat closed to the public itself, and anyone Fiefdom already
/// sat on one (a save from before) is stood up. Without Fiefdom nothing is patched.
/// </summary>
public static class FiefdomSeats
{
    /// <summary>
    /// Fiefdom's method that lists the seats its visitors may take: <c>static List&lt;(BuildSite Site, bool Indoors)&gt; PublicSeats(World, PlayerTown)</c>
    /// (Fiefdom 0.9.8).
    /// </summary>
    public const string TargetMethod = "PublicSeats";

    /// <summary>
    /// The goal row Fiefdom seats its visitors under ("Sitting in town", Fiefdom 0.9.8).
    /// </summary>
    public const TaskType SittingInTown = (TaskType)7314;

    /// <summary>
    /// Whether the postfix is on, so a second call patches nothing and the stand-up check runs.
    /// </summary>
    static bool s_patched;

    /// <summary>
    /// Whether Fiefdom's seat list is patched.
    /// </summary>
    public static bool Patched => s_patched;

    /// <summary>
    /// Patches Fiefdom's seat list when Fiefdom is loaded; the line for the log, or null when Fiefdom is not loaded or it is already patched.
    /// </summary>
    public static string? Patch(Harmony harmony) => Patch(harmony, AccessTools.TypeByName(FiefdomDraw.TargetType));

    /// <summary>
    /// Patches <paramref name="target"/>'s seat list (Fiefdom's system, or a stand-in in tests); the line for the log, or null when there is no
    /// target or it is already patched. Never throws: a Fiefdom without the method, or a patch that fails, only says so.
    /// </summary>
    public static string? Patch(Harmony harmony, Type? target)
    {
        if (target is null) return null;

        var method = AccessTools.Method(target, TargetMethod, [typeof(World), typeof(PlayerTown)]);
        if (method is null || method.ReturnType != typeof(List<(BuildSite, bool)>))
            return $"Fiefdom has no {TargetMethod}(World, PlayerTown): its visitors may still sit on the restaurant's seats";
        if (s_patched) return null;

        try
        {
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(FiefdomSeats), nameof(Postfix)));
        }
        catch (Exception e)
        {
            return $"Fiefdom's seats could not be patched ({e.Message}): its visitors may still sit on the restaurant's seats";
        }

        s_patched = true;
        return "Fiefdom: visitors leave seats closed to the public alone";
    }

    // Harmony binds a postfix's parameters by these names: __result for the original's answer.
#pragma warning disable IDE1006
    /// <summary>
    /// Drops the seats closed to the public itself from the list Fiefdom has just made.
    /// </summary>
    static void Postfix(List<(BuildSite Site, bool Indoors)> __result) => Open(__result);
#pragma warning restore IDE1006

    /// <summary>
    /// Removes from <paramref name="seats"/> every seat closed to the public itself (<see cref="BuildSite.Public"/>).
    /// </summary>
    public static void Open(List<(BuildSite Site, bool Indoors)>? seats) => seats?.RemoveAll(s => !s.Site.Public);

    /// <summary>
    /// Stands up anyone Fiefdom sat on a seat closed to the public (<see cref="SittingInTown"/>), such as a visitor seated before the patch; only
    /// while the patch is on. Serial phases only.
    /// </summary>
    public static void StandUp(World world)
    {
        if (!s_patched) return;

        StandUpAll(world);
    }

    /// <summary>
    /// <see cref="StandUp"/> without the patch check, for tests.
    /// </summary>
    public static int StandUpAll(World world)
    {
        var table = world.Characters;
        int stood = 0;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { Running.Row: SittingInTown, OperateSite: { } seat }) continue;
            if (world.Buildings.Find(seat) is not { Public: false }) continue;

            TaskStart.End(world, slot, TaskEnd.Stopped);
            stood++;
        }

        return stood;
    }
}
