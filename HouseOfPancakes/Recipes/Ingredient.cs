namespace HouseOfPancakes.Recipes;

/// <summary>
/// What an ingredient is to the namer: the starch that holds a dish together, a liquid (Water and alcohol), or a filling (everything else).
/// </summary>
public enum IngredientKind
{
    /// <summary>
    /// Meat, fruit, drugs, eggs: what goes inside.
    /// </summary>
    Filling,

    /// <summary>
    /// Bread, food cubes, rice dishes, flour: the outside of a sandwich or a taco.
    /// </summary>
    Starch,

    /// <summary>
    /// Water and alcohol: soups, stews and drinks.
    /// </summary>
    Liquid,
}

/// <summary>
/// One item that may go into a grid cell (docs/house-of-pancakes.md "Ingredients").
/// </summary>
/// <param name="Id">The ITEM record's string id.</param>
/// <param name="Name">The name the game shows.</param>
/// <param name="Kind">Starch, liquid or filling.</param>
/// <param name="Alcohol">An alcoholic drink (a liquid).</param>
/// <param name="Worth">The game's trade value of one unit (<c>ItemValue</c>, quality 50, category mult applied).</param>
/// <param name="Nutrition">The hunger points one unit feeds: food's charges times <c>food quality mult</c>, 0 for what is not food.</param>
public sealed record Ingredient(string Id, string Name, IngredientKind Kind, bool Alcohol, int Worth, float Nutrition)
{
    /// <summary>
    /// A liquid: Water or an alcohol.
    /// </summary>
    public bool Liquid => Kind == IngredientKind.Liquid;
}
