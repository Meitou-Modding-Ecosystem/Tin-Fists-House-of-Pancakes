using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A dish is worth its ingredients plus its cooking time and the markup, feeds what they feed, and gives the owner's service quality.
/// </summary>
public sealed class ValueTests
{
    [Fact]
    public void Worth_is_the_ingredients_plus_cooking_time_and_markup()
    {
        var grid = Grid([Bread, Meat, null], Empty, Empty);
        float cooking = 1 + DishValue.WorthPerHour * DishValue.CookHours;

        Assert.Equal((int)MathF.Round(360 * cooking), DishValue.Worth(grid, Catalogue, 0));
        Assert.Equal((int)MathF.Round(360 * (cooking + 0.5f)), DishValue.Worth(grid, Catalogue, 50));
    }

    [Fact]
    public void Nutrition_is_the_ingredients_summed()
    {
        Assert.Equal(60 + 30 + 30, DishValue.Nutrition(Grid([Bread, Meat, Meat], Empty, Empty), Catalogue));
    }

    [Fact]
    public void Three_greenfruit_give_five_per_cell_and_twenty_for_the_ingredient()
    {
        Assert.Equal(15 + 20, DishValue.Quality(Grid([Greenfruit, Greenfruit, Greenfruit], Empty, Empty), Catalogue));
    }

    [Fact]
    public void Alcohol_in_food_adds_ten_but_not_in_a_drink()
    {
        Assert.Equal(15 + 60 + 10, DishValue.Quality(Grid([Bread, Meat, Sake], Empty, Empty), Catalogue));
        Assert.Equal(10 + 40, DishValue.Quality(Grid([Sake, Water, null], Empty, Empty), Catalogue));
    }
}
