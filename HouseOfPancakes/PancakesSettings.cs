using Meitou.Modding;

namespace HouseOfPancakes;

/// <summary>
/// The player's settings (docs/house-of-pancakes.md "Settings"), shown under the mod's row on the Settings screen. Systems read
/// <see cref="Current"/>.
/// </summary>
public sealed class PancakesSettings
{
    /// <summary>
    /// The settings in force: the registered object once the mod has loaded, defaults before (and in tests).
    /// </summary>
    public static PancakesSettings Current { get; internal set; } = new();

    /// <summary>
    /// Whether a gold line flashes on screen when a server takes an order.
    /// </summary>
    [Setting("Show orders on screen", Hint = "Flash each order a server takes in gold text, as a skill gain shows.")]
    public bool FlashOrders { get; set; } = true;

    /// <summary>
    /// Game hours between guest groups while the restaurant is open (0: none).
    /// </summary>
    [Setting("Hours between guests", Hint = "How often a group of guests comes while the restaurant is open (0 for none).", Min = 0, Max = 48,
        Step = 1)]
    public int HoursBetweenGroups { get; set; } = 6;

    /// <summary>
    /// The most guest groups on their way or inside at once.
    /// </summary>
    [Setting("Most guest groups at once", Hint = "No new group sets out while this many are on their way or inside.", Min = 1, Max = 6, Step = 1)]
    public int MostGroups { get; set; } = 2;
}
