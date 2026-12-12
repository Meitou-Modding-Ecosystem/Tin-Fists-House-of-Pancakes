using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The food cube rule on a square: the starch edges decide the dish.
/// </summary>
public sealed class ShapeTests
{
    static DishShape Shape(RecipeGrid grid) => DishShapes.Of(grid, Catalogue);

    [Fact]
    public void Bread_above_and_below_is_a_sandwich()
    {
        Assert.Equal(DishShape.Sandwich, Shape(Grid([Bread, null, null], [Greenfruit, null, null], [Bread, null, null])));
        Assert.Equal(DishShape.Sandwich, Shape(Grid([Bread, Bread, Bread], [Greenfruit, Greenfruit, Greenfruit], [Bread, Bread, Bread])));
    }

    [Fact]
    public void A_u_of_bread_open_at_the_top_is_a_taco()
    {
        Assert.Equal(DishShape.Taco, Shape(Grid([Bread, null, Bread], [Bread, Meat, Bread], [Bread, Bread, Bread])));
    }

    [Fact]
    public void Bread_all_round_is_a_calzone()
    {
        Assert.Equal(DishShape.Calzone, Shape(Grid([Bread, Bread, Bread], [Bread, Meat, Bread], [Bread, Bread, Bread])));
    }

    [Fact]
    public void Bread_below_only_is_toast()
    {
        Assert.Equal(DishShape.Toast, Shape(Grid([Egg, Egg, null], [Bread, Bread, null], Empty)));
    }

    [Fact]
    public void Bread_at_both_ends_of_a_row_is_a_sideways_sandwich()
    {
        Assert.Equal(DishShape.SidewaysSandwich, Shape(Grid([Bread, Meat, Bread], Empty, Empty)));
    }

    [Fact]
    public void No_starch_is_a_salad_or_a_skewer()
    {
        Assert.Equal(DishShape.Salad, Shape(Grid([Meat, Egg, null], [Greenfruit, null, null], Empty)));
        Assert.Equal(DishShape.Skewer, Shape(Grid([Meat, Egg, Greenfruit], Empty, Empty)));
    }

    [Fact]
    public void Some_liquid_is_a_soup_and_mostly_liquid_a_drink()
    {
        Assert.Equal(DishShape.Soup, Shape(Grid([Meat, Egg, Water], Empty, Empty)));
        Assert.Equal(DishShape.Drink, Shape(Grid([Sake, Greenfruit, Water], Empty, Empty)));
    }

    [Fact]
    public void A_full_grid_of_food_cubes_is_a_4d_food_cube()
    {
        var cubes = Grid([Cube, Cube, Cube], [Cube, Cube, Cube], [Cube, Cube, Cube]);

        Assert.Equal(DishShape.Stack, Shape(cubes));
        Assert.Contains("4D Foodcube", RecipeNamer.Name(cubes, Catalogue, 1));
    }
}
