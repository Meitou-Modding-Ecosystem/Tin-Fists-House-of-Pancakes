using System.Globalization;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// Cooked dishes (docs/house-of-pancakes.md "Dishes"): one Dish record for every recipe, the recipe's key kept in the item's tag under the mod's id,
/// its hunger points in the item's charges, and the game hour it was cooked in a second tag.
/// </summary>
public static class Dishes
{
    /// <summary>
    /// The tag the game hour a dish was cooked is kept under.
    /// </summary>
    public const string CookedTag = HouseOfPancakesMod.Id + ".cooked";

    /// <summary>
    /// Notes the game hour a dish was cooked.
    /// </summary>
    public static void Stamp(ItemInstance dish, double hour) => dish.SetTag(CookedTag, hour.ToString("R", CultureInfo.InvariantCulture));

    /// <summary>
    /// The game hour a dish was cooked; NaN when unknown.
    /// </summary>
    public static double CookedAt(ItemInstance dish) =>
        double.TryParse(dish.TagOf(CookedTag), NumberStyles.Float, CultureInfo.InvariantCulture, out double hour) ? hour : double.NaN;

    /// <summary>
    /// The oldest of some dishes (one with no cooking hour counts as oldest), or null for none.
    /// </summary>
    public static ItemInstance? Oldest(IEnumerable<ItemInstance> dishes) => dishes.MinBy(Age);

    /// <summary>
    /// A dish's cooking hour for putting dishes oldest first: one with no cooking hour sorts before all.
    /// </summary>
    public static double Age(ItemInstance dish) => CookedAt(dish) is var hour && double.IsNaN(hour) ? double.MinValue : hour;

    /// <summary>
    /// A new dish of <paramref name="grid"/>, or null when the world has no item factory.
    /// </summary>
    public static ItemInstance? Make(World world, RecipeGrid grid, IngredientCatalogue catalogue)
    {
        if (Goods.Make(world, Ids.Dish) is not { } dish) return null;

        Mark(dish, grid, catalogue);
        return dish;
    }

    /// <summary>
    /// Marks an item as a dish of <paramref name="grid"/>: its recipe on the tag, and as filling as its ingredients together.
    /// </summary>
    public static void Mark(ItemInstance dish, RecipeGrid grid, IngredientCatalogue catalogue)
    {
        dish.SetTag(HouseOfPancakesMod.Id, grid.Key);
        float nutrition = DishValue.Nutrition(grid, catalogue);
        dish.MaxCharges = nutrition;
        dish.Charges = nutrition;
    }

    /// <summary>
    /// The recipe key of a dish, or null for any other item.
    /// </summary>
    public static string? KeyOf(ItemInstance item) =>
        item.Record == Ids.Dish && item.TagOf(HouseOfPancakesMod.Id) is { Length: > 0 } key ? key : null;

    /// <summary>
    /// Whether an item is a dish (of any recipe).
    /// </summary>
    public static bool IsDish(ItemInstance item) => item.Record == Ids.Dish;
}
