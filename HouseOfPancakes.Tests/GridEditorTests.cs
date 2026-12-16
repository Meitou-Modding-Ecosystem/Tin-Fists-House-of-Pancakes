using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The stove window's grid: picking a cell, filling it from the list, dropping, clearing and loading a recipe over a grid in progress
/// (docs/house-of-pancakes.md "Cooking grid").
/// </summary>
public sealed class GridEditorTests
{
    [Fact]
    public void Filling_moves_the_selection_to_the_next_empty_cell()
    {
        var editor = new GridEditor();
        editor.Drop(Kitchen.Bread, 1);
        editor.Select(0);

        editor.Fill(Kitchen.Meat);

        Assert.Equal(Kitchen.Meat, editor[0]);
        Assert.Equal(2, editor.Selected);
    }

    [Fact]
    public void Filling_without_a_selected_cell_does_nothing()
    {
        var editor = new GridEditor();

        editor.Fill(Kitchen.Meat);

        Assert.True(editor.Grid.IsEmpty);
    }

    [Fact]
    public void Filling_the_last_empty_cell_lets_go_of_the_selection()
    {
        var editor = new GridEditor();
        for (int cell = 1; cell < RecipeGrid.Cells; cell++) editor.Drop(Kitchen.Bread, cell);
        editor.Select(0);

        editor.Fill(Kitchen.Egg);

        Assert.Equal(-1, editor.Selected);
    }

    [Fact]
    public void Selecting_the_selected_cell_lets_go_of_it()
    {
        var editor = new GridEditor();
        editor.Select(4);

        editor.Select(4);

        Assert.Equal(-1, editor.Selected);
    }

    [Fact]
    public void Clearing_empties_one_cell_and_clear_all_empties_the_grid()
    {
        var editor = new GridEditor();
        editor.Drop(Kitchen.Bread, 0);
        editor.Drop(Kitchen.Meat, 4);

        editor.Clear(0);
        Assert.Equal("", editor[0]);
        Assert.Equal(Kitchen.Meat, editor[4]);

        editor.ClearAll();
        Assert.True(editor.Grid.IsEmpty);
    }

    [Fact]
    public void Loading_into_an_empty_grid_fills_it_at_once()
    {
        var editor = new GridEditor();
        var recipe = Kitchen.Grid([Kitchen.Bread, Kitchen.Meat, null], Kitchen.Empty, Kitchen.Empty);

        editor.Load(recipe.Key);

        Assert.Null(editor.Pending);
        Assert.Equal(recipe.Key, editor.Grid.Key);
    }

    [Fact]
    public void Loading_over_a_grid_in_progress_waits_for_an_answer()
    {
        var editor = new GridEditor();
        editor.Drop(Kitchen.Egg, 8);
        var recipe = Kitchen.Grid([Kitchen.Bread, Kitchen.Meat, null], Kitchen.Empty, Kitchen.Empty);

        editor.Load(recipe.Key);
        Assert.Equal(recipe.Key, editor.Pending);
        Assert.Equal(Kitchen.Egg, editor[8]);

        editor.Confirm(yes: true);
        Assert.Null(editor.Pending);
        Assert.Equal(recipe.Key, editor.Grid.Key);
    }

    [Fact]
    public void Keeping_the_grid_drops_the_waiting_recipe()
    {
        var editor = new GridEditor();
        editor.Drop(Kitchen.Egg, 8);

        editor.Load(Kitchen.Grid([Kitchen.Bread, null, null], Kitchen.Empty, Kitchen.Empty).Key);
        editor.Confirm(yes: false);

        Assert.Null(editor.Pending);
        Assert.Equal(Kitchen.Egg, editor[8]);
        Assert.Equal("", editor[0]);
    }

    [Fact]
    public void A_right_click_marks_an_empty_cell_x_and_the_search_keeps_it_blank()
    {
        var editor = new GridEditor();
        editor.Drop(Kitchen.Bread, 0);

        editor.ClearOrBlank(4);
        editor.ClearOrBlank(0);

        Assert.True(editor.IsBlank(4));
        Assert.Equal("", editor[0]);
        Assert.True(editor.SearchCells[4].Blocked);
        Assert.False(editor.SearchCells[0].Blocked);

        editor.ClearOrBlank(4);
        Assert.False(editor.IsBlank(4));
    }

    [Fact]
    public void Filling_skips_x_cells_and_fixes_filled_ones_for_the_search()
    {
        var editor = new GridEditor();
        editor.ClearOrBlank(1);
        editor.Select(0);

        editor.Fill(Kitchen.Meat);

        Assert.Equal(2, editor.Selected);
        Assert.Equal(Kitchen.Meat, editor.SearchCells[0].Holds);
    }
}
