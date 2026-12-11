namespace HouseOfPancakes.Recipes;

/// <summary>
/// A 3x3 grid of ingredient record ids, row by row from the top left ("" an empty cell). A recipe is its <see cref="Canonical"/> grid: the filled
/// cells slid up and left as far as they go, so one shape smaller than the grid is the same recipe wherever it sits, while rotations and mirror
/// images stay different recipes (docs/house-of-pancakes.md "Recipes").
/// </summary>
public sealed class RecipeGrid : IEquatable<RecipeGrid>
{
    /// <summary>
    /// Cells across and down.
    /// </summary>
    public const int Size = 3;

    /// <summary>
    /// Cells in the grid.
    /// </summary>
    public const int Cells = Size * Size;

    /// <summary>
    /// What separates the cells in a <see cref="Key"/>.
    /// </summary>
    const char Separator = '|';

    /// <summary>
    /// The cells, row by row; "" is empty.
    /// </summary>
    readonly string[] _cells;

    /// <summary>
    /// A grid of these nine cells (null or "" empty).
    /// </summary>
    public RecipeGrid(IReadOnlyList<string?> cells)
    {
        if (cells.Count != Cells) throw new ArgumentException($"A grid has {Cells} cells, not {cells.Count}.", nameof(cells));

        _cells = [.. cells.Select(c => c ?? "")];
    }

    /// <summary>
    /// The empty grid.
    /// </summary>
    public static RecipeGrid Empty { get; } = new(new string?[Cells]);

    /// <summary>
    /// The record id in the cell at <paramref name="row"/> and <paramref name="column"/>, "" when empty.
    /// </summary>
    public string this[int row, int column] => _cells[row * Size + column];

    /// <summary>
    /// The record id in cell <paramref name="index"/> (row x 3 + column), "" when empty.
    /// </summary>
    public string this[int index] => _cells[index];

    /// <summary>
    /// The same grid with cell <paramref name="index"/> set to <paramref name="id"/> ("" clears it).
    /// </summary>
    public RecipeGrid With(int index, string id)
    {
        var cells = (string?[])_cells.Clone();
        cells[index] = id;
        return new RecipeGrid(cells);
    }

    #region Shape

    /// <summary>
    /// How many cells hold an ingredient.
    /// </summary>
    public int Filled => _cells.Count(c => c.Length > 0);

    /// <summary>
    /// Whether no cell holds anything.
    /// </summary>
    public bool IsEmpty => Filled == 0;

    /// <summary>
    /// The different ingredients, in first-cell order.
    /// </summary>
    public IReadOnlyList<string> Distinct => [.. _cells.Where(c => c.Length > 0).Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// The filled cells' bounding box: first row and column, rows and columns (all 0 for an empty grid).
    /// </summary>
    public (int Row, int Column, int Height, int Width) Bounds()
    {
        int top = Size, left = Size, bottom = -1, right = -1;
        for (int i = 0; i < Cells; i++)
        {
            if (_cells[i].Length == 0) continue;

            int row = i / Size, column = i % Size;
            top = Math.Min(top, row);
            bottom = Math.Max(bottom, row);
            left = Math.Min(left, column);
            right = Math.Max(right, column);
        }

        return bottom < 0 ? (0, 0, 0, 0) : (top, left, bottom - top + 1, right - left + 1);
    }

    /// <summary>
    /// The grid with its filled cells slid to the top left: the recipe it makes.
    /// </summary>
    public RecipeGrid Canonical()
    {
        var (top, left, _, _) = Bounds();
        if (top == 0 && left == 0) return this;

        var cells = new string?[Cells];
        for (int i = 0; i < Cells; i++)
        {
            if (_cells[i].Length == 0) continue;

            cells[(i / Size - top) * Size + i % Size - left] = _cells[i];
        }

        return new RecipeGrid(cells);
    }

    #endregion

    #region Key

    /// <summary>
    /// The recipe's key: the canonical grid's nine cells joined by '|'. Two grids make the same recipe exactly when their keys match.
    /// </summary>
    public string Key => string.Join(Separator, Canonical()._cells);

    /// <summary>
    /// The grid a <see cref="Key"/> names.
    /// </summary>
    public static RecipeGrid FromKey(string key)
    {
        var cells = key.Split(Separator);
        return new RecipeGrid(cells);
    }

    /// <inheritdoc />
    public bool Equals(RecipeGrid? other) => other is not null && _cells.AsSpan().SequenceEqual(other._cells);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as RecipeGrid);

    /// <inheritdoc />
    public override int GetHashCode() => string.Join(Separator, _cells).GetHashCode(StringComparison.Ordinal);

    /// <inheritdoc />
    public override string ToString() => string.Join(Separator, _cells);

    #endregion
}
