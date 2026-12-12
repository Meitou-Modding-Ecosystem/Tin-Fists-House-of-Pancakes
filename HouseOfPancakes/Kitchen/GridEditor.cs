using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The grid a cooking window edits (docs/house-of-pancakes.md "Cooking grid"): click a cell to select it, then an ingredient to fill it (or drag
/// the ingredient onto a cell); right click clears a cell; a recipe from the list fills the whole grid, asking first when that would overwrite
/// cells. Pure state, read and changed on the host's thread.
/// </summary>
public sealed class GridEditor
{
    /// <summary>
    /// The cells, row by row; "" is empty.
    /// </summary>
    readonly string[] _cells = new string[RecipeGrid.Cells];

    /// <summary>
    /// An empty grid with no cell selected.
    /// </summary>
    public GridEditor() => Array.Fill(_cells, "");

    /// <summary>
    /// The selected cell, -1 for none.
    /// </summary>
    public int Selected { get; private set; } = -1;

    /// <summary>
    /// The recipe key waiting for the player to confirm it may overwrite the grid, or null.
    /// </summary>
    public string? Pending { get; private set; }

    /// <summary>
    /// The grid as it stands.
    /// </summary>
    public RecipeGrid Grid => new(_cells);

    /// <summary>
    /// The ingredient in a cell, "" when empty.
    /// </summary>
    public string this[int cell] => _cells[cell];

    /// <summary>
    /// Selects a cell, or lets go of it when it was selected.
    /// </summary>
    public void Select(int cell) => Selected = Selected == cell ? -1 : cell;

    /// <summary>
    /// Puts an ingredient in the selected cell, then selects the next empty cell after it (none when the grid is full). Nothing without a
    /// selected cell.
    /// </summary>
    public void Fill(string ingredient)
    {
        if (Selected < 0) return;

        _cells[Selected] = ingredient;
        Selected = NextEmpty(Selected);
    }

    /// <summary>
    /// Puts an ingredient in a cell it was dropped on.
    /// </summary>
    public void Drop(string ingredient, int cell) => _cells[cell] = ingredient;

    /// <summary>
    /// Empties a cell.
    /// </summary>
    public void Clear(int cell) => _cells[cell] = "";

    /// <summary>
    /// Empties every cell.
    /// </summary>
    public void ClearAll()
    {
        Array.Fill(_cells, "");
        Selected = -1;
        Pending = null;
    }

    /// <summary>
    /// Fills the grid with a recipe: at once when the grid is empty, else it waits for <see cref="Confirm"/>.
    /// </summary>
    public void Load(string key)
    {
        if (Grid.IsEmpty)
        {
            Set(key);
            return;
        }

        Pending = key;
    }

    /// <summary>
    /// Answers the overwrite question: yes fills the grid with the waiting recipe, no keeps the grid.
    /// </summary>
    public void Confirm(bool yes)
    {
        if (yes && Pending is { } key) Set(key);
        Pending = null;
    }

    /// <summary>
    /// Fills the grid with a recipe's cells as they are kept (slid to the top left).
    /// </summary>
    void Set(string key)
    {
        var grid = RecipeGrid.FromKey(key);
        for (int i = 0; i < RecipeGrid.Cells; i++) _cells[i] = grid[i];

        Selected = -1;
    }

    /// <summary>
    /// The first empty cell after <paramref name="cell"/>, wrapping round; -1 when none is empty.
    /// </summary>
    int NextEmpty(int cell)
    {
        for (int step = 1; step < RecipeGrid.Cells; step++)
        {
            int next = (cell + step) % RecipeGrid.Cells;
            if (_cells[next].Length == 0) return next;
        }

        return -1;
    }
}
