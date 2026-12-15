using HouseOfPancakes.Guests;
using HouseOfPancakes.Recipes;
using Meitou.Game.Ui;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The Serving Menu's Tips help (docs/house-of-pancakes.md "Welcome stand"): the menu's rules and every number a guest's bill adds or takes off,
/// read from the rules themselves so it never drifts from them.
/// </summary>
public static class TipGuide
{
    /// <summary>
    /// A line of the help: what, and its number (empty for a rule with none).
    /// </summary>
    public sealed record Line(string What, string Value);

    /// <summary>
    /// The help's sections, each a heading and its lines.
    /// </summary>
    public static IReadOnlyList<(string Heading, IReadOnlyList<Line> Lines)> Sections { get; } =
    [
        ("The menu", [
            new($"Guests come once the menu holds {ServingMenu.MinDishes} dishes. It holds at most {ServingMenu.MaxDishes}.", ""),
            new("Each dish on the menu needs its own shape (see Dish shapes).", ""),
            new("Guests in a group order different dishes while the menu has enough.", ""),
        ]),
        ("A guest pays the dish's worth plus a tip", [
            new("The tip is the dish's quality plus the service's, in percent of its worth.", ""),
        ]),
        ("The dish's quality", [
            new("Each cell used", Plus(DishValue.QualityPerCell)),
            new("Each different ingredient", Plus(DishValue.QualityPerIngredient)),
            new("Alcohol in a dish that is not a drink", Plus(DishValue.QualityForAlcoholInFood)),
        ]),
        ("The service", [
            new("Each dish on the menu after the first", Plus(Bills.PerMenuDish)),
            new($"Fresh: cooked within {Bills.FreshHours:0} hours of reaching the table, hours under a heat lamp count half", Plus(Bills.FreshBonus)),
            new($"Each decoration within 100 m of the table, up to {Plus(Bills.MostFromDecorations)}", Plus(Bills.PerDecoration)),
            new("No decoration near the table", Minus(Bills.BarePenalty)),
            new("A dish someone earlier in the group already ordered", Minus(Bills.RepeatPenalty)),
            new($"Served over {Bills.Slow:0} hours after ordering", Minus(Bills.SlowPenalty)),
            new($"Served over {Bills.VerySlow:0} hours after ordering, instead", Minus(Bills.VerySlowPenalty)),
            new("The group waited over an hour to be seated", Minus(Bills.SeatingPenalty)),
        ]),
    ];

    /// <summary>
    /// The room around the help's contents and a value column's width.
    /// </summary>
    const float Margin = 14, ValueWidth = 70;

    /// <summary>
    /// The help box over a window <paramref name="width"/> by <paramref name="height"/>, closed by <paramref name="close"/>.
    /// </summary>
    public static UiNode Box(UiParts parts, UiFrameContext? frame, float width, float height, string close)
    {
        float boxWidth = Math.Min(width - 2 * Margin, 760), boxHeight = Math.Min(height - 2 * Margin, BoxHeight());
        var box = parts.Panel("tips", parts.Styles.Box, (width - boxWidth) / 2, Margin, boxWidth, boxHeight);
        box.Children.Add(parts.Text("Tips and the menu", parts.Styles.Title, Margin, Margin, 300));
        box.Children.Add(parts.Press("Close", close, "", boxWidth - Margin - 80, Margin, 80));

        float top = Margin + UiParts.Line + 6, inner = boxWidth - 2 * Margin;
        foreach (var (heading, lines) in Sections)
        {
            box.Children.Add(parts.Text(heading, parts.Styles.Title, Margin, top, inner));
            top += UiParts.Line - 4;
            foreach (var line in lines)
            {
                float textWidth = line.Value.Length > 0 ? inner - ValueWidth : inner;
                box.Children.Add(parts.Text(UiParts.Fit(frame, line.What, textWidth), parts.Styles.Text, Margin, top, textWidth, line.What));
                if (line.Value.Length > 0) box.Children.Add(parts.Text(line.Value, parts.Styles.Text, Margin + inner - ValueWidth, top, ValueWidth));
                top += UiParts.Line - 6;
            }

            top += 6;
        }

        return box;
    }

    /// <summary>
    /// The help's height when the window has room.
    /// </summary>
    static float BoxHeight() =>
        2 * Margin + UiParts.Line + 6 + Sections.Sum(s => UiParts.Line - 4 + s.Lines.Count * (UiParts.Line - 6) + 6);

    /// <summary>
    /// A bonus as the help shows it.
    /// </summary>
    static string Plus(int percent) => $"+{percent}%";

    /// <summary>
    /// A penalty as the help shows it.
    /// </summary>
    static string Minus(int percent) => $"{-percent}%";
}
