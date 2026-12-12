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
    [Setting("Most guest groups at once", Hint = "No new group sets out while this many are on their way or inside.", Min = 1, Max = 6, Step = 1)]
    public int MostGroups { get; set; } = 2;

    /// <summary>
    /// The mod version whose What's new window the player closed ("" for none; GutenStructure docs/whats-new.md). Never shown in the menu.
    /// </summary>
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    /// <summary>
    /// Always false: hides <see cref="SeenVersion"/> from the settings page.
    /// </summary>
    public bool HideSeenVersion => false;
}
