using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Check Recipes: the best X recipes of the active ingredients in the open cells, best first, the same every time.
/// </summary>
public sealed class SearchTests
{
    static readonly string[] Active = [Bread, Greenfruit, Meat, Egg, Water, Sake];

    static List<SearchCell> AllOpen() => [.. Enumerable.Repeat(SearchCell.Open, RecipeGrid.Cells)];

    [Fact]
    public void Lists_x_recipes_best_first()
    {
        var found = RecipeSearch.Find(AllOpen(), Active, Catalogue, drinks: false, 200);

        Assert.Equal(200, found.Count);
        Assert.Equal(found.OrderByDescending(f => f.Quality).Select(f => f.Quality), found.Select(f => f.Quality));
        Assert.Equal(found.Count, found.Select(f => f.Grid.Key).Distinct().Count());
    }

    [Fact]
    public void The_same_search_gives_the_same_list()
    {
        var once = RecipeSearch.Find(AllOpen(), Active, Catalogue, false, 50).Select(f => f.Grid.Key);
        var twice = RecipeSearch.Find(AllOpen(), Active, Catalogue, false, 50).Select(f => f.Grid.Key);

        Assert.Equal(once, twice);
    }

    [Fact]
    public void Blank_cells_are_never_used()
    {
        var cells = AllOpen();
        for (int i = 0; i < 6; i++) cells[i] = SearchCell.Blank;

        var found = RecipeSearch.Find(cells, Active, Catalogue, false, 30);

        Assert.NotEmpty(found);
        Assert.All(found, f => Assert.Equal(1, f.Grid.Bounds().Height));
    }

    [Fact]
    public void A_cell_the_player_filled_is_in_every_recipe()
    {
        var cells = AllOpen();
        cells[4] = SearchCell.Holding(Egg);

        var found = RecipeSearch.Find(cells, [Bread, Meat], Catalogue, false, 30);

        Assert.All(found, f => Assert.Contains(Egg, f.Grid.Distinct));
    }

    [Fact]
    public void Only_active_ingredients_are_used()
    {
        var found = RecipeSearch.Find(AllOpen(), [Bread, Meat], Catalogue, false, 40);

        Assert.All(found, f => Assert.All(f.Grid.Distinct, id => Assert.Contains(id, new[] { Bread, Meat })));
    }

    [Fact]
    public void A_drinks_search_lists_only_drinks_and_a_dishes_search_none()
    {
        var drinks = RecipeSearch.Find(AllOpen(), Active, Catalogue, drinks: true, 40);
        var dishes = RecipeSearch.Find(AllOpen(), Active, Catalogue, drinks: false, 40);

        Assert.NotEmpty(drinks);
        Assert.All(drinks, f => Assert.True(DishValue.IsDrink(f.Grid, Catalogue)));
        Assert.All(dishes, f => Assert.False(DishValue.IsDrink(f.Grid, Catalogue)));
    }

    [Fact]
    public void Water_alone_is_a_drink()
    {
        var cells = Enumerable.Repeat(SearchCell.Blank, RecipeGrid.Cells).ToList();
        cells[4] = SearchCell.Open;

        var found = RecipeSearch.Find(cells, [Water], Catalogue, drinks: true, 5);

        Assert.Equal(Water, Assert.Single(found).Grid[0]);
    }
}
