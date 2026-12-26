using System.Globalization;
using HouseOfPancakes.Guests;
using Meitou.Game.Ui;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The Restaurant performance window (docs/house-of-pancakes.md "Performance"), opened by the Serving Menu's Performance button: its History tab
/// lists each of the last <see cref="History.Days"/> game days, newest first, with the groups served and left hungry, the meals, the cats they
/// brought (with a bar against the best day) and the meals' average satisfaction, under the whole period's totals.
/// </summary>
public sealed class PerformanceWindow(Func<IKitchenScreen?> system) : IUiExtension
{
    #region Layout

    /// <summary>
    /// The window's size where the screen has room, its distance from the top of the screen and the room it keeps from the screen's other
    /// edges.
    /// </summary>
    const float Wide = 900, Tall = 640, Top = 40, Edge = 20;

    /// <summary>
    /// The margin around the window's contents and the gap between rows.
    /// </summary>
    const float Margin = 14, Gap = 6;

    /// <summary>
    /// A tab button's width.
    /// </summary>
    const float TabWidth = 120;

    /// <summary>
    /// The room a scroll list keeps on its right for its scroll bar.
    /// </summary>
    const float ScrollBar = 20;

    /// <summary>
    /// The history table's columns: heading, width and tooltip. The income bar takes the room left over after them.
    /// </summary>
    static readonly (string Heading, float Width, string Tooltip)[] Columns =
    [
        ("Day", 130, "The game day."),
        ("Groups", 80, "Guest groups that paid and left."),
        ("Left hungry", 100, "Groups that left with some of them unserved."),
        ("Meals", 70, "Meals paid for."),
        ("Income", 100, "Cats the meals brought."),
        ("Satisfaction", 110, "The meals' average satisfaction: the dish's quality plus the service, the percent its tip adds to its worth."),
    ];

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
    /// Whether the window is open.
    /// </summary>
    bool _open;

    /// <summary>
    /// The registered actions.
    /// </summary>
    Keys _keys = null!;

    /// <summary>
    /// The registered action keys.
    /// </summary>
    sealed record Keys(string Close, string Tab);

    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id + ".performance";

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    public bool IsOpen => _open;

    #endregion

    #region Registration

    /// <inheritdoc />
    public void Register(UiRegistration registration)
    {
        _parts.Styles = UiStyles.Register(registration);
        _parts.Node = registration.Key("performance");
        _keys = new Keys(
            registration.RegisterAction("performance-close", _ => _open = false),
            registration.RegisterAction("performance-tab", _ => { /* History is the only tab so far. */ }));

        string control = registration.RegisterControl("performance", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 22);
    }

    /// <summary>
    /// Opens the window (the Serving Menu's Performance button).
    /// </summary>
    public void Open() => _open = true;

    #endregion

    #region Window

    /// <summary>
    /// The window's node this frame: hidden while closed or before the first world.
    /// </summary>
    public UiNode Window(UiFrameContext? frame)
    {
        _parts.Begin();
        if (!_open || system() is not { } kitchen) return new UiNode(_parts.Node) { Visible = false };

        _width = Fit(frame?.Viewport.Width ?? 0, Wide, 2 * Edge);
        _height = Fit(frame?.Viewport.Height ?? 0, Tall, Top + Edge);
        var placement = new UiPlacement(_width, _height, Left: new UiLength(-_width / 2, 0.5f), Top: Top);
        var window = new UiNode(_parts.Node) { Placement = placement, Style = _parts.Styles.Window };
        window.Children.Add(_parts.Text("Restaurant performance", _parts.Styles.Title, Margin, Margin, 400));
        window.Children.Add(_parts.Press("Close", _keys.Close, "", _width - Margin - 80, Margin, 80));

        float top = Margin + UiParts.Line + Gap;
        window.Children.Add(_parts.Press("History", _keys.Tab, "history", Margin, top, TabWidth, style: _parts.Styles.Chosen,
            tooltip: $"Income and satisfaction from meals over the last {History.Days} game days."));
        HistoryTab(window, kitchen.View.History, top + UiParts.Line + 2 * Gap);
        return window;
    }

    /// <summary>
    /// A window side: <paramref name="wanted"/>, less where the screen (<paramref name="screen"/>, 0 when unknown) has not room for it and
    /// <paramref name="kept"/> more.
    /// </summary>
    static float Fit(float screen, float wanted, float kept) => screen > 0 ? Math.Min(wanted, screen - kept) : wanted;

    /// <summary>
    /// The History tab from <paramref name="top"/> down: the totals, the column headings and a row a day.
    /// </summary>
    void HistoryTab(UiNode window, HistoryView history, float top)
    {
        float inner = _width - 2 * Margin;
        window.Children.Add(_parts.Text(Totals(history.Total()), _parts.Styles.Text, Margin, top, inner));
        top += UiParts.Line + Gap;
        window.Children.Add(Headings(top, inner));
        top += UiParts.Line;
        var days = history.Recent().ToList();
        long best = days.Count == 0 ? 0 : days.Max(d => d.Income);
        var list = _parts.Scroll("history", Margin, top, inner, Math.Max(_height - Margin - top, UiParts.Line));
        foreach (var day in days) list.Children.Add(Row(day, history.Today, best, inner - ScrollBar));
        window.Children.Add(list);
    }

    /// <summary>
    /// The column headings' row at <paramref name="top"/>.
    /// </summary>
    UiNode Headings(float top, float width)
    {
        var row = _parts.Panel("headings", "", Margin, top, width, UiParts.Line);
        float left = 0;
        foreach (var (heading, columnWidth, tooltip) in Columns)
        {
            row.Children.Add(_parts.Text(heading, _parts.Styles.Hint, left, 0, columnWidth, tooltip));
            left += columnWidth;
        }

        return row;
    }

    /// <summary>
    /// One day's row of a list <paramref name="width"/> wide: its numbers, then a bar of its income against <paramref name="best"/>.
    /// </summary>
    UiNode Row(HistoryDay day, int today, long best, float width)
    {
        var row = _parts.Panel("day", "", 0, 0, width, UiParts.Line - 4);
        string[] cells =
        [
            DayName(day.Day, today),
            Number(day.Groups),
            Number(day.Hungry),
            Number(day.Meals),
            $"{day.Income.ToString("N0", CultureInfo.InvariantCulture)} c.",
            Satisfaction(day.AverageSatisfaction),
        ];
        float left = 0;
        for (int i = 0; i < Columns.Length; i++)
        {
            row.Children.Add(_parts.Text(cells[i], day.Meals + day.Hungry == 0 ? _parts.Styles.Hint : _parts.Styles.Text, left, 0, Columns[i].Width));
            left += Columns[i].Width;
        }

        float room = Math.Max(width - left - Gap, 0);
        if (best > 0 && day.Income > 0) row.Children.Add(_parts.Panel("income", _parts.Styles.Food, left, 6, room * day.Income / best, 12));
        return row;
    }

    #endregion

    #region Text

    /// <summary>
    /// The totals line over the table.
    /// </summary>
    public static string Totals(HistoryDay total) =>
        $"Last {History.Days} days: {total.Income.ToString("N0", CultureInfo.InvariantCulture)} cats from {Number(total.Meals)} meals, "
        + $"{Number(total.Groups)} groups served, {Number(total.Hungry)} left hungry, average satisfaction {Satisfaction(total.AverageSatisfaction)}.";

    /// <summary>
    /// A day as the table names it: "Today", "Yesterday", else "Day N" counted from the world's first day as day 1.
    /// </summary>
    public static string DayName(int day, int today) => day == today ? "Today" : day == today - 1 ? "Yesterday" : $"Day {day + 1}";

    /// <summary>
    /// An average satisfaction as the table shows it: signed whole percent, "none" without meals.
    /// </summary>
    public static string Satisfaction(double? percent) => percent is not { } value
        ? "none"
        : Math.Round(value).ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%";

    /// <summary>
    /// A count as the table shows it.
    /// </summary>
    static string Number(int count) => count.ToString(CultureInfo.InvariantCulture);

    #endregion
}
