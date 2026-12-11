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
    /// A flat markup on every dish's worth, in percent, on top of its ingredients and cooking time.
    /// </summary>
    [Setting("Dish markup (%)", Hint = "Added to every dish's price on top of what its ingredients are worth.", Min = 0, Max = 200, Step = 5)]
    public int MarkupPercent { get; set; }

    /// <summary>
    /// Whether a gold line flashes on screen when a server takes an order.
    /// </summary>
    [Setting("Show orders on screen", Hint = "Flash each order a server takes in gold text, as a skill gain shows.")]
    public bool FlashOrders { get; set; } = true;
}
