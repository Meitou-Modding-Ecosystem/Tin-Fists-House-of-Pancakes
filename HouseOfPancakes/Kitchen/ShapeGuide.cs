using HouseOfPancakes.Recipes;
using Meitou.Game.Ui;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The Serving Menu's Dish shapes help (docs/house-of-pancakes.md "Welcome stand"): every <see cref="DishShape"/> drawn as a small grid of
/// starch, food and liquid cells, with its rule and the words its recipes are named with.
/// </summary>
public static class ShapeGuide
{
    /// <summary>
    /// One shape as the help shows it: its title, its rule and an example grid, row by row from the top: <c>S</c> starch, <c>F</c> food,
    /// <c>L</c> liquid, <c>.</c> empty.
    /// </summary>
    public sealed record Example(DishShape Shape, string Title, string Rule, string Grid);

    /// <summary>
    /// Every shape, in the order the namer tests them, then by how much starch closes the dish.
    /// </summary>
    public static IReadOnlyList<Example> Examples { get; } =
    [
        new(DishShape.Single, "Single", "One filled cell", "F........"),
        new(DishShape.Stack, "Stack", "Every cell the same ingredient", "FF.FF...."),
        new(DishShape.Drink, "Drink", "Half or more of it liquid", "LL.LF...."),
        new(DishShape.Soup, "Soup", "Some liquid with the food", "LF.FF...."),
        new(DishShape.Skewer, "Skewer", "No starch, all in one line", "FFF......"),
        new(DishShape.Salad, "Salad", "No starch", "FF.FF...."),
        new(DishShape.Bake, "Bake", "Starch, but no whole edge of it", "FSFSFSFSF"),
        new(DishShape.Toast, "Toast", "Starch along the bottom", "FFFFFFSSS"),
        new(DishShape.OddToast, "Odd toast", "Starch along one other edge", "SFFSFFSFF"),
        new(DishShape.HalfTaco, "Half taco", "Starch on two edges at a corner", "SFFSFFSSS"),
        new(DishShape.Sandwich, "Sandwich", "Starch on the top and bottom", "SSSFFFSSS"),
        new(DishShape.SidewaysSandwich, "Sideways sandwich", "Starch on the left and right", "SFSSFSSFS"),
        new(DishShape.Taco, "Taco", "Starch on the bottom and sides", "SFSSFSSSS"),
        new(DishShape.OddTaco, "Odd taco", "Starch on three edges, open at the bottom or a side", "SSSSFSSFS"),
        new(DishShape.Calzone, "Calzone", "Starch on all four edges", "SSSSFSSSS"),
    ];

    /// <summary>
    /// The title a shape is shown with.
    /// </summary>
    public static string TitleOf(DishShape shape) => Examples.First(e => e.Shape == shape).Title;

    /// <summary>
    /// The help's lines above the shapes.
    /// </summary>
    public const string Intro =
        "A dish is named by where its starch sits. Filled cells slide up and left first, so an edge is the filled area's own edge. " +
        "An edge counts only when every cell along it is starch, so one gap opens it.";

    /// <summary>
    /// The shapes in a row.
    /// </summary>
    const int Columns = 3;

    /// <summary>
    /// The room around the help's contents, between its cards, a mini cell's side and a card's height.
    /// </summary>
    const float Margin = 14, Gap = 8, Mini = 18, CardHeight = 3 * Mini + 2 * Gap + 4;

    /// <summary>
    /// The help box over a window <paramref name="width"/> by <paramref name="height"/>, closed by <paramref name="close"/>.
    /// </summary>
    public static UiNode Box(UiParts parts, UiFrameContext? frame, float width, float height, string close)
    {
        float boxWidth = width - 2 * Margin, boxHeight = Math.Min(height - 2 * Margin, BoxHeight());
        var box = parts.Panel("shapes", parts.Styles.Box, Margin, Margin, boxWidth, boxHeight);
        box.Children.Add(parts.Text("Dish shapes", parts.Styles.Title, Margin, Margin, 300));
        box.Children.Add(parts.Press("Close", close, "", boxWidth - Margin - 80, Margin, 80));

        float top = Margin + UiParts.Line + Gap;
        float inner = boxWidth - 2 * Margin;
        box.Children.Add(parts.Text(UiParts.Fit(frame, Intro, inner), parts.Styles.Hint, Margin, top, inner, Intro));
        top += UiParts.Line;
        Legend(parts, box, Margin, top);
        top += UiParts.Line + Gap;

        float cardWidth = (inner - (Columns - 1) * Gap) / Columns;
        for (int k = 0; k < Examples.Count; k++)
        {
            float left = Margin + k % Columns * (cardWidth + Gap);
            box.Children.Add(Card(parts, frame, Examples[k], left, top + k / Columns * (CardHeight + Gap), cardWidth));
        }

        return box;
    }

    /// <summary>
    /// The style a cell of an example grid is drawn in.
    /// </summary>
    public static string StyleOf(UiStyles styles, char cell) => cell switch
    {
        'S' => styles.Starch,
        'F' => styles.Food,
        'L' => styles.Liquid,
        _ => styles.Empty,
    };

    /// <summary>
    /// The help's height when the window has room: the title, the intro, the legend and the rows of cards.
    /// </summary>
    static float BoxHeight()
    {
        int rows = (Examples.Count + Columns - 1) / Columns;
        return 2 * Margin + 3 * UiParts.Line + 2 * Gap + rows * (CardHeight + Gap);
    }

    /// <summary>
    /// What each colour means.
    /// </summary>
    static void Legend(UiParts parts, UiNode box, float left, float top)
    {
        foreach (var (cell, name) in new[] { ('S', "Starch"), ('F', "Food"), ('L', "Water or alcohol"), ('.', "Empty") })
        {
            box.Children.Add(parts.Panel("key", StyleOf(parts.Styles, cell), left, top + (UiParts.Line - Mini) / 2, Mini, Mini));
            box.Children.Add(parts.Text(name, parts.Styles.Text, left + Mini + Gap, top, 150));
            left += Mini + 2 * Gap + 150;
        }
    }

    /// <summary>
    /// One shape: its example grid, then its title, rule and dish words beside it.
    /// </summary>
    static UiNode Card(UiParts parts, UiFrameContext? frame, Example example, float left, float top, float width)
    {
        var card = parts.Panel("card", parts.Styles.Window, left, top, width, CardHeight);
        for (int i = 0; i < example.Grid.Length; i++)
        {
            float x = Gap + i % 3 * Mini, y = Gap + i / 3 * Mini;
            card.Children.Add(parts.Panel("mini", StyleOf(parts.Styles, example.Grid[i]), x, y, Mini - 2, Mini - 2));
        }

        float textLeft = 2 * Gap + 3 * Mini, textWidth = width - textLeft - Gap;
        string words = "Named " + string.Join(", ", Words.Nouns(example.Shape));
        card.Children.Add(parts.Text(example.Title, parts.Styles.Text, textLeft, Gap - 4, textWidth));
        card.Children.Add(parts.Text(UiParts.Fit(frame, example.Rule, textWidth), parts.Styles.Hint, textLeft, Gap + 18, textWidth, example.Rule));
        card.Children.Add(parts.Text(UiParts.Fit(frame, words, textWidth), parts.Styles.Hint, textLeft, Gap + 40, textWidth, words));
        return card;
    }
}
