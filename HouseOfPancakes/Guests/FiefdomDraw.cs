using HarmonyLib;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace HouseOfPancakes.Guests;

/// <summary>
/// A restaurant draws the Fiefdom mod's visitors to its town as two single-category shop counters do (docs/house-of-pancakes.md "Fiefdom"):
/// a Harmony postfix on Fiefdom's town draw, found by name, so the mod never references Fiefdom. Without Fiefdom nothing is patched.
/// </summary>
public static class FiefdomDraw
{
    /// <summary>
    /// The draw Fiefdom gives one staffed, stocked shop selling a single category (its "Specialty" tier, Fiefdom 0.8.1).
    /// </summary>
    public const double ShopCounter = 1.25;

    /// <summary>
    /// The draw a town with a restaurant gains: two such shop counters, however many Welcome stands it has.
    /// </summary>
    public const double Bonus = 2 * ShopCounter;

    /// <summary>
    /// Fiefdom's system, by full name.
    /// </summary>
    public const string TargetType = "Fiefdom.FiefdomSystem";

    /// <summary>
    /// Fiefdom's method that sums a town's visitor draw: <c>double VisitorDrawOf(World, PlayerTown, out int stockedShops)</c>.
    /// </summary>
    public const string TargetMethod = "VisitorDrawOf";

    /// <summary>
    /// Whether the postfix is on, so a second call patches nothing.
    /// </summary>
    static bool s_patched;

    /// <summary>
    /// Patches Fiefdom's town draw when Fiefdom is loaded; the line for the log, or null when Fiefdom is not loaded or it is already patched.
    /// </summary>
    public static string? Patch(Harmony harmony) => Patch(harmony, AccessTools.TypeByName(TargetType));

    /// <summary>
    /// Patches <paramref name="target"/>'s town draw (Fiefdom's system, or a stand-in in tests); the line for the log, or null when there is no
    /// target or it is already patched. Never throws: a Fiefdom without the method, or a patch that fails, only says so.
    /// </summary>
    public static string? Patch(Harmony harmony, Type? target)
    {
        if (target is null) return null;

        var method = AccessTools.Method(target, TargetMethod, [typeof(World), typeof(PlayerTown), typeof(int).MakeByRefType()]);
        if (method is null || method.ReturnType != typeof(double))
            return $"Fiefdom has no {TargetMethod}(World, PlayerTown, out int): a restaurant adds no visitor draw";
        if (s_patched) return null;

        try
        {
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(FiefdomDraw), nameof(Postfix)));
        }
        catch (Exception e)
        {
            return $"Fiefdom's visitor draw could not be patched ({e.Message}): a restaurant adds no visitor draw";
        }

        s_patched = true;
        return $"Fiefdom: a restaurant adds {Bonus} visitor draw to its town (two shop counters)";
    }

    // Harmony binds a postfix's parameters by these names: __0 for the original's first, __result for its answer.
#pragma warning disable IDE1006
    /// <summary>
    /// What a restaurant adds to the town's draw Fiefdom has just summed (arguments by position, so Fiefdom's parameter names don't matter).
    /// </summary>
    static void Postfix(World __0, PlayerTown __1, ref double __result) => __result += Of(__0, __1.Number);
#pragma warning restore IDE1006

    /// <summary>
    /// The draw the restaurant adds to player town <paramref name="town"/>: <see cref="Bonus"/> when it has a built Welcome stand, else 0.
    /// </summary>
    public static double Of(World world, int town) => Has(world, town) ? Bonus : 0;

    /// <summary>
    /// Whether player town <paramref name="town"/> has a restaurant: a built Welcome stand that belongs to it.
    /// </summary>
    public static bool Has(World world, int town)
    {
        if (town <= 0) return false;

        foreach (var site in world.Buildings.All)
            if (Counts(site) && TownOf(world, site) == town) return true;
        return false;
    }

    /// <summary>
    /// Whether a site is a Welcome stand standing finished.
    /// </summary>
    static bool Counts(BuildSite site) => site.Record == Ids.WelcomeStand && site.Complete && !site.Destroyed && !site.Dismantling;

    /// <summary>
    /// The player town a site belongs to, as Fiefdom reads it: its own town, else its parent building's; 0 for none.
    /// </summary>
    public static int TownOf(World world, BuildSite site)
    {
        if (site.Town > 0) return site.Town;
        return site.Parent is { } parent && world.Buildings.Find(parent) is { } building ? building.Town : 0;
    }
}
