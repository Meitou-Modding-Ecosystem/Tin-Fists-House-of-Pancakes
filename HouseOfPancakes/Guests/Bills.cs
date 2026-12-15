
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
    public const int FreshBonus = 16;

    /// <summary>
    /// Game hours from cooking to table within which a dish is fresh.
    /// </summary>
    public const double FreshHours = 4;

    /// <summary>
    /// What each decoration near the table adds, in percent, and the most decorations add together.
    /// </summary>
    public const int PerDecoration = 2, MostFromDecorations = 10;

    /// <summary>
    /// What each dish on the menu after the first adds, in percent.
    /// </summary>
    public const int PerMenuDish = 4;

    /// <summary>
    /// The quality lost by a guest who ordered a dish someone earlier in its group already ordered, in percent.
    /// </summary>
    public const int RepeatPenalty = 15;

    /// <summary>
    /// What one guest's visit adds to and takes from its dish's quality, in percent: <paramref name="MenuDishes"/> is how many dishes the menu
    /// holds, <paramref name="Repeat"/> whether the guest's dish repeats one ordered earlier in its group.
    /// </summary>
    public readonly record struct Service(double ServeHours, bool Fresh, int Decorations, bool WaitedLong, int MenuDishes = 1, bool Repeat = false)
    {
        /// <summary>
        /// The percent these add to the recipe's own quality.
        /// </summary>
        public int Percent => (Fresh ? FreshBonus : 0) + DecorationPercent(Decorations) - (WaitedLong ? SeatingPenalty : 0) - SlowPercent(ServeHours)
            + MenuPercent(MenuDishes) - (Repeat ? RepeatPenalty : 0);
    }

    /// <summary>
    /// What a menu of <paramref name="dishes"/> adds, in percent: <see cref="PerMenuDish"/> for each dish after the first.
    /// </summary>
    public static int MenuPercent(int dishes) => Math.Max(0, dishes - 1) * PerMenuDish;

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
}
