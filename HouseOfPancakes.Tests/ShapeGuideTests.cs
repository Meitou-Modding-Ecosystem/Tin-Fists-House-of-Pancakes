using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The Dish shapes help (docs/house-of-pancakes.md "Welcome stand"): it shows every shape, and each example grid makes the shape it is shown for.
/// </summary>
public sealed class ShapeGuideTests
{
    [Fact]
    public void Every_shape_has_one_example()
    {
        Assert.Equal(Enum.GetValues<DishShape>().Order(), ShapeGuide.Examples.Select(e => e.Shape).Order());
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Each_example_grid_makes_its_shape(DishShape shape)
    {
        var example = ShapeGuide.Examples.Single(e => e.Shape == shape);

        Assert.Equal(shape, DishShapes.Of(Grid(example), Kitchen.Catalogue));
    }

    public static TheoryData<DishShape> Shapes() => [.. Enum.GetValues<DishShape>()];

    /// <summary>
    /// An example's grid in test ingredients: starch Bread, liquid Water, food Raw Meat with Greenfruit in its first food cell (one ingredient
    /// throughout for a stack, as one is all a stack holds).
    /// </summary>
    static RecipeGrid Grid(ShapeGuide.Example example)
    {
        bool one = example.Shape == DishShape.Stack;
        int firstFood = example.Grid.IndexOf('F');
        var cells = example.Grid.Select((c, i) => c switch
        {
            'S' => Kitchen.Bread,
            'L' => Kitchen.Water,
            'F' when i == firstFood && !one => Kitchen.Greenfruit,
            'F' => Kitchen.Meat,
            _ => null,
        }).ToArray();
        return new RecipeGrid(cells);
    }
}
