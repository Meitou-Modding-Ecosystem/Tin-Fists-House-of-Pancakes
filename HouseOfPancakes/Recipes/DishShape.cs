namespace HouseOfPancakes.Recipes;

/// <summary>
/// The food cube rule on a square (docs/house-of-pancakes.md "Names"): which edges of a dish's bounding box are all starch decides what it is.
/// Starch along the bottom is toast, top and bottom a sandwich, bottom and both sides a taco, all four sides a calzone; liquid makes a soup or a
/// drink; no starch a salad.
/// </summary>
public enum DishShape
{
    /// <summary>
    /// One ingredient in one cell.
    /// </summary>
    Single,

    /// <summary>
    /// Every cell the same ingredient.
    /// </summary>
    Stack,

    /// <summary>
    /// Mostly liquid.
    /// </summary>
    Drink,

    /// <summary>
    /// Some liquid with food.
    /// </summary>
    Soup,

    /// <summary>
    /// No starch, a single line.
    /// </summary>
    Skewer,

    /// <summary>
    /// No starch.
    /// </summary>
    Salad,

    /// <summary>
    /// Starch on no whole edge: mixed in.
    /// </summary>
    Bake,

    /// <summary>
    /// Starch along the bottom only.
    /// </summary>
    Toast,

    /// <summary>
    /// Starch along one edge that is not the bottom.
    /// </summary>
    OddToast,

    /// <summary>
    /// Starch along two edges that meet at a corner.
    /// </summary>
    HalfTaco,

    /// <summary>
    /// Starch along the top and the bottom.
    /// </summary>
    Sandwich,

    /// <summary>
    /// Starch along the left and the right.
    /// </summary>
    SidewaysSandwich,

    /// <summary>
    /// Starch along the bottom and both sides, the top open.
    /// </summary>
    Taco,

    /// <summary>
    /// Starch along three edges, open anywhere but the top.
    /// </summary>
    OddTaco,

    /// <summary>
    /// Starch along all four edges.
    /// </summary>
    Calzone,
}

/// <summary>
/// Finds a grid's <see cref="DishShape"/>.
/// </summary>
public static class DishShapes
{
    /// <summary>
    /// The shape of the dish the grid makes.
    /// </summary>
    public static DishShape Of(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        if (grid.Filled == 1) return DishShape.Single;
        if (grid.Distinct.Count == 1) return DishShape.Stack;
        if (DishValue.IsDrink(grid, catalogue)) return DishShape.Drink;

        var kinds = Kinds(grid.Canonical(), catalogue);
        if (Any(kinds, IngredientKind.Liquid)) return DishShape.Soup;
        if (!Any(kinds, IngredientKind.Starch)) return Line(grid) ? DishShape.Skewer : DishShape.Salad;

        return FromEdges(StarchEdges(grid.Canonical(), kinds));
    }

    /// <summary>
    /// The shape from which edges are starch.
    /// </summary>
    static DishShape FromEdges((bool Top, bool Bottom, bool Left, bool Right) e) => (e.Top, e.Bottom, e.Left, e.Right) switch
    {
        (true, true, true, true) => DishShape.Calzone,
        (false, true, true, true) => DishShape.Taco,
        (true, _, true, true) or (true, true, _, true) or (true, true, true, _) => DishShape.OddTaco,
        (true, true, false, false) => DishShape.Sandwich,
        (false, false, true, true) => DishShape.SidewaysSandwich,
        (false, true, false, false) => DishShape.Toast,
        (false, false, false, false) => DishShape.Bake,
        _ when Count(e) == 1 => DishShape.OddToast,
        _ => DishShape.HalfTaco,
    };

    /// <summary>
    /// How many edges are starch.
    /// </summary>
    static int Count((bool Top, bool Bottom, bool Left, bool Right) e) =>
        (e.Top ? 1 : 0) + (e.Bottom ? 1 : 0) + (e.Left ? 1 : 0) + (e.Right ? 1 : 0);

    /// <summary>
    /// Which edges of the bounding box are starch in every cell (a gap opens the edge, as the taco's open top). In a single row the edges are its ends, in
    /// a single column its top and bottom cells; a box two cells thin has no middle, so its edges may share cells.
    /// </summary>
    static (bool Top, bool Bottom, bool Left, bool Right) StarchEdges(RecipeGrid grid, IngredientKind?[] kinds)
    {
        var (_, _, height, width) = grid.Bounds();
        bool top = height > 1 && Edge(kinds, Enumerable.Range(0, width).Select(c => c));
        bool bottom = height > 1 && Edge(kinds, Enumerable.Range(0, width).Select(c => (height - 1) * RecipeGrid.Size + c));
        bool left = width > 1 && Edge(kinds, Enumerable.Range(0, height).Select(r => r * RecipeGrid.Size));
        bool right = width > 1 && Edge(kinds, Enumerable.Range(0, height).Select(r => r * RecipeGrid.Size + width - 1));
        return (top, bottom, left, right);
    }

    /// <summary>
    /// Whether every one of these cells holds starch.
    /// </summary>
    static bool Edge(IngredientKind?[] kinds, IEnumerable<int> cells) => cells.All(i => kinds[i] == IngredientKind.Starch);

    /// <summary>
    /// The kind in each cell (null empty; an item the catalogue does not know counts as a filling).
    /// </summary>
    static IngredientKind?[] Kinds(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        var kinds = new IngredientKind?[RecipeGrid.Cells];
        for (int i = 0; i < RecipeGrid.Cells; i++)
        {
            if (grid[i].Length > 0) kinds[i] = catalogue.Find(grid[i])?.Kind ?? IngredientKind.Filling;
        }

        return kinds;
    }

    /// <summary>
    /// Whether any cell is of this kind.
    /// </summary>
    static bool Any(IngredientKind?[] kinds, IngredientKind kind) => kinds.Any(k => k == kind);

    /// <summary>
    /// Whether the filled cells lie in one row or one column.
    /// </summary>
    static bool Line(RecipeGrid grid)
    {
        var (_, _, height, width) = grid.Bounds();
        return height == 1 || width == 1;
    }
}
