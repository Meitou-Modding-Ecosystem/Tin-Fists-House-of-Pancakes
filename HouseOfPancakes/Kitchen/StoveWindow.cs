using System.Numerics;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Game.Host.Input;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The stove's cooking grid window (docs/house-of-pancakes.md "Cooking grid"), opened by the stove's panel button: the ingredients on the left,
/// the 3x3 grid in the middle with its favourite button and name box, and the stove's, favourite and recently ordered recipes on the right. It
/// reads the system's published <see cref="KitchenView"/> on the host's thread and changes the world through commands.
/// </summary>
public sealed class StoveWindow(Func<PancakesSystem?> system, Action<SimCommand> enqueue, Func<long> tick) : IUiExtension
{
    #region Layout

    /// <summary>
    /// The window's size and its top, below the HUD's top bar.
    /// </summary>
    const float Width = 980, Height = 600, Top = 90;

    /// <summary>
    /// The inner margin, a line's height and the gap between controls.
    /// </summary>
    const float Margin = 14, Line = 28, Gap = 6;

    /// <summary>
    /// The side lists' width and a grid cell's side.
    /// </summary>
    const float ListWidth = 250, Cell = 112;

    /// <summary>
    /// The longest name a grid cell shows before it is cut.
    /// </summary>
    const int CellChars = 14;

    #endregion

    #region State

    /// <summary>
    /// The grid being edited.
    /// </summary>
    readonly GridEditor _editor = new();

    /// <summary>
    /// The stove the window is open for (its site id), null while closed.
    /// </summary>
    string? _stove;

    /// <summary>
    /// The stove's shown name.
    /// </summary>
    string _stoveName = "";

    /// <summary>
    /// The name typed in the name box, and the recipe key it was typed for; null while nothing is typed.
    /// </summary>
    (string Key, string Text)? _draft;

    /// <summary>
    /// The registered style and action keys.
    /// </summary>
    Keys _keys = null!;

    /// <summary>
    /// The nodes made this frame, for unique ids.
    /// </summary>
    int _made;

    /// <summary>
    /// The registered keys.
    /// </summary>
    sealed record Keys(string Window, string Title, string Text, string Hint, string Button, string Chosen, string Cell, string CellChosen,
        string Box, string Close, string Ingredient, string GridCell, string Recipe, string Favourite, string Name, string SetStove, string Clear,
        string Answer, string Node);

    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id;

    #endregion

    #region Registration

    /// <inheritdoc />
    public void Register(UiRegistration registration)
    {
        _keys = new Keys(
            registration.RegisterStyle("stove-window", new UiStyle { Background = new Vector4(0.07f, 0.06f, 0.05f, 0.95f) }),
            registration.RegisterStyle("stove-title", Label(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f)),
            registration.RegisterStyle("stove-text", Label(new Vector4(0.92f, 0.92f, 0.88f, 1), 1)),
            registration.RegisterStyle("stove-hint", Label(new Vector4(0.7f, 0.7f, 0.66f, 1), 0.9f)),
            registration.RegisterStyle("stove-button", Button(new Vector4(0.24f, 0.21f, 0.16f, 1))),
            registration.RegisterStyle("stove-chosen", Button(new Vector4(0.55f, 0.42f, 0.18f, 1))),
            registration.RegisterStyle("stove-cell", Button(new Vector4(0.16f, 0.15f, 0.13f, 1))),
            registration.RegisterStyle("stove-cell-chosen", Button(new Vector4(0.62f, 0.48f, 0.2f, 1))),
            registration.RegisterStyle("stove-box", new UiStyle { Background = new Vector4(0.12f, 0.1f, 0.08f, 0.98f) }),
            registration.RegisterAction("stove-close", _ => Close()),
            registration.RegisterAction("stove-ingredient", Ingredient),
            registration.RegisterAction("stove-cell", GridCell),
            registration.RegisterAction("stove-recipe", context => _editor.Load(context.Argument)),
            registration.RegisterAction("stove-favourite", _ => Favourite()),
            registration.RegisterAction("stove-name", Name),
            registration.RegisterAction("stove-set", _ => SetStove()),
            registration.RegisterAction("stove-clear", _ => _editor.ClearAll()),
            registration.RegisterAction("stove-answer", context => _editor.Confirm(context.Argument == "yes")),
            registration.Key("stove"));

        registration.AddBuildingActions(Lines);
        string control = registration.RegisterControl("stove", _ => Window());
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 20);
    }

    /// <summary>
    /// The stove's panel button that opens the window.
    /// </summary>
    IEnumerable<UiBuildingAction> Lines(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record != Ids.Stove || building.SiteId is not { } site) return [];

        return [new UiBuildingAction("Cooking grid", "Set the dish this stove's cook makes.", () => Open(site, building.Name))];
    }

    /// <summary>
    /// A label style.
    /// </summary>
    static UiStyle Label(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    /// <summary>
    /// A button style on <paramref name="background"/>.
    /// </summary>
    static UiStyle Button(Vector4 background) => new()
    {
        Background = background,
        Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
        Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
        TextAlign = "Center",
    };

    #endregion

    #region Actions

    /// <summary>
    /// Opens the window for a stove, its grid showing the stove's recipe.
    /// </summary>
    void Open(string site, string name)
    {
        _stove = site;
        _stoveName = name;
        _draft = null;
        _editor.ClearAll();
        if (system()?.View.Stoves.GetValueOrDefault(site) is { } key) _editor.Load(key);
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    void Close() => _stove = null;

    /// <summary>
    /// An ingredient's events: released over a grid cell it fills that cell (a drag and drop), released over itself it fills the selected cell.
    /// </summary>
    void Ingredient(UiActionContext context)
    {
        if (context.Kind != UiEventKind.Release) return;

        if (CellOf(context.Over) is { } cell) _editor.Drop(context.Argument, cell);
        else if (context.Over == context.Node) _editor.Fill(context.Argument);
    }

    /// <summary>
    /// A grid cell's press: the left button selects it, the right clears it.
    /// </summary>
    void GridCell(UiActionContext context)
    {
        if (context.Kind != UiEventKind.Press || !int.TryParse(context.Argument, out int cell)) return;

        if (context.Button == MouseButton.Right) _editor.Clear(cell);
        else _editor.Select(cell);
    }

    /// <summary>
    /// Marks the grid's recipe a favourite, or not.
    /// </summary>
    void Favourite()
    {
        var grid = _editor.Grid;
        if (grid.IsEmpty || system() is not { } kitchen) return;

        bool on = kitchen.View.Find(grid.Key)?.Favourite != true;
        Send(new FavouriteRecipeCommand(grid.Key, on) { Tick = 0 });
    }

    /// <summary>
    /// The name box's events: each change is kept as typed, Enter saves it as the recipe's name (empty: back to the made one).
    /// </summary>
    void Name(UiActionContext context)
    {
        var grid = _editor.Grid;
        if (grid.IsEmpty) return;

        if (context.Kind == UiEventKind.Text) _draft = (grid.Key, context.Text);
        if (context.Kind != UiEventKind.Submit) return;

        Send(new RenameRecipeCommand(grid.Key, context.Text) { Tick = 0 });
        _draft = null;
    }

    /// <summary>
    /// Sets the grid's recipe on the stove (an empty grid clears it), saving a typed name with it.
    /// </summary>
    void SetStove()
    {
        if (_stove is not { } site) return;

        var grid = _editor.Grid;
        if (_draft is { } draft && draft.Key == grid.Key) Send(new RenameRecipeCommand(grid.Key, draft.Text) { Tick = 0 });
        Send(new SetStoveRecipeCommand(site, grid.Key) { Tick = 0 });
        _draft = null;
    }

    /// <summary>
    /// Queues a command for the next tick.
    /// </summary>
    void Send(SimCommand command) => enqueue(command with { Tick = tick() });

    /// <summary>
    /// The grid cell a node id names, or null.
    /// </summary>
    int? CellOf(string node)
    {
        string prefix = $"{_keys.Node}.cell";
        return node.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(node[prefix.Length..], out int cell) ? cell : null;
    }

    #endregion

    #region Window

    /// <summary>
    /// The window's node this frame: hidden while closed or before the first world.
    /// </summary>
    UiNode Window()
    {
        _made = 0;
        if (_stove is null || system() is not { } kitchen) return new UiNode(_keys.Node) { Visible = false };

        var placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: Top);
        var window = new UiNode(_keys.Node) { Placement = placement, Style = _keys.Window };
        window.Children.Add(Text($"Cooking grid: {_stoveName}", _keys.Title, Margin, Margin, Width - 3 * Margin - 80));
        window.Children.Add(Press("Close", _keys.Close, "", Width - Margin - 80, Margin, 80));

        Ingredients(window, kitchen);
        Grid(window, kitchen);
        Recipes(window, kitchen);
        if (_editor.Pending is { } pending) window.Children.Add(Question(kitchen, pending));
        return window;
    }

    /// <summary>
    /// The left list: every ingredient, to click into the selected cell or drag onto one.
    /// </summary>
    void Ingredients(UiNode window, PancakesSystem kitchen)
    {
        float top = Margin + Line + Gap;
        window.Children.Add(Text("Ingredients", _keys.Text, Margin, top, ListWidth));
        var list = Scroll("ingredients", Margin, top + Line, ListWidth, Height - top - Line - Margin);
        foreach (var ingredient in kitchen.Catalogue.All)
        {
            var button = Press(ingredient.Name, _keys.Ingredient, ingredient.Id, 0, 0, ListWidth - 20, height: Line - 4);
            list.Children.Add(Pointer(button, UiPointerEvents.Release | UiPointerEvents.Drag));
        }

        window.Children.Add(list);
    }

    /// <summary>
    /// The middle: the favourite button, the 3x3 grid, the name box, the dish's numbers and the Set and Clear buttons.
    /// </summary>
    void Grid(UiNode window, PancakesSystem kitchen)
    {
        var grid = _editor.Grid;
        var view = kitchen.View;
        float left = Margin + ListWidth + 3 * Margin;
        float width = 3 * Cell + 2 * Gap;
        float top = Margin + Line + Gap;

        bool favourite = !grid.IsEmpty && view.Find(grid.Key)?.Favourite == true;
        window.Children.Add(Press(favourite ? "Favourite (press to unmark)" : "Mark as favourite", _keys.Favourite, "", left, top, width,
            style: favourite ? _keys.Chosen : _keys.Button, enabled: !grid.IsEmpty));
        top += Line + Gap;

        for (int cell = 0; cell < RecipeGrid.Cells; cell++) window.Children.Add(GridCellNode(kitchen, cell, left, top));
        top += 3 * Cell + 2 * Gap + Gap;

        window.Children.Add(NameBox(kitchen, grid, left, top, width));
        top += Line + Gap;
        window.Children.Add(Text(Numbers(kitchen, grid), _keys.Hint, left, top, width));
        top += Line;
        window.Children.Add(Text("Click a cell, then an ingredient. Drag an ingredient onto a cell. Right click clears.", _keys.Hint, left, top,
            width));
        top += Line + Gap;

        float half = (width - Gap) / 2;
        window.Children.Add(Press("Set on stove", _keys.SetStove, "", left, top, half));
        window.Children.Add(Press("Clear grid", _keys.Clear, "", left + half + Gap, top, half));
    }

    /// <summary>
    /// One grid cell: its ingredient's name (cut to fit), highlighted while selected.
    /// </summary>
    UiNode GridCellNode(PancakesSystem kitchen, int cell, float left, float top)
    {
        string id = _editor[cell];
        string caption = id.Length == 0 ? "" : Cut(kitchen.Catalogue.Find(id)?.Name ?? id, CellChars);
        float x = left + cell % RecipeGrid.Size * (Cell + Gap), y = top + cell / RecipeGrid.Size * (Cell + Gap);
        string style = _editor.Selected == cell ? _keys.CellChosen : _keys.Cell;
        return new UiNode($"{_keys.Node}.cell{cell}", UiNodeKind.Button)
        {
            Placement = new UiPlacement(Cell, Cell, Left: x, Top: y), Style = style, Text = caption, Action = _keys.GridCell,
            Argument = cell.ToString(System.Globalization.CultureInfo.InvariantCulture), Pointer = UiPointerEvents.Buttons,
            Tooltip = id.Length == 0 ? "" : kitchen.Catalogue.Find(id)?.Name ?? id,
        };
    }

    /// <summary>
    /// The name box: the recipe's name (the player's own, else the made one, or what is being typed), editable.
    /// </summary>
    UiNode NameBox(PancakesSystem kitchen, RecipeGrid grid, float left, float top, float width)
    {
        string name = grid.IsEmpty ? "" : _draft is { } draft && draft.Key == grid.Key ? draft.Text : ShownName(kitchen, grid);
        return new UiNode(NextId("name"), UiNodeKind.TextBox)
        {
            Placement = new UiPlacement(width, Line, Left: left, Top: top), Text = name, Action = _keys.Name, MaxLength = 64,
            Enabled = !grid.IsEmpty, Tooltip = "The dish's name. Type a new one and press Enter to keep it.",
        };
    }

    /// <summary>
    /// The right list: the stove's recipe, then favourites, then recipes guests ordered, newest first.
    /// </summary>
    void Recipes(UiNode window, PancakesSystem kitchen)
    {
        float left = Width - Margin - ListWidth;
        float top = Margin + Line + Gap;
        window.Children.Add(Text("Recipes", _keys.Text, left, top, ListWidth));
        var list = Scroll("recipes", left, top + Line, ListWidth, Height - top - Line - Margin);
        foreach (var recipe in Listed(kitchen.View)) list.Children.Add(Press(recipe.Name, _keys.Recipe, recipe.Key, 0, 0, ListWidth - 20, Line - 4));

        if (list.Children.Count == 0) list.Children.Add(Text("Favourites and ordered dishes show here.", _keys.Hint, 0, 0, ListWidth - 20));
        window.Children.Add(list);
    }

    /// <summary>
    /// The recipes the right list shows: the stove's own first, then favourites, then ordered ones, newest first.
    /// </summary>
    IEnumerable<RecipeView> Listed(KitchenView view)
    {
        string? own = _stove is { } site ? view.Stoves.GetValueOrDefault(site) : null;
        return view.Recipes
            .Where(r => r.Key == own || r.Favourite || r.LastOrdered >= 0)
            .OrderByDescending(r => r.Key == own)
            .ThenByDescending(r => r.Favourite)
            .ThenByDescending(r => r.LastOrdered)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The overwrite question over the grid.
    /// </summary>
    UiNode Question(PancakesSystem kitchen, string pending)
    {
        const float boxWidth = 420, boxHeight = 110;
        var box = new UiNode(NextId("question"))
        {
            Placement = new UiPlacement(boxWidth, boxHeight, Left: (Width - boxWidth) / 2, Top: (Height - boxHeight) / 2), Style = _keys.Box,
        };
        string name = ShownName(kitchen, RecipeGrid.FromKey(pending));
        box.Children.Add(Text($"Replace the grid with {name}?", _keys.Text, Margin, Margin, boxWidth - 2 * Margin));
        float half = (boxWidth - 2 * Margin - Gap) / 2;
        box.Children.Add(Press("Replace", _keys.Answer, "yes", Margin, boxHeight - Margin - Line, half));
        box.Children.Add(Press("Keep my grid", _keys.Answer, "no", Margin + half + Gap, boxHeight - Margin - Line, half));
        return box;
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

    /// <summary>
    /// The name a grid shows: its book entry's, else the one it would be given.
    /// </summary>
    static string ShownName(PancakesSystem kitchen, RecipeGrid grid)
    {
        var view = kitchen.View;
        return view.Find(grid.Key)?.Name ?? RecipeNamer.Name(grid, kitchen.Catalogue, view.Seed);
    }

    #endregion

    #region Nodes

    /// <summary>
    /// A label.
    /// </summary>
    UiNode Text(string text, string style, float left, float top, float width) => new(NextId("label"), UiNodeKind.Label)
    {
        Placement = new UiPlacement(width, Line, Left: left, Top: top), Style = style, Text = text,
    };

    /// <summary>
    /// A button running <paramref name="action"/> with <paramref name="argument"/>.
    /// </summary>
    UiNode Press(string caption, string action, string argument, float left, float top, float width, float height = Line,
        string? style = null, bool enabled = true) => new(NextId("button"), UiNodeKind.Button)
    {
        Placement = new UiPlacement(width, height, Left: left, Top: top), Style = style ?? _keys.Button, Text = caption, Action = action,
        Argument = argument, Enabled = enabled,
    };

    /// <summary>
    /// A scrolling column whose children stack top to bottom.
    /// </summary>
    UiNode Scroll(string name, float left, float top, float width, float height) => new($"{_keys.Node}.{name}", UiNodeKind.ScrollView)
    {
        Placement = new UiPlacement(width, height, Left: left, Top: top), Flow = UiFlow.Column, Gap = 4,
    };

    /// <summary>
    /// The same button asking for these pointer events.
    /// </summary>
    static UiNode Pointer(UiNode button, UiPointerEvents events) => new(button.Id, button.Kind)
    {
        Placement = button.Placement, Style = button.Style, Text = button.Text, Action = button.Action, Argument = button.Argument,
        Pointer = events,
    };

    /// <summary>
    /// A node id unique in this frame.
    /// </summary>
    string NextId(string kind) => $"{_keys.Node}.{kind}{_made++}";

    /// <summary>
    /// The text cut to <paramref name="most"/> characters.
    /// </summary>
    static string Cut(string text, int most) => text.Length <= most ? text : text[..(most - 1)] + ".";

    #endregion
}
