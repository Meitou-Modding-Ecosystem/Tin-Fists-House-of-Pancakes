using System.Collections.Immutable;
using System.Globalization;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The stove's cooking grid window (docs/house-of-pancakes.md "Cooking grid"), opened by the Cooking grid button on an owned stove's panel: the
/// Serving Menu's ingredients on the left (every ingredient until the Welcome stand approves some), the 3x3 grid with its favourite button and
/// name box, the stove's bill (its dishes in the order added, each with how many to keep ready), and the Serving Menu's and favourite dishes on
/// the right, a click adding one to the bill or taking it off.
/// </summary>
public sealed class StoveWindow(Func<IKitchenScreen?> system, Action<SimCommand> enqueue, Func<long> tick) : IUiExtension
{
    #region Layout

    /// <summary>
    /// The window's size and distance from the top of the screen.
    /// </summary>
    const float Width = 1260, Height = 600, Top = 90;

    /// <summary>
    /// The margin around the window's contents and the gap between rows.
    /// </summary>
    const float Margin = 14, Gap = 6;

    /// <summary>
    /// The ingredient list's, the bill's and the dish list's widths, and a grid cell's side.
    /// </summary>
    const float IngredientsWidth = 220, BillWidth = 300, DishesWidth = 280, Cell = 112;

    /// <summary>
    /// A bill line's step buttons' and count's widths.
    /// </summary>
    const float StepWidth = 30, CountWidth = 34;

    /// <summary>
    /// The most characters of the Cook line on its panel button; the whole line is its tooltip.
    /// </summary>
    const int CookLineChars = 40;

    /// <summary>
    /// The keep-ready count's tooltip.
    /// </summary>
    const string KeepTip =
        "How many of this dish the cook keeps ready in the base beyond the guests' orders. At 0 the cook makes it only when a guest orders it.";

    /// <summary>
    /// The bill's help lines under its dishes.
    /// </summary>
    static readonly string[] BillHelp =
    [
        "The cook makes guests' orders first,",
        "then the first dish here with too few ready.",
        "The number is how many to keep ready.",
    ];

    /// <summary>
    /// The grid's left edge.
    /// </summary>
    static float GridLeft => Margin + IngredientsWidth + 2 * Margin;

    /// <summary>
    /// The bill's left edge.
    /// </summary>
    static float BillLeft => GridLeft + 3 * Cell + 2 * Gap + 2 * Margin;

    /// <summary>
    /// The top of the columns, under the title.
    /// </summary>
    static float ColumnTop => Margin + UiParts.Line + Gap;

    #endregion

    #region State

    /// <summary>
    /// Makes the window's nodes.
    /// </summary>
    readonly UiParts _parts = new();

    /// <summary>
    /// The grid.
    /// </summary>
    GridDesigner _grid = null!;

    /// <summary>
    /// The open stove's site id; null while closed.
    /// </summary>
    string? _stove;

    /// <summary>
    /// The open stove's name, for the title.
    /// </summary>
    string _stoveName = "";

    /// <summary>
    /// The registered actions.
    /// </summary>
    (string Close, string Toggle, string Clear, string More, string Less) _keys;

    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id;

    #endregion

    #region Registration

    /// <inheritdoc />
    public void Register(UiRegistration registration)
    {
        _parts.Styles = UiStyles.Register(registration);
        _parts.Node = registration.Key("stove");
        _grid = new GridDesigner(_parts, system, Send, blanks: false, Cell);
        _grid.Register(registration, "stove");
        _keys = (
            registration.RegisterAction("stove-close", _ => _stove = null),
            registration.RegisterAction("stove-toggle", context => Toggle(context.Argument)),
            registration.RegisterAction("stove-clear", _ => _grid.Reset()),
            registration.RegisterAction("stove-more", context => Keep(context.Argument, +1)),
            registration.RegisterAction("stove-less", context => Keep(context.Argument, -1)));

        registration.AddBuildingActions(Lines);
        string control = registration.RegisterControl("stove", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 20);
    }

    /// <summary>
    /// The stove's panel buttons: one opens the window, and its Cook line (what the cook does, or why it does nothing) opens it too.
    /// </summary>
    IEnumerable<UiBuildingAction> Lines(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record != Ids.Stove || building.SiteId is not { } site) return [];

        var open = new UiBuildingAction("Cooking grid", "Set the dishes this stove's cook makes.", () => Open(site, building.Name));
        if (system()?.View.CookLines.GetValueOrDefault(site) is not { } why) return [open];

        string line = "Cook: " + why;
        return [open, new UiBuildingAction(UiParts.Cut(line, CookLineChars), line, () => Open(site, building.Name))];
    }

    /// <summary>
    /// Opens the window for a stove, its grid showing the first dish of its bill.
    /// </summary>
    void Open(string site, string name)
    {
        _stove = site;
        _stoveName = name;
        _grid.Reset();
        if (system()?.View.BillOf(site) is { Length: > 0 } bill) _grid.Editor.Load(bill[0].Key);
    }

    /// <summary>
    /// Adds a dish to the stove's bill or takes it off: the argument's recipe, or the grid's when it is empty (saving a typed name with it).
    /// </summary>
    void Toggle(string argument)
    {
        if (_stove is not { } site) return;

        string key = argument;
        if (key.Length == 0)
        {
            _grid.SaveDraft();
            key = _grid.Editor.Grid.Key;
        }

        Send(new ToggleBillCommand(site, key) { Tick = 0 });
    }

    /// <summary>
    /// Steps how many of a bill line's dish (the argument) the cook keeps ready.
    /// </summary>
    void Keep(string key, int step)
    {
        if (_stove is not { } site || system() is not { } kitchen) return;
        if (kitchen.View.BillOf(site).FirstOrDefault(l => l.Key == key) is not { } line) return;

        Send(new BillKeepCommand(site, key, Math.Clamp(line.Keep + step, 0, StoveBills.MostKeep)) { Tick = 0 });
    }

    /// <summary>
    /// Queues a command for the next tick.
    /// </summary>
    void Send(SimCommand command) => enqueue(command with { Tick = tick() });

    #endregion

    #region Window

    /// <summary>
    /// The window's node this frame (<paramref name="frame"/> measures text): hidden while closed or before the first world.
    /// </summary>
    public UiNode Window(UiFrameContext? frame)
    {
        _parts.Begin();
        if (_stove is not { } site || system() is not { } kitchen) return new UiNode(_parts.Node) { Visible = false };

        var placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: Top);
        var window = new UiNode(_parts.Node) { Placement = placement, Style = _parts.Styles.Window };
        window.Children.Add(_parts.Text($"Cooking grid: {_stoveName}", _parts.Styles.Title, Margin, Margin, Width - 3 * Margin - 80));
        window.Children.Add(_parts.Press("Close", _keys.Close, "", Width - Margin - 80, Margin, 80));

        var bill = kitchen.View.BillOf(site);
        Ingredients(window, kitchen);
        Centre(window, kitchen, bill);
        Bill(window, kitchen, bill, frame);
        Dishes(window, kitchen, bill, frame);
        if (_grid.Question(kitchen, Width, Height) is { } question) window.Children.Add(question);
        return window;
    }

    /// <summary>
    /// The Serving Menu's ingredients, each draggable onto the grid.
    /// </summary>
    void Ingredients(UiNode window, IKitchenScreen kitchen)
    {
        float top = ColumnTop;
        window.Children.Add(_parts.Text("Ingredients", _parts.Styles.Text, Margin, top, IngredientsWidth));
        var list = _parts.Scroll("ingredients", Margin, top + UiParts.Line, IngredientsWidth, Height - top - UiParts.Line - Margin);
        foreach (var ingredient in kitchen.Approved())
            list.Children.Add(_grid.IngredientButton(ingredient.Id, ingredient.Name, IngredientsWidth - 20));

        window.Children.Add(list);
    }

    /// <summary>
    /// The grid, then Add to bill (Remove from bill when the grid's dish is on it) and Clear grid.
    /// </summary>
    void Centre(UiNode window, IKitchenScreen kitchen, ImmutableArray<BillLine> bill)
    {
        float left = GridLeft;
        float top = ColumnTop;
        top += _grid.Build(window, kitchen, left, top) + Gap;

        var grid = _grid.Editor.Grid;
        bool on = !grid.IsEmpty && bill.Any(l => l.Key == grid.Key);
        bool enabled = !grid.IsEmpty && (on || bill.Length < StoveBills.MostLines);
        float half = (_grid.Width - Gap) / 2;
        window.Children.Add(_parts.Press(on ? "Remove from bill" : "Add to bill", _keys.Toggle, "", left, top, half,
            style: on ? _parts.Styles.Chosen : null, enabled: enabled));
        window.Children.Add(_parts.Press("Clear grid", _keys.Clear, "", left + half + Gap, top, half));
    }

    /// <summary>
    /// The stove's bill: each dish in the order added, its name loading it into the grid, and - and + around how many to keep ready.
    /// </summary>
    void Bill(UiNode window, IKitchenScreen kitchen, ImmutableArray<BillLine> bill, UiFrameContext? frame)
    {
        float left = BillLeft;
        float top = ColumnTop;
        window.Children.Add(_parts.Text($"Stove bill: {bill.Length} of {StoveBills.MostLines}", _parts.Styles.Text, left, top, BillWidth));
        top += UiParts.Line;

        for (int i = 0; i < bill.Length; i++)
        {
            BillRow(window, kitchen, bill[i], i + 1, left, top, frame);
            top += UiParts.Line + Gap;
        }

        if (bill.Length == 0) window.Children.Add(_parts.Text("Click a dish on the right to add it.", _parts.Styles.Hint, left, top, BillWidth));
        top = ColumnTop + UiParts.Line + StoveBills.MostLines * (UiParts.Line + Gap);
        foreach (string help in BillHelp)
        {
            window.Children.Add(_parts.Text(UiParts.Fit(frame, help, BillWidth), _parts.Styles.Hint, left, top, BillWidth, help));
            top += UiParts.Line - 6;
        }
    }

    /// <summary>
    /// One bill line: its number and name (loads it into the grid, picked while the grid shows it), then -, the count to keep ready and +.
    /// </summary>
    void BillRow(UiNode window, IKitchenScreen kitchen, BillLine line, int number, float left, float top, UiFrameContext? frame)
    {
        float name = BillWidth - 2 * StepWidth - CountWidth - 3 * Gap;
        string caption = $"{number}. {GridDesigner.ShownName(kitchen, RecipeGrid.FromKey(line.Key))}";
        string shown = UiParts.Fit(frame, caption, name - 2 * UiParts.TextInset);
        bool showing = _grid.Editor.Grid.Key == line.Key;
        window.Children.Add(_parts.Press(shown, _grid.LoadAction, line.Key, left, top, name, style: showing ? _parts.Styles.Chosen : null,
            tooltip: caption));

        left += name + Gap;
        window.Children.Add(_parts.Press("-", _keys.Less, line.Key, left, top, StepWidth, enabled: line.Keep > 0, tooltip: KeepTip));
        left += StepWidth + Gap;
        window.Children.Add(_parts.Text(line.Keep.ToString(CultureInfo.InvariantCulture), _parts.Styles.Text, left, top, CountWidth, KeepTip));
        left += CountWidth + Gap;
        window.Children.Add(_parts.Press("+", _keys.More, line.Key, left, top, StepWidth, enabled: line.Keep < StoveBills.MostKeep,
            tooltip: KeepTip));
    }

    /// <summary>
    /// The Serving Menu's dishes and the favourites: a click adds one to the bill, or takes it off when it is on it (shown picked). A name too
    /// long for its button is cut with three dots, the whole name its tooltip.
    /// </summary>
    void Dishes(UiNode window, IKitchenScreen kitchen, ImmutableArray<BillLine> bill, UiFrameContext? frame)
    {
        float left = Width - Margin - DishesWidth;
        float top = ColumnTop;
        window.Children.Add(_parts.Text("Menu and favourites", _parts.Styles.Text, left, top, DishesWidth));
        var list = _parts.Scroll("recipes", left, top + UiParts.Line, DishesWidth, Height - top - UiParts.Line - Margin);
        float button = DishesWidth - 20;
        bool full = bill.Length >= StoveBills.MostLines;
        foreach (var recipe in Listed(kitchen.View))
        {
            bool on = bill.Any(l => l.Key == recipe.Key);
            string shown = UiParts.Fit(frame, recipe.Name, button - 2 * UiParts.TextInset);
            string tip = recipe.Name + (on ? ". Click to take it off the bill." : full ? ". The bill is full." : ". Click to add it to the bill.");
            list.Children.Add(_parts.Press(shown, _keys.Toggle, recipe.Key, 0, 0, button, UiParts.Line - 4, on ? _parts.Styles.Chosen : null,
                on || !full, tip));
        }

        if (list.Children.Count == 0)
            list.Children.Add(_parts.Text("Serving Menu dishes and favourites show here.", _parts.Styles.Hint, 0, 0, button));
        window.Children.Add(list);
    }

    /// <summary>
    /// The right list's dishes: the open stove's bill's, the Serving Menu's and the favourites; the menu's first, then by name.
    /// </summary>
    public IEnumerable<RecipeView> Listed(KitchenView view)
    {
        var bill = _stove is { } site ? view.BillOf(site) : [];
        var menu = view.Menu.Dishes;
        return view.Recipes
            .Where(r => menu.Contains(r.Key) || r.Favourite || bill.Any(l => l.Key == r.Key))
            .OrderByDescending(r => menu.Contains(r.Key))
            .ThenByDescending(r => r.Favourite)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
    }

    #endregion
}
