using System.Globalization;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// Cooked dishes (docs/house-of-pancakes.md "Dishes"): one Dish record for every recipe, the recipe's key kept in the item's tag under the mod's id,
/// its hunger points in the item's charges, the game hour it was cooked in a second tag and the hours it has spent under a heat lamp in a third.
/// </summary>
public static class Dishes
{
    /// <summary>
    /// The tag the game hour a dish was cooked is kept under.
    /// </summary>
    public const string CookedTag = HouseOfPancakesMod.Id + ".cooked";

    /// <summary>
    /// The tag the hours a dish has spent under a heat lamp are kept under.
    /// </summary>
    public const string WarmTag = HouseOfPancakesMod.Id + ".warm";

    /// <summary>
    /// How many times longer a dish stays fresh under a heat lamp (the owner's number).
    /// </summary>
    public const double HeatLampSlowdown = 2;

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
    /// The hours a dish has spent under a heat lamp (0 for none).
    /// </summary>
    public static double WarmHours(ItemInstance dish) =>
        double.TryParse(dish.TagOf(WarmTag), NumberStyles.Float, CultureInfo.InvariantCulture, out double hours) ? hours : 0;

    /// <summary>
    /// Adds <paramref name="hours"/> under a heat lamp to a dish.
    /// </summary>
    public static void Warm(ItemInstance dish, double hours) =>
        dish.SetTag(WarmTag, (WarmHours(dish) + hours).ToString("R", CultureInfo.InvariantCulture));

    /// <summary>
    /// The game hour a dish's freshness counts from: its cooking hour, later by the share of its heat lamp hours that did not age it (half of
    /// them when the lamp doubles freshness); NaN when its cooking hour is unknown.
    /// </summary>
    public static double FreshFrom(ItemInstance dish) => CookedAt(dish) + WarmHours(dish) * (1 - 1 / HeatLampSlowdown);

    /// <summary>
    /// Whether a dish is still fresh at <paramref name="hour"/>: its freshness counts from within <paramref name="freshHours"/> of it.
    /// </summary>
    public static bool IsFresh(ItemInstance dish, double hour, double freshHours) =>
        FreshFrom(dish) is var from && !double.IsNaN(from) && hour - from <= freshHours;

    /// <summary>
    /// The stalest of some dishes (one with no cooking hour counts as stalest), or null for none.
    /// </summary>
    public static ItemInstance? Oldest(IEnumerable<ItemInstance> dishes) => dishes.MinBy(Age);

    /// <summary>
    /// A dish's freshness hour for putting dishes stalest first: one with no cooking hour sorts before all.
    /// </summary>
    public static double Age(ItemInstance dish) => FreshFrom(dish) is var hour && double.IsNaN(hour) ? double.MinValue : hour;

    /// <summary>
    /// A new dish of <paramref name="grid"/>, or null when the world has no item factory.
    /// </summary>
    public static ItemInstance? Make(World world, RecipeGrid grid, IngredientCatalogue catalogue)
    {
        if (Goods.Make(world, DishKinds.Of(DishShapes.Of(grid, catalogue)).Record) is not { } dish) return null;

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
    /// Gives every dish in the world (carried, in a bag, in a building's storage, on the ground) its full nutrition back where it lacks it; how
    /// many were mended. A save keeps a dish's charges but not its full value, so a load rebuilds that from the Dish record (1), and the engine's
    /// food pick then takes a dish holding more than its full value for no food at all (issue #67).
    /// </summary>
    public static int Mend(World world, IngredientCatalogue catalogue)
    {
        int mended = 0;
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
        {
            if (world.Characters.Cold(slot)?.Inventory is { } carried) mended += Mend(carried.Items, catalogue);
        }

        foreach (var machine in world.Machines.All)
        {
            if (machine.Storage is { } storage) mended += Mend(storage.Items, catalogue);
        }

        foreach (var ground in world.GroundItems.All) mended += Mend([ground.Item], catalogue);
        return mended;
    }

    /// <summary>
    /// Mends the dishes among some items and inside any of them that holds items (a bag); how many were mended.
    /// </summary>
    static int Mend(IEnumerable<ItemInstance> items, IngredientCatalogue catalogue)
    {
        int mended = 0;
        foreach (var item in items)
        {
            if (Mend(item, catalogue)) mended++;
            if (item.Contents is { } inside) mended += Mend(inside.Items, catalogue);
        }

        return mended;
    }

    /// <summary>
    /// Gives a dish whose full value is below its recipe's nutrition, or below what it holds, its full value back; false for any other item.
    /// </summary>
    public static bool Mend(ItemInstance item, IngredientCatalogue catalogue)
    {
        if (KeyOf(item) is not { } key) return false;

        float full = Math.Max(DishValue.Nutrition(RecipeGrid.FromKey(key), catalogue), item.Charges);
        if (item.MaxCharges >= full) return false;

        item.MaxCharges = full;
        return true;
    }

    /// <summary>
    /// The recipe key of a dish, or null for any other item.
    /// </summary>
    public static string? KeyOf(ItemInstance item) =>
        DishKinds.IsDish(item.Record) && item.TagOf(HouseOfPancakesMod.Id) is { Length: > 0 } key ? key : null;

    /// <summary>
    /// Whether an item is a dish (of any recipe).
    /// </summary>
    public static bool IsDish(ItemInstance item) => DishKinds.IsDish(item.Record);
}
