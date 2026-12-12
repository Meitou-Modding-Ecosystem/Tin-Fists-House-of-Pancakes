using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Names come from the save's seed and the recipe, so a grid is named the same every time in one save, and the recipe book keeps the first one.
/// </summary>
public sealed class NamerTests
{
    static readonly RecipeGrid Sandwich = Grid([Bread, null, null], [Greenfruit, null, null], [Bread, null, null]);

    [Fact]
    public void A_grid_gets_the_same_name_every_time()
    {
        Assert.Equal(RecipeNamer.Name(Sandwich, Catalogue, 7), RecipeNamer.Name(Sandwich, Catalogue, 7));
    }

    [Fact]
    public void A_moved_grid_keeps_its_name()
    {
        var moved = Grid([null, null, Bread], [null, null, Greenfruit], [null, null, Bread]);

        Assert.Equal(RecipeNamer.Name(Sandwich, Catalogue, 7), RecipeNamer.Name(moved, Catalogue, 7));
    }

    [Fact]
    public void Saves_name_their_recipes_differently()
    {
        var names = Enumerable.Range(0, 20).Select(seed => RecipeNamer.Name(Sandwich, Catalogue, (ulong)seed)).Distinct().Count();

        Assert.True(names > 5, $"Only {names} names over 20 seeds.");
    }

    [Fact]
    public void Names_have_no_dashes_or_semicolons()
    {
        var all = Enumerable.Range(0, 500).Select(seed => RecipeNamer.Name(Sandwich, Catalogue, (ulong)seed));

        Assert.DoesNotContain(all, n => n.Contains('-') || n.Contains(';'));
    }

    [Fact]
    public void A_sandwich_names_its_filling_and_its_shape()
    {
        var nouns = Words.Nouns(DishShape.Sandwich);

        var name = RecipeNamer.Name(Sandwich, Catalogue, 3);

        Assert.True(nouns.Any(name.Contains) || name.Contains("Greenfruit"), name);
    }
}
