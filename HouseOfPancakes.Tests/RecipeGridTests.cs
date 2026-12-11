using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A recipe is its grid slid to the top left: one shape anywhere in the grid is one recipe; turned or mirrored it is another.
/// </summary>
public sealed class RecipeGridTests
{
    [Fact]
    public void A_shape_is_the_same_recipe_wherever_it_sits()
    {
        var left = Grid([Bread, null, null], [Greenfruit, null, null], [Bread, null, null]);
        var right = Grid([null, null, Bread], [null, null, Greenfruit], [null, null, Bread]);

        Assert.Equal(left.Key, right.Key);
    }

    [Fact]
    public void A_turned_shape_is_another_recipe()
    {
        var column = Grid([Bread, null, null], [Greenfruit, null, null], [Bread, null, null]);
        var row = Grid([Bread, Greenfruit, Bread], Empty, Empty);

        Assert.NotEqual(column.Key, row.Key);
    }

    [Fact]
    public void A_key_gives_back_the_canonical_grid()
    {
        var grid = Grid(Empty, [null, Meat, Egg], [null, Bread, null]);

        var back = RecipeGrid.FromKey(grid.Key);

        Assert.Equal(grid.Canonical(), back);
        Assert.Equal(Meat, back[0, 0]);
        Assert.Equal(Bread, back[1, 0]);
    }

    [Fact]
    public void Counts_cells_and_different_ingredients()
    {
        var grid = Grid([Bread, Bread, Bread], [Greenfruit, Greenfruit, Greenfruit], [Bread, Bread, Bread]);

        Assert.Equal(9, grid.Filled);
        Assert.Equal([Bread, Greenfruit], grid.Distinct);
    }
}
