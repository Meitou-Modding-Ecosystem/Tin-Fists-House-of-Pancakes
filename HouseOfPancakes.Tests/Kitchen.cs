using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A small synthetic catalogue (no game install): two starches, fillings, Water and two alcohols.
/// </summary>
static class Kitchen
{
    public const string Bread = "bread", Cube = "foodcube", Greenfruit = "greenfruit", Meat = "meat", Egg = "egg", Water = "water",
        Sake = "sake", Grog = "grog";

    public static IngredientCatalogue Catalogue { get; } = new(
    [
        new Ingredient(Bread, "Bread", IngredientKind.Starch, false, 300, 60),
        new Ingredient(Cube, "Foodcube", IngredientKind.Starch, false, 300, 150),
        new Ingredient(Greenfruit, "Greenfruit", IngredientKind.Filling, false, 30, 0),
        new Ingredient(Meat, "Raw Meat", IngredientKind.Filling, false, 60, 30),
        new Ingredient(Egg, "Spider Eggs", IngredientKind.Filling, false, 50, 20),
        new Ingredient(Water, "Water", IngredientKind.Liquid, false, 25, 0),
        new Ingredient(Sake, "Sake", IngredientKind.Liquid, true, 150, 0),
        new Ingredient(Grog, "Grog", IngredientKind.Liquid, true, 150, 0),
    ]);

    /// <summary>
    /// A grid from three rows of three ("" or null empty).
    /// </summary>
    public static RecipeGrid Grid(string?[] top, string?[] middle, string?[] bottom) => new([.. top, .. middle, .. bottom]);

    public static readonly string?[] Empty = [null, null, null];
}
