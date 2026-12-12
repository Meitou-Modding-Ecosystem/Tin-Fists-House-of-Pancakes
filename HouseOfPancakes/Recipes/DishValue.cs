namespace HouseOfPancakes.Recipes;

/// <summary>
/// What a dish is worth, feeds and adds to a guest's service quality (docs/house-of-pancakes.md "Value"). The numbers are the owner's.
/// </summary>
public static class DishValue
{
    /// <summary>
    /// Game hours a dish takes at the stove (flat, whatever the recipe).
    /// </summary>
    public const float CookHours = 10f / 60f;

    /// <summary>
    /// The Bathhouse rule shared by the org's mods: an item is worth its ingredients plus 2% per hour worked.
    /// </summary>
    public const float WorthPerHour = 0.02f;

    /// <summary>
    /// Service quality per cell used, in percent.
    /// </summary>
    public const int QualityPerCell = 5;

    /// <summary>
    /// Service quality per different ingredient, in percent.
    /// </summary>
    public const int QualityPerIngredient = 20;

    /// <summary>
    /// Service quality for alcohol in a dish that is not a drink, in percent.
    /// </summary>
    public const int QualityForAlcoholInFood = 10;

    /// <summary>
    /// The dish's worth: its ingredients' worth plus 2% per hour of cooking. There is no other markup: guests pay the full worth (not a trader's
    /// sale price) and a tip.
    /// </summary>
    public static int Worth(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        float ingredients = Cells(grid, catalogue).Sum(i => (float)i.Worth);
        float factor = 1 + WorthPerHour * CookHours;
        return (int)MathF.Round(ingredients * factor);
    }

    /// <summary>
    /// The hunger points the dish feeds: the sum of its ingredients'.
    /// </summary>
    public static float Nutrition(RecipeGrid grid, IngredientCatalogue catalogue) => Cells(grid, catalogue).Sum(i => i.Nutrition);

    /// <summary>
    /// Whether the dish is a drink: a liquid in it, and nothing but liquids or at most as many other cells as liquid ones.
    /// </summary>
    public static bool IsDrink(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        var cells = Cells(grid, catalogue).ToList();
        int liquids = cells.Count(i => i.Liquid);
        return liquids > 0 && liquids * 2 >= cells.Count;
    }

    /// <summary>
    /// The service quality the recipe gives a guest, in percent: 5 per cell, 20 per different ingredient, 10 for alcohol in a dish that is not a
    /// drink.
    /// </summary>
    public static int Quality(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        int quality = grid.Filled * QualityPerCell + grid.Distinct.Count * QualityPerIngredient;
        bool alcohol = Cells(grid, catalogue).Any(i => i.Alcohol);
        return alcohol && !IsDrink(grid, catalogue) ? quality + QualityForAlcoholInFood : quality;
    }

    /// <summary>
    /// The ingredient of every filled cell the catalogue knows.
    /// </summary>
    static IEnumerable<Ingredient> Cells(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        for (int i = 0; i < RecipeGrid.Cells; i++)
        {
            if (grid[i].Length > 0 && catalogue.Find(grid[i]) is { } ingredient) yield return ingredient;
        }
    }
}
