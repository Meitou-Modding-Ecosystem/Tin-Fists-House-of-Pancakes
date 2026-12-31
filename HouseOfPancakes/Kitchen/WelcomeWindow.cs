using System.Collections.Immutable;
using System.Globalization;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The Welcome stand's Serving Menu window (docs/house-of-pancakes.md "Welcome stand"), opened by the Serving Menu button on an owned stand's
/// panel: every ingredient on the left with its count in the base and an approve switch, the 3x3 grid in the middle (right click marks an empty
/// cell X) with Check Recipes, the found recipes on the right with a menu switch, the menu's dishes along the bottom and the opening hours. Its
/// Performance button opens the Restaurant performance window (<paramref name="performance"/>; no button without it).
/// </summary>
public sealed class WelcomeWindow(Func<IKitchenScreen?> system, Action<SimCommand> enqueue, Func<long> tick, Action? performance = null)
    : IUiExtension
{
    #region Layout

    /// <summary>
    /// The window's size where the screen has room, its distance from the top of the screen and the room it keeps from the screen's other
    /// edges.
    /// </summary>
    const float Wide = 1560, Tall = 680, Top = 20, Edge = 20;

    /// <summary>
    /// The width of the middle column (the grid and Check Recipes).
    /// </summary>
    const float CentreWidth = 516;

    /// <summary>
    /// The margin around the window's contents and the gap between rows.
    /// </summary>
    const float Margin = 14, Gap = 6;

    /// <summary>
    /// The ingredient list's width, a grid cell's side, the switches' width and the menu strip's height.
    /// </summary>
    const float ListWidth = 300, Cell = 80, Switch = 56, MenuHeight = 130;

    /// <summary>
    /// The Dish shapes button's width.
    /// </summary>
    const float ShapesButton = 100;

    /// <summary>
    /// The title's width and the Performance button's after it, both before the hours row (<see cref="HoursLeft"/>).
    /// </summary>
    const float TitleWidth = 150, PerformanceButton = 110;

    /// <summary>
    /// Where the hours row starts, after the title and the Performance button.
    /// </summary>
    const float HoursLeft = 320;

    /// <summary>
    /// The width of the grid's menu button, in the room beside the grid.
    /// </summary>
    const float MenuButtonWidth = 110;

    /// <summary>
    /// The room a scroll list keeps on its right for its scroll bar.
    /// </summary>
    const float ScrollBar = 20;

    /// <summary>
    /// Where a list row's button starts, after its switch.
    /// </summary>
    const float AfterSwitch = Switch + Gap;

    /// <summary>
    /// How many recipes Check Recipes finds when no number is typed.
    /// </summary>
    const int DefaultCount = 50;

    #endregion

    #region State

    /// <summary>
    /// Makes the window's nodes.
    /// </summary>
    readonly UiParts _parts = new();

    /// <summary>
    /// This frame's window size: <see cref="Wide"/> by <see cref="Tall"/>, less where the screen is smaller.
    /// </summary>
    float _width = Wide, _height = Tall;

    /// <summary>
    /// This frame, which measures captions; null outside a frame.
    /// </summary>
    UiFrameContext? _frame;

    /// <summary>
    /// The grid.
    /// </summary>
    GridDesigner _grid = null!;

    /// <summary>
    /// The open stand's site id; null while closed.
    /// </summary>
    string? _stand;

    /// <summary>
    /// Whether the left list shows only ingredients the base holds.
    /// </summary>
    bool _inBaseOnly;

    /// <summary>
    /// The number typed into Check Recipes.
    /// </summary>
    string _count = DefaultCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The recipes the last Check Recipes found, and why there are none.
    /// </summary>
    IReadOnlyList<FoundRecipe> _found = [];

    /// <summary>
    /// What the results list says when it is empty.
    /// </summary>
    string _foundNote = "Approve ingredients, then press Check Recipes.";

    /// <summary>
    /// The registered actions.
    /// </summary>
    Keys _keys = null!;

    /// <summary>
    /// Whether the Dish shapes help is open.
    /// </summary>
    bool _shapes;

    /// <summary>
    /// Whether the Tips help is open.
    /// </summary>
    bool _tips;

    /// <summary>
    /// The registered action keys.
    /// </summary>
    sealed record Keys(string Close, string InBase, string Approve, string Count, string Check, string Offer, string Hours, string Shapes, string Tips,
        string Clear, string Performance);

    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id + ".welcome";

    /// <summary>
    /// The recipes the last Check Recipes found.
    /// </summary>
    public IReadOnlyList<FoundRecipe> Found => _found;

    /// <summary>
    /// The grid being edited.
    /// </summary>
    internal GridEditor Editor => _grid.Editor;

    #endregion

    #region Registration and actions

    /// <inheritdoc />
    public void Register(UiRegistration registration)
    {
        _parts.Styles = UiStyles.Register(registration);
        _parts.Node = registration.Key("welcome");
        _grid = new GridDesigner(_parts, system, Send, blanks: true, Cell);
        _grid.Register(registration, "welcome");
        _keys = new Keys(
            registration.RegisterAction("welcome-close", _ => _stand = null),
            registration.RegisterAction("welcome-in-base", _ => _inBaseOnly = !_inBaseOnly),
            registration.RegisterAction("welcome-approve", Approve),
            registration.RegisterAction("welcome-count", context => _count = context.Text),
            registration.RegisterAction("welcome-check", _ => Check()),
            registration.RegisterAction("welcome-offer", Offer),
            registration.RegisterAction("welcome-hours", Hours),
            registration.RegisterAction("welcome-shapes", _ => (_shapes, _tips) = (!_shapes, false)),
            registration.RegisterAction("welcome-tips", _ => (_tips, _shapes) = (!_tips, false)),
            registration.RegisterAction("welcome-clear", _ => _grid.Editor.ClearAll()),
            registration.RegisterAction("welcome-performance", _ => performance?.Invoke()));

        registration.AddBuildingActions(Lines);
        string control = registration.RegisterControl("welcome", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 21);
    }

    /// <summary>
    /// The stand's panel button that opens the window.
    /// </summary>
    IEnumerable<UiBuildingAction> Lines(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record != Ids.WelcomeStand || building.SiteId is not { } site) return [];

        return [new UiBuildingAction("Serving Menu", "Choose the ingredients, the dishes and the opening hours.", () => Open(site))];
    }

    /// <summary>
    /// Opens the window for a stand.
    /// </summary>
    void Open(string site)
    {
        _stand = site;
        _shapes = false;
        _tips = false;
        _grid.Reset();
    }

    /// <summary>
    /// An ingredient's approve switch (argument: the id).
    /// </summary>
    void Approve(UiActionContext context)
    {
        if (system() is not { } kitchen) return;

        bool on = !kitchen.View.Menu.Approved.Contains(context.Argument);
        Send(new ApproveIngredientCommand(context.Argument, on) { Tick = 0 });
    }

    /// <summary>
    /// The grid's menu button or a menu dish's Take off (argument: the key).
    /// </summary>
    void Offer(UiActionContext context)
    {
        if (context.Argument.Length == 0 || system() is not { } kitchen) return;

        bool on = !kitchen.View.Menu.Dishes.Contains(context.Argument);
        Send(new OfferDishCommand(context.Argument, on) { Tick = 0 });
    }

    /// <summary>
    /// An hours or group button (argument: "open+1", "open-1", "close+1", "close-1", "group+1", "group-1", "day+1" or "day-1").
    /// </summary>
    void Hours(UiActionContext context)
    {
        if (system() is not { } kitchen) return;

        var menu = kitchen.View.Menu;
        int step = context.Argument.EndsWith("+1", StringComparison.Ordinal) ? 1 : -1;
        if (context.Argument.StartsWith("group", StringComparison.Ordinal))
        {
            Send(new LargestGroupCommand(menu.LargestGroup + step) { Tick = 0 });
            return;
        }

        if (context.Argument.StartsWith("day", StringComparison.Ordinal))
        {
            Send(new GroupsPerDayCommand(menu.GroupsPerDay + step) { Tick = 0 });
            return;
        }

        int opens = menu.OpensAt, closes = menu.ClosesAt;
        if (context.Argument.StartsWith("open", StringComparison.Ordinal)) opens = Wrap(opens + step, 0);
        else closes = Wrap(closes + step, 1);

        Send(new OpeningHoursCommand(opens, closes) { Tick = 0 });
    }

    /// <summary>
    /// Runs Check Recipes over the approved ingredients and the grid's cells.
    /// </summary>
    public void Check()
    {
        if (system() is not { } kitchen) return;

        var approved = kitchen.View.Menu.Approved;
        int count = int.TryParse(_count, CultureInfo.InvariantCulture, out int typed) ? typed : DefaultCount;
        _found = approved.Count == 0
            ? []
            : RecipeSearch.Find(_grid.Editor.SearchCells, [.. approved], kitchen.Catalogue, drinks: false, count);
        _foundNote = approved.Count == 0 ? "Approve some ingredients first." : "No recipe fits this grid.";
    }

    /// <summary>
    /// Queues a command for the next tick.
    /// </summary>
    void Send(SimCommand command) => enqueue(command with { Tick = tick() });

    /// <summary>
    /// An hour kept within the day, from <paramref name="first"/> to 23 + <paramref name="first"/>.
    /// </summary>
    static int Wrap(int hour, int first) => (hour - first + ServingMenu.DayHours) % ServingMenu.DayHours + first;

    #endregion

    #region Window

    /// <summary>
    /// The window's node this frame: hidden while closed or before the first world.
    /// </summary>
    public UiNode Window(UiFrameContext? frame)
    {
        _parts.Begin();
        _frame = frame;
        if (_stand is null || system() is not { } kitchen) return new UiNode(_parts.Node) { Visible = false };

        _width = Fit(frame?.Viewport.Width ?? 0, Wide, 2 * Edge);
        _height = Fit(frame?.Viewport.Height ?? 0, Tall, Top + Edge);
        var placement = new UiPlacement(_width, _height, Left: new UiLength(-_width / 2, 0.5f), Top: Top);
        var window = new UiNode(_parts.Node) { Placement = placement, Style = _parts.Styles.Window };
        window.Children.Add(_parts.Text("Serving Menu", _parts.Styles.Title, Margin, Margin, TitleWidth));
        window.Children.Add(_parts.Press("Close", _keys.Close, "", _width - Margin - 80, Margin, 80));
        if (performance is not null)
            window.Children.Add(_parts.Press("Performance", _keys.Performance, "", Margin + TitleWidth + Gap, Margin, PerformanceButton,
                tooltip: "Guest satisfaction and the restaurant's income."));
        HoursRow(window, kitchen.View.Menu);

        float listHeight = _height - 2 * Margin - 2 * (UiParts.Line + Gap) - MenuHeight - Gap;
        Ingredients(window, kitchen, listHeight);
        Centre(window, kitchen);
        Results(window, kitchen, listHeight);
        MenuStrip(window, kitchen);
        if (_grid.Question(kitchen, _width, _height) is { } question) window.Children.Add(question);
        if (_shapes) window.Children.Add(ShapeGuide.Box(_parts, frame, _width, _height, _keys.Shapes));
        if (_tips) window.Children.Add(TipGuide.Box(_parts, frame, _width, _height, _keys.Tips));
        return window;
    }

    /// <summary>
    /// A window side: <paramref name="wanted"/>, less where the screen (<paramref name="screen"/>, 0 when unknown) has not room for it and
    /// <paramref name="kept"/> more.
    /// </summary>
    static float Fit(float screen, float wanted, float kept) => screen > 0 ? Math.Min(wanted, screen - kept) : wanted;

    /// <summary>
    /// The found recipes' column: its left edge and width, the rest of the window after the middle column.
    /// </summary>
    (float Left, float Width) ResultsColumn()
    {
        float left = Margin + ListWidth + 2 * Margin + CentreWidth + 2 * Margin;
        return (left, Math.Max(_width - Margin - left, Switch + Gap));
    }

    /// <summary>
    /// The opening hours, the largest group and the groups a day with their buttons, beside the title.
    /// </summary>
    void HoursRow(UiNode window, MenuView menu)
    {
        float left = HoursLeft;
        bool allDay = menu.OpensAt == menu.ClosesAt % ServingMenu.DayHours;
        string text = allDay ? "Open all day" : $"Open {menu.OpensAt}:00 to {menu.ClosesAt}:00";
        window.Children.Add(_parts.Text(text, _parts.Styles.Text, left, Margin, 150));
        left += 150;
        foreach (var (caption, argument) in new[] { ("Opens -", "open-1"), ("Opens +", "open+1"), ("Closes -", "close-1"), ("Closes +", "close+1") })
        {
            window.Children.Add(_parts.Press(caption, _keys.Hours, argument, left, Margin, 60));
            left += 60 + Gap;
        }

        left = Stepper(window, $"{menu.LargestGroup} per group", "group", left, 90);
        Stepper(window, $"{menu.GroupsPerDay} groups a day", "day", left, 110);
    }

    /// <summary>
    /// A number's text and its - and + buttons (arguments "<paramref name="argument"/>-1" and "+1"); where the next control starts.
    /// </summary>
    float Stepper(UiNode window, string text, string argument, float left, float width)
    {
        window.Children.Add(_parts.Text(text, _parts.Styles.Text, left, Margin, width));
        left += width + Gap;
        window.Children.Add(_parts.Press("-", _keys.Hours, argument + "-1", left, Margin, 30));
        window.Children.Add(_parts.Press("+", _keys.Hours, argument + "+1", left + 30 + Gap, Margin, 30));
        return left + 2 * (30 + Gap);
    }

    /// <summary>
    /// Every ingredient (or those in the base), with its count in the base and its approve switch; the name drags onto the grid.
    /// </summary>
    void Ingredients(UiNode window, IKitchenScreen kitchen, float height)
    {
        float top = Margin + UiParts.Line + Gap;
        var stock = _stand is { } stand ? kitchen.View.Stock.GetValueOrDefault(stand) : null;
        window.Children.Add(_parts.Press(_inBaseOnly ? "Showing: in the base" : "Showing: every ingredient", _keys.InBase, "", Margin, top,
            ListWidth, style: _inBaseOnly ? _parts.Styles.Chosen : null));
        var list = _parts.Scroll("ingredients", Margin, top + UiParts.Line + Gap, ListWidth, height);
        var approved = kitchen.View.Menu.Approved;
        foreach (var ingredient in kitchen.Catalogue.All)
        {
            int count = stock?.GetValueOrDefault(ingredient.Id) ?? 0;
            if (_inBaseOnly && count == 0) continue;

            list.Children.Add(Row(Toggle(approved.Contains(ingredient.Id), "On", "Off", _keys.Approve, ingredient.Id),
                _grid.IngredientButton(ingredient.Id, $"{ingredient.Name} ({count})", ListWidth - ScrollBar - AfterSwitch, AfterSwitch),
                ListWidth));
        }

        window.Children.Add(list);
    }

    /// <summary>
    /// The grid and Check Recipes.
    /// </summary>
    void Centre(UiNode window, IKitchenScreen kitchen)
    {
        float left = Margin + ListWidth + 2 * Margin;
        float width = CentreWidth;
        float top = Margin + UiParts.Line + Gap;
        float gridLeft = left + (width - _grid.Width) / 2;
        float cellsTop = top + UiParts.Line + Gap;
        MenuButton(window, kitchen, gridLeft + _grid.Width + Margin, cellsTop);
        window.Children.Add(_parts.Press("Clear grid", _keys.Clear, "", gridLeft + _grid.Width + Margin,
            cellsTop + (RecipeGrid.Size - 1) * (Cell + Gap), MenuButtonWidth, enabled: !GridBare(), tooltip: "Empty every cell of the grid."));
        top += _grid.Build(window, kitchen, gridLeft, top) + Gap;

        window.Children.Add(_parts.Text("How many:", _parts.Styles.Text, left, top, 90));
        window.Children.Add(_parts.TextBox(_count, _keys.Count, left + 90, top, 70, 4, "How many recipes Check Recipes lists (at most 5000)."));
        window.Children.Add(_parts.Press($"Check Recipes: {_count}", _keys.Check, "", left + 166, top, width - 166));
    }

    /// <summary>
    /// The found recipes: each loads into the grid. A name too long for its bar is cut, the whole of it in the bar's tooltip, and sits at the
    /// bar's left.
    /// </summary>
    void Results(UiNode window, IKitchenScreen kitchen, float height)
    {
        var (left, width) = ResultsColumn();
        float top = Margin + UiParts.Line + Gap;
        float buttons = 2 * ShapesButton + Gap;
        window.Children.Add(_parts.Text($"Found: {_found.Count}", _parts.Styles.Text, left, top, Math.Max(width - buttons - Gap, 0)));
        window.Children.Add(_parts.Press("Tips", _keys.Tips, "", left + width - buttons, top, ShapesButton,
            tooltip: "What guests pay, and the menu's rules."));
        window.Children.Add(_parts.Press("Dish shapes", _keys.Shapes, "", left + width - ShapesButton, top, ShapesButton,
            tooltip: "How a grid's shape names its dish."));
        var list = _parts.Scroll("found", left, top + UiParts.Line + Gap, width, height);
        float bar = width - ScrollBar;
        foreach (var found in _found)
        {
            string caption = $"{GridDesigner.ShownName(kitchen, found.Grid)} (+{found.Quality}%)";
            string shown = UiParts.Fit(_frame, caption, bar - 2 * UiParts.TextInset);
            list.Children.Add(_parts.Press(shown, _grid.LoadAction, found.Grid.Key, 0, 0, bar, UiParts.Line - 4, _parts.Styles.ListButton,
                tooltip: caption));
        }

        if (_found.Count == 0) list.Children.Add(_parts.Text(_foundNote, _parts.Styles.Hint, 0, 0, width - ScrollBar));
        window.Children.Add(list);
    }

    /// <summary>
    /// The menu's dishes along the bottom: name, ingredients in three rows and a button to take it off.
    /// </summary>
    void MenuStrip(UiNode window, IKitchenScreen kitchen)
    {
        float top = _height - Margin - MenuHeight;
        float width = (_width - 2 * Margin - (ServingMenu.MaxDishes - 1) * Gap) / ServingMenu.MaxDishes;
        var dishes = kitchen.View.Menu.Dishes;
        for (int k = 0; k < ServingMenu.MaxDishes; k++)
        {
            float left = Margin + k * (width + Gap);
            var box = _parts.Panel("dish", _parts.Styles.Box, left, top, width, MenuHeight);
            if (k < dishes.Length) FillDish(box, kitchen, dishes[k], width);
            else box.Children.Add(_parts.Text("Empty", _parts.Styles.Hint, Gap, Gap, width - 2 * Gap));
            window.Children.Add(box);
        }
    }

    /// <summary>
    /// One menu dish's box.
    /// </summary>
    void FillDish(UiNode box, IKitchenScreen kitchen, string key, float width)
    {
        var grid = RecipeGrid.FromKey(key);
        float inner = width - 2 * Gap;
        box.Children.Add(_parts.Press(UiParts.Cut(GridDesigner.ShownName(kitchen, grid), 26), _grid.LoadAction, key, Gap, Gap, inner));
        for (int row = 0; row < RecipeGrid.Size; row++)
        {
            var names = Enumerable.Range(0, RecipeGrid.Size).Select(column => Short(kitchen, grid[row, column]));
            box.Children.Add(_parts.Text(string.Join(" ", names), _parts.Styles.Hint, Gap, Gap + (row + 1) * 22, inner));
        }

        box.Children.Add(_parts.Press("Take off", _keys.Offer, key, Gap, MenuHeight - Gap - 24, inner, 24));
    }

    /// <summary>
    /// A cell's ingredient in a few letters, "." for an empty cell.
    /// </summary>
    static string Short(IKitchenScreen kitchen, string? id) =>
        id is { Length: > 0 } ? UiParts.Cut(kitchen.Catalogue.Find(id)?.Name ?? id, 9) : ".";

    /// <summary>
    /// A list row of a list <paramref name="width"/> wide: a switch, then a button placed after it (<see cref="AfterSwitch"/>).
    /// </summary>
    UiNode Row(UiNode toggle, UiNode button, float width)
    {
        var row = _parts.Panel("row", "", 0, 0, width - ScrollBar, UiParts.Line - 4);
        row.Children.Add(toggle);
        row.Children.Add(button);
        return row;
    }

    /// <summary>
    /// A switch button showing its state.
    /// </summary>
    UiNode Toggle(bool on, string onCaption, string offCaption, string action, string argument, bool enabled = true, string tooltip = "") =>
        _parts.Press(on ? onCaption : offCaption, action, argument, 0, 0, Switch, UiParts.Line - 4, on ? _parts.Styles.Chosen : null, enabled,
            tooltip);

    /// <summary>
    /// The grid's menu button, beside the grid: adds the grid's dish to the menu or takes it off. Off while the grid is empty, holds an
    /// ingredient that is not approved, the menu is full or already holds a dish of its shape: a short reason under it, the whole in tooltips.
    /// </summary>
    void MenuButton(UiNode window, IKitchenScreen kitchen, float left, float top)
    {
        var grid = _grid.Editor.Grid;
        string key = grid.IsEmpty ? "" : grid.Key;
        if (key.Length > 0 && kitchen.View.Menu.Dishes.Contains(key))
        {
            window.Children.Add(_parts.Press("Remove", _keys.Offer, key, left, top, MenuButtonWidth, style: _parts.Styles.Chosen,
                tooltip: "Take this dish off the menu."));
            return;
        }

        var refusal = AddRefusal(kitchen, grid);
        window.Children.Add(_parts.Press("Add to menu", _keys.Offer, key, left, top, MenuButtonWidth, enabled: refusal is null,
            tooltip: refusal?.Whole ?? "Put this dish on the menu."));
        if (refusal is { } why) window.Children.Add(_parts.Text(why.Short, _parts.Styles.Hint, left, top + UiParts.Line, MenuButtonWidth, why.Whole));
    }

    /// <summary>
    /// Whether the grid has no ingredient and no X.
    /// </summary>
    bool GridBare() => _grid.Editor.Grid.IsEmpty && !Enumerable.Range(0, RecipeGrid.Cells).Any(_grid.Editor.IsBlank);

    /// <summary>
    /// Why the grid's dish can't go on the menu, in a few words and in whole, or null when it can.
    /// </summary>
    static (string Short, string Whole)? AddRefusal(IKitchenScreen kitchen, RecipeGrid grid)
    {
        var menu = kitchen.View.Menu;
        if (grid.IsEmpty) return ("Grid is empty", "Put a dish in the grid first.");
        if (Enumerable.Range(0, RecipeGrid.Cells).Any(c => grid[c] is { Length: > 0 } id && !menu.Approved.Contains(id)))
            return ("Not approved", "Approve every ingredient in the grid first.");
        if (menu.Dishes.Length >= ServingMenu.MaxDishes) return ("Menu is full", $"The menu holds {ServingMenu.MaxDishes} dishes. Take one off first.");
        if (ServingMenu.SameShape(menu.Dishes, grid.Key, kitchen.Catalogue) is not { } same) return null;

        string shape = ShapeGuide.TitleOf(DishShapes.Of(grid, kitchen.Catalogue)).ToLowerInvariant();
        string other = GridDesigner.ShownName(kitchen, RecipeGrid.FromKey(same));
        return ("Shape taken", $"The menu already has a {shape}: {other}. Each dish needs its own shape.");
    }

    #endregion
}
