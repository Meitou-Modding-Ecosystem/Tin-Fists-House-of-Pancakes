using HouseOfPancakes.Records;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The stove's cooking grid window (docs/house-of-pancakes.md "Cooking grid"), opened by the Cooking grid button on an owned stove's panel: the
/// Serving Menu's ingredients on the left (every ingredient until the Welcome stand approves some), the 3x3 grid in the middle with its favourite
/// button and name box, and the stove's, favourite and recently ordered recipes on the right. Set on stove queues the grid's recipe for the stove.
/// </summary>
public sealed class StoveWindow(Func<PancakesSystem?> system, Action<SimCommand> enqueue, Func<long> tick) : IUiExtension
{
    #region Layout

    /// <summary>
    /// The window's size and distance from the top of the screen.
    /// </summary>
    const float Width = 980, Height = 600, Top = 90;

    /// <summary>
    /// The margin around the window's contents and the gap between rows.
    /// </summary>
    const float Margin = 14, Gap = 6;

    /// <summary>
    /// The side lists' width and a grid cell's side.
    /// </summary>
    const float ListWidth = 250, Cell = 112;

    /// <summary>
    /// The most characters of the Cook line on its panel button; the whole line is its tooltip.
    /// </summary>
    const int CookLineChars = 40;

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
    (string Close, string SetStove, string Clear) _keys;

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
            registration.RegisterAction("stove-set", _ => SetStove()),
            registration.RegisterAction("stove-clear", _ => _grid.Reset()));

        registration.AddBuildingActions(Lines);
        string control = registration.RegisterControl("stove", _ => Window());
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 20);
    }

    /// <summary>
    /// The stove's panel buttons: one opens the window, and its Cook line (what the cook does, or why it does nothing) opens it too.
    /// </summary>
    IEnumerable<UiBuildingAction> Lines(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record != Ids.Stove || building.SiteId is not { } site) return [];

        var open = new UiBuildingAction("Cooking grid", "Set the dish this stove's cook makes.", () => Open(site, building.Name));
        if (system()?.View.CookLines.GetValueOrDefault(site) is not { } why) return [open];

        string line = "Cook: " + why;
        return [open, new UiBuildingAction(UiParts.Cut(line, CookLineChars), line, () => Open(site, building.Name))];
    }

    /// <summary>
    /// Opens the window for a stove, its grid showing the stove's recipe.
    /// </summary>
    void Open(string site, string name)
    {
        _stove = site;
        _stoveName = name;
        _grid.Reset();
        if (system()?.View.Stoves.GetValueOrDefault(site) is { } key) _grid.Editor.Load(key);
    }

    /// <summary>
    /// Sets the grid's recipe on the stove (an empty grid clears it), saving a typed name with it.
    /// </summary>
    void SetStove()
    {
        if (_stove is not { } site) return;

        _grid.SaveDraft();
        Send(new SetStoveRecipeCommand(site, _grid.Editor.Grid.Key) { Tick = 0 });
    }

    /// <summary>
    /// Queues a command for the next tick.
    /// </summary>
    void Send(SimCommand command) => enqueue(command with { Tick = tick() });

    #endregion

    #region Window

    /// <summary>
    /// The window's node this frame: hidden while closed or before the first world.
    /// </summary>
    UiNode Window()
    {
        _parts.Begin();
        if (_stove is null || system() is not { } kitchen) return new UiNode(_parts.Node) { Visible = false };

        var placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: Top);
        var window = new UiNode(_parts.Node) { Placement = placement, Style = _parts.Styles.Window };
        window.Children.Add(_parts.Text($"Cooking grid: {_stoveName}", _parts.Styles.Title, Margin, Margin, Width - 3 * Margin - 80));
        window.Children.Add(_parts.Press("Close", _keys.Close, "", Width - Margin - 80, Margin, 80));

        Ingredients(window, kitchen);
        Centre(window, kitchen);
        Recipes(window, kitchen);
        if (_grid.Question(kitchen, Width, Height) is { } question) window.Children.Add(question);
        return window;
    }

    /// <summary>
    /// The Serving Menu's ingredients, each draggable onto the grid.
    /// </summary>
    void Ingredients(UiNode window, PancakesSystem kitchen)
    {
        float top = Margin + UiParts.Line + Gap;
        window.Children.Add(_parts.Text("Ingredients", _parts.Styles.Text, Margin, top, ListWidth));
        var list = _parts.Scroll("ingredients", Margin, top + UiParts.Line, ListWidth, Height - top - UiParts.Line - Margin);
        foreach (var ingredient in kitchen.Approved()) list.Children.Add(_grid.IngredientButton(ingredient.Id, ingredient.Name, ListWidth - 20));

        window.Children.Add(list);
    }

    /// <summary>
    /// The grid and the stove's buttons.
    /// </summary>
    void Centre(UiNode window, PancakesSystem kitchen)
    {
        float left = Margin + ListWidth + 3 * Margin;
        float top = Margin + UiParts.Line + Gap;
        top += _grid.Build(window, kitchen, left, top) + Gap;

        float half = (_grid.Width - Gap) / 2;
        window.Children.Add(_parts.Press("Set on stove", _keys.SetStove, "", left, top, half));
        window.Children.Add(_parts.Press("Clear grid", _keys.Clear, "", left + half + Gap, top, half));
    }

    /// <summary>
    /// The stove's own recipe, the favourites and the recipes ordered in the last day; clicking one loads it.
    /// </summary>
    void Recipes(UiNode window, PancakesSystem kitchen)
    {
        float left = Width - Margin - ListWidth;
        float top = Margin + UiParts.Line + Gap;
        window.Children.Add(_parts.Text("Recipes", _parts.Styles.Text, left, top, ListWidth));
        var list = _parts.Scroll("recipes", left, top + UiParts.Line, ListWidth, Height - top - UiParts.Line - Margin);
        foreach (var recipe in Listed(kitchen.View))
            list.Children.Add(_parts.Press(recipe.Name, _grid.LoadAction, recipe.Key, 0, 0, ListWidth - 20, UiParts.Line - 4));

        if (list.Children.Count == 0)
            list.Children.Add(_parts.Text("Favourites and ordered dishes show here.", _parts.Styles.Hint, 0, 0, ListWidth - 20));
        window.Children.Add(list);
    }

    /// <summary>
    /// The right list's recipes: the stove's own first, then favourites, then by when they were last ordered.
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

    #endregion
}
