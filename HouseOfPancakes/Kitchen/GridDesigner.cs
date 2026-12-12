using System.Globalization;
using HouseOfPancakes.Recipes;
using Meitou.Game.Host.Input;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The 3x3 recipe grid both the stove and the Welcome stand show (docs/house-of-pancakes.md "Cooking grid"): ingredient buttons that fill or drop
/// onto cells, the cells (right click clears; with <paramref name="blanks"/> it marks an empty cell X), the favourite button, the name box, the
/// recipe's numbers and the overwrite question. <paramref name="send"/> queues a command stamped with the tick.
/// </summary>
public sealed class GridDesigner(UiParts parts, Func<PancakesSystem?> system, Action<SimCommand> send, bool blanks, float cell)
{
    #region State

    /// <summary>
    /// The gap between cells.
    /// </summary>
    const float Gap = 6;

    /// <summary>
    /// The most characters a cell's caption shows.
    /// </summary>
    const int CellChars = 14;

    /// <summary>
    /// The name typed into the box but not yet saved, with the recipe it was typed for.
    /// </summary>
    (string Key, string Text)? _draft;

    /// <summary>
    /// The registered actions.
    /// </summary>
    Keys _keys = null!;

    /// <summary>
    /// The registered action keys.
    /// </summary>
    sealed record Keys(string Ingredient, string GridCell, string Favourite, string Name, string Answer, string Load);

    /// <summary>
    /// The grid being edited.
    /// </summary>
    public GridEditor Editor { get; } = new();

    /// <summary>
    /// The grid's width.
    /// </summary>
    public float Width => 3 * cell + 2 * Gap;

    /// <summary>
    /// The action a recipe button runs to load its recipe (argument: the key).
    /// </summary>
    public string LoadAction => _keys.Load;

    #endregion

    #region Registration and actions

    /// <summary>
    /// Registers the grid's actions under <paramref name="prefix"/>.
    /// </summary>
    public void Register(UiRegistration registration, string prefix) => _keys = new Keys(
        registration.RegisterAction(prefix + "-ingredient", Ingredient),
        registration.RegisterAction(prefix + "-cell", GridCell),
        registration.RegisterAction(prefix + "-favourite", _ => Favourite()),
        registration.RegisterAction(prefix + "-name", Name),
        registration.RegisterAction(prefix + "-answer", context => Editor.Confirm(context.Argument == "yes")),
        registration.RegisterAction(prefix + "-load", context => Editor.Load(context.Argument)));

    /// <summary>
    /// Empties the grid and forgets a typed name.
    /// </summary>
    public void Reset()
    {
        Editor.ClearAll();
        _draft = null;
    }

    /// <summary>
    /// Saves a name typed for the grid's recipe but not yet saved with Enter.
    /// </summary>
    public void SaveDraft()
    {
        var grid = Editor.Grid;
        if (_draft is { } draft && draft.Key == grid.Key) send(new RenameRecipeCommand(grid.Key, draft.Text) { Tick = 0 });
        _draft = null;
    }

    /// <summary>
    /// An ingredient's events: released over a grid cell it fills that cell (a drag and drop), released over itself it fills the selected cell.
    /// </summary>
    void Ingredient(UiActionContext context)
    {
        if (context.Kind != UiEventKind.Release) return;

        if (CellOf(context.Over) is { } target) Editor.Drop(context.Argument, target);
        else if (context.Over == context.Node) Editor.Fill(context.Argument);
    }

    /// <summary>
    /// A grid cell's press: the left button selects it, the right clears it (or marks it X).
    /// </summary>
    void GridCell(UiActionContext context)
    {
        if (context.Kind != UiEventKind.Press || !int.TryParse(context.Argument, CultureInfo.InvariantCulture, out int index)) return;

        if (context.Button != MouseButton.Right) Editor.Select(index);
        else if (blanks) Editor.ClearOrBlank(index);
        else Editor.Clear(index);
    }

    /// <summary>
    /// Marks the grid's recipe a favourite, or not.
    /// </summary>
    void Favourite()
    {
        var grid = Editor.Grid;
        if (grid.IsEmpty || system() is not { } kitchen) return;

        bool on = kitchen.View.Find(grid.Key)?.Favourite != true;
        send(new FavouriteRecipeCommand(grid.Key, on) { Tick = 0 });
    }

    /// <summary>
    /// The name box's events: each change is kept as typed, Enter saves it as the recipe's name (empty: back to the made one).
    /// </summary>
    void Name(UiActionContext context)
    {
        var grid = Editor.Grid;
        if (grid.IsEmpty) return;

        if (context.Kind == UiEventKind.Text) _draft = (grid.Key, context.Text);
        if (context.Kind != UiEventKind.Submit) return;

        send(new RenameRecipeCommand(grid.Key, context.Text) { Tick = 0 });
        _draft = null;
    }

    /// <summary>
    /// The grid cell a node id names, or null.
    /// </summary>
    int? CellOf(string node)
    {
        string prefix = $"{parts.Node}.cell";
        return node.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(node[prefix.Length..], out int index) ? index : null;
    }

    #endregion

    #region Nodes

    /// <summary>
    /// An ingredient's button: click to fill the selected cell, drag onto a cell.
    /// </summary>
    public UiNode IngredientButton(string id, string caption, float width, float left = 0) =>
        UiParts.Pointer(parts.Press(caption, _keys.Ingredient, id, left, 0, width, UiParts.Line - 4), UiPointerEvents.Release | UiPointerEvents.Drag);

    /// <summary>
    /// The favourite button, the cells, the name box, the numbers and the hint, from <paramref name="top"/> down; the height used.
    /// </summary>
    public float Build(UiNode window, PancakesSystem kitchen, float left, float top)
    {
        float start = top;
        var grid = Editor.Grid;
        bool favourite = !grid.IsEmpty && kitchen.View.Find(grid.Key)?.Favourite == true;
        window.Children.Add(parts.Press(favourite ? "Favourite (press to unmark)" : "Mark as favourite", _keys.Favourite, "", left, top, Width,
            style: favourite ? parts.Styles.Chosen : parts.Styles.Button, enabled: !grid.IsEmpty));
        top += UiParts.Line + Gap;

        for (int index = 0; index < RecipeGrid.Cells; index++) window.Children.Add(CellNode(kitchen, index, left, top));
        top += Width + Gap;

        window.Children.Add(NameBox(kitchen, grid, left, top));
        top += UiParts.Line + Gap;
        window.Children.Add(parts.Text(Numbers(kitchen, grid), parts.Styles.Hint, left, top, Width));
        top += UiParts.Line;
        window.Children.Add(parts.Text(Hint, parts.Styles.Hint, left, top, Width));
        return top + UiParts.Line - start;
    }

    /// <summary>
    /// The overwrite question over a window of the given size, or null when none is waiting.
    /// </summary>
    public UiNode? Question(PancakesSystem kitchen, float windowWidth, float windowHeight)
    {
        if (Editor.Pending is not { } pending) return null;

        const float boxWidth = 420, boxHeight = 110, margin = 14;
        var box = parts.Panel("question", parts.Styles.Box, (windowWidth - boxWidth) / 2, (windowHeight - boxHeight) / 2, boxWidth, boxHeight);
        string name = ShownName(kitchen, RecipeGrid.FromKey(pending));
        box.Children.Add(parts.Text($"Replace the grid with {name}?", parts.Styles.Text, margin, margin, boxWidth - 2 * margin));
        float half = (boxWidth - 2 * margin - Gap) / 2;
        float bottom = boxHeight - margin - UiParts.Line;
        box.Children.Add(parts.Press("Replace", _keys.Answer, "yes", margin, bottom, half));
        box.Children.Add(parts.Press("Keep my grid", _keys.Answer, "no", margin + half + Gap, bottom, half));
        return box;
    }

    /// <summary>
    /// A recipe's name as the book shows it, or as it would be named.
    /// </summary>
    public static string ShownName(PancakesSystem kitchen, RecipeGrid grid) =>
        kitchen.View.Find(grid.Key)?.Name ?? RecipeNamer.Name(grid, kitchen.Catalogue, kitchen.View.Seed);

    /// <summary>
    /// How the grid is used.
    /// </summary>
    string Hint => blanks
        ? "Click a cell, then an ingredient, or drag one on. Right click clears a cell, or marks an empty one X."
        : "Click a cell, then an ingredient. Drag an ingredient onto a cell. Right click clears.";

    /// <summary>
    /// One grid cell: its ingredient's name, X when marked, highlighted while selected.
    /// </summary>
    UiNode CellNode(PancakesSystem kitchen, int index, float left, float top)
    {
        string id = Editor[index];
        string name = id.Length == 0 ? "" : kitchen.Catalogue.Find(id)?.Name ?? id;
        string caption = Editor.IsBlank(index) ? "X" : UiParts.Cut(name, CellChars);
        float x = left + index % RecipeGrid.Size * (cell + Gap), y = top + index / RecipeGrid.Size * (cell + Gap);
        string style = Editor.Selected == index ? parts.Styles.CellChosen : parts.Styles.Cell;
        return new UiNode($"{parts.Node}.cell{index}", UiNodeKind.Button)
        {
            Placement = new UiPlacement(cell, cell, Left: x, Top: y), Style = style, Text = caption, Action = _keys.GridCell,
            Argument = index.ToString(CultureInfo.InvariantCulture), Pointer = UiPointerEvents.Buttons, Tooltip = name,
        };
    }

    /// <summary>
    /// The name box: the typed name while one is being typed, else the recipe's name.
    /// </summary>
    UiNode NameBox(PancakesSystem kitchen, RecipeGrid grid, float left, float top)
    {
        string name = grid.IsEmpty ? "" : _draft is { } draft && draft.Key == grid.Key ? draft.Text : ShownName(kitchen, grid);
        return parts.TextBox(name, _keys.Name, left, top, Width, 64, "The dish's name. Type a new one and press Enter to keep it.", !grid.IsEmpty);
    }

    /// <summary>
    /// The dish's worth, how filling it is and the service quality it gives.
    /// </summary>
    static string Numbers(PancakesSystem kitchen, RecipeGrid grid)
    {
        if (grid.IsEmpty) return "An empty grid.";

        var catalogue = kitchen.Catalogue;
        string kind = DishValue.IsDrink(grid, catalogue) ? "Drink" : "Dish";
        return $"{kind}: worth {DishValue.Worth(grid, catalogue)} cats, nutrition {DishValue.Nutrition(grid, catalogue):0}, "
            + $"service quality +{DishValue.Quality(grid, catalogue)}%";
    }

    #endregion
}
