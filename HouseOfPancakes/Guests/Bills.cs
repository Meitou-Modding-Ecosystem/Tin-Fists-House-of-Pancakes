using HouseOfPancakes.Cooking;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace HouseOfPancakes.Guests;

/// <summary>
/// What a guest pays (docs/house-of-pancakes.md "Bills"): its dish's worth times one plus its service quality, never below nothing. The worth is the
/// price and the quality the tip, so service is the only markup. Every number here is the owner's.
/// </summary>
public static class Bills
{
    /// <summary>
    /// Game hours from order to dish past which the quality drops by <see cref="SlowPenalty"/>, and past which by <see cref="VerySlowPenalty"/>.
    /// </summary>
    public const double Slow = 2, VerySlow = 3;

    /// <summary>
    /// The quality lost for a slow or very slow dish, in percent.
    /// </summary>
    public const int SlowPenalty = 10, VerySlowPenalty = 30;

    /// <summary>
    /// The quality lost with no decoration near the table, in percent.
    /// </summary>
    public const int BarePenalty = 20;

    /// <summary>
    /// The quality lost by a group that waited over an hour to be seated, in percent.
    /// </summary>
    public const int SeatingPenalty = 20;

    /// <summary>
    /// The quality a dish cooked within <see cref="FreshHours"/> of reaching the table adds, in percent.
    /// </summary>
    public const int FreshBonus = 20;

    /// <summary>
    /// Game hours from cooking to table within which a dish is fresh.
    /// </summary>
    public const double FreshHours = 4;

    /// <summary>
    /// What each decoration near the table adds, in percent, and the most decorations add together.
    /// </summary>
    public const int PerDecoration = 2, MostFromDecorations = 10;

    /// <summary>
    /// The decorations that count, by record id: Bathhouse's (when it loads, by id only), which are every piece in its build menu whose text
    /// starts "Decoration:".
    /// </summary>
    public static readonly IReadOnlySet<string> Decorations = new HashSet<string>(StringComparer.Ordinal)
    {
        "57-Bathhouse.mod", "60-Bathhouse.mod", "61-Bathhouse.mod", "62-Bathhouse.mod", "63-Bathhouse.mod", "64-Bathhouse.mod", "65-Bathhouse.mod",
        "100-Bathhouse.mod", "101-Bathhouse.mod", "102-Bathhouse.mod", "103-Bathhouse.mod",
    };

    /// <summary>
    /// What one guest's visit adds to and takes from its dish's quality, in percent.
    /// </summary>
    public readonly record struct Service(double ServeHours, bool Fresh, int Decorations, bool WaitedLong)
    {
        /// <summary>
        /// The percent these add to the recipe's own quality.
        /// </summary>
        public int Percent => (Fresh ? FreshBonus : 0) + DecorationPercent(Decorations) - (WaitedLong ? SeatingPenalty : 0) - SlowPercent(ServeHours);
    }

    /// <summary>
    /// The bill for a dish of <paramref name="worth"/> and recipe quality <paramref name="quality"/> (percent) under <paramref name="service"/>.
    /// </summary>
    public static long Bill(long worth, int quality, Service service) =>
        Math.Max(0, (long)Math.Round(worth * (1 + (quality + service.Percent) / 100.0)));

    /// <summary>
    /// What the decorations near a table add, in percent: <see cref="PerDecoration"/> each up to <see cref="MostFromDecorations"/>, or
    /// -<see cref="BarePenalty"/> with none.
    /// </summary>
    public static int DecorationPercent(int count) => count <= 0 ? -BarePenalty : Math.Min(count * PerDecoration, MostFromDecorations);

    /// <summary>
    /// What a slow dish takes off, in percent.
    /// </summary>
    public static int SlowPercent(double hours) => hours > VerySlow ? VerySlowPenalty : hours > Slow ? SlowPenalty : 0;

    /// <summary>
    /// The finished decorations within 100 m of a table.
    /// </summary>
    public static int DecorationsNear(World world, BuildSite table) =>
        world.Buildings.All.Count(s => Decorations.Contains(s.Record) && s.Complete && !s.Destroyed
            && Base.Flat(s.Position, table.Position) <= Seating.Reach);
}
