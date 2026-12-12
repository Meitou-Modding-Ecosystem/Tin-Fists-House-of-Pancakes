namespace HouseOfPancakes.Records;

/// <summary>
/// The string ids of the records the mod adds in the data phase (docs/house-of-pancakes.md "Records"). Saves and other mods name them, so a number
/// is never reused for another record.
/// </summary>
public static class Ids
{
    /// <summary>
    /// The data file's name; every id ends with it.
    /// </summary>
    public const string FileName = "HouseOfPancakes.mod";

    /// <summary>
    /// A cooked dish (<c>ITEM</c>, food): one record for every recipe, the recipe kept on the item's tag.
    /// </summary>
    public const string Dish = "1-" + FileName;

    /// <summary>
    /// The kitchen stove the grid window sets and a cook works (<c>BUILDING</c>).
    /// </summary>
    public const string Stove = "10-" + FileName;

    /// <summary>
    /// The serving table that holds cooked dishes for the servers (<c>BUILDING</c>).
    /// </summary>
    public const string ServingTable = "11-" + FileName;

    /// <summary>
    /// The Welcome stand that sets the Serving Menu and where the steward greets guests (<c>BUILDING</c>).
    /// </summary>
    public const string WelcomeStand = "12-" + FileName;

    /// <summary>
    /// Research: Culinary Arts unlocks the stove and serving table; Mixology, after it, unlocks serving drinks (<c>RESEARCH</c>).
    /// </summary>
    public const string CulinaryResearch = "80-" + FileName, MixologyResearch = "81-" + FileName;
}
