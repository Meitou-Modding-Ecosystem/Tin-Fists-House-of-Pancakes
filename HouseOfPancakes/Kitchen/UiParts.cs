using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The mod windows' registered styles.
/// </summary>
public sealed record UiStyles(string Window, string Title, string Text, string Hint, string Button, string Chosen, string Cell, string CellChosen,
    string Box, string ListButton, string Starch, string Food, string Liquid, string Empty)
{
    /// <summary>
    /// Registers the styles with an extension.
    /// </summary>
    public static UiStyles Register(UiRegistration registration) => new(
        registration.RegisterStyle("window", new UiStyle { Background = new Vector4(0.07f, 0.06f, 0.05f, 0.95f) }),
        registration.RegisterStyle("title", LabelStyle(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f)),
        registration.RegisterStyle("text", LabelStyle(new Vector4(0.92f, 0.92f, 0.88f, 1), 1)),
        registration.RegisterStyle("hint", LabelStyle(new Vector4(0.7f, 0.7f, 0.66f, 1), 0.9f)),
        registration.RegisterStyle("button", ButtonStyle(new Vector4(0.24f, 0.21f, 0.16f, 1))),
        registration.RegisterStyle("chosen", ButtonStyle(new Vector4(0.55f, 0.42f, 0.18f, 1))),
        registration.RegisterStyle("cell", ButtonStyle(new Vector4(0.16f, 0.15f, 0.13f, 1))),
        registration.RegisterStyle("cell-chosen", ButtonStyle(new Vector4(0.62f, 0.48f, 0.2f, 1))),
        registration.RegisterStyle("box", new UiStyle { Background = new Vector4(0.12f, 0.1f, 0.08f, 0.98f) }),
        registration.RegisterStyle("list-button", ButtonStyle(new Vector4(0.24f, 0.21f, 0.16f, 1)) with
        {
            TextAlign = "Left VCenter", TextPadding = new UiInsets(UiParts.TextInset, 0, UiParts.TextInset, 0),
        }),
        registration.RegisterStyle("kind-starch", Fill(new Vector4(0.78f, 0.6f, 0.32f, 1))),
        registration.RegisterStyle("kind-food", Fill(new Vector4(0.45f, 0.62f, 0.3f, 1))),
        registration.RegisterStyle("kind-liquid", Fill(new Vector4(0.3f, 0.5f, 0.78f, 1))),
        registration.RegisterStyle("kind-empty", Fill(new Vector4(0.2f, 0.18f, 0.16f, 1))));

    /// <summary>
    /// A plain fill: the Dish shapes help's cells.
    /// </summary>
    static UiStyle Fill(Vector4 colour) => new() { Background = colour };

    /// <summary>
    /// A label style.
    /// </summary>
    static UiStyle LabelStyle(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    /// <summary>
    /// A button style on <paramref name="background"/>.
    /// </summary>
    static UiStyle ButtonStyle(Vector4 background) => new()
    {
        Background = background,
        Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
        Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
        TextAlign = "Center",
    };
}

/// <summary>
/// Makes a window's nodes this frame: labels, buttons and scroll lists, each with an id unique within the window.
/// </summary>
public sealed class UiParts
{
    /// <summary>
    /// A line's height.
    /// </summary>
    public const float Line = 28;

    /// <summary>
    /// How many nodes were made this frame, for their ids.
    /// </summary>
    int _made;

    /// <summary>
    /// The window's root node id (set on registration).
    /// </summary>
    public string Node { get; set; } = "";

    /// <summary>
    /// The registered styles (set on registration).
    /// </summary>
    public UiStyles Styles { get; set; } = null!;

    /// <summary>
    /// Starts a frame: ids count from 0 again.
    /// </summary>
    public void Begin() => _made = 0;

    /// <summary>
    /// A label, with <paramref name="tooltip"/> over it when given.
    /// </summary>
    public UiNode Text(string text, string style, float left, float top, float width, string tooltip = "") => new(NextId("label"), UiNodeKind.Label)
    {
        Placement = new UiPlacement(width, Line, Left: left, Top: top), Style = style, Text = text, Tooltip = tooltip,
    };

    /// <summary>
    /// A button running <paramref name="action"/> with <paramref name="argument"/>.
    /// </summary>
    public UiNode Press(string caption, string action, string argument, float left, float top, float width, float height = Line,
        string? style = null, bool enabled = true, string tooltip = "") => new(NextId("button"), UiNodeKind.Button)
    {
        Placement = new UiPlacement(width, height, Left: left, Top: top), Style = style ?? Styles.Button, Text = caption, Action = action,
        Argument = argument, Enabled = enabled, Tooltip = tooltip,
    };

    /// <summary>
    /// A text box running <paramref name="action"/> on each change and on Enter.
    /// </summary>
    public UiNode TextBox(string text, string action, float left, float top, float width, int maxLength, string tooltip, bool enabled = true) =>
        new(NextId("box"), UiNodeKind.TextBox)
        {
            Placement = new UiPlacement(width, Line, Left: left, Top: top), Text = text, Action = action, MaxLength = maxLength,
            Enabled = enabled, Tooltip = tooltip,
        };

    /// <summary>
    /// A scrolling column, named so it keeps its scroll between frames.
    /// </summary>
    public UiNode Scroll(string name, float left, float top, float width, float height) => new($"{Node}.{name}", UiNodeKind.ScrollView)
    {
        Placement = new UiPlacement(width, height, Left: left, Top: top), Flow = UiFlow.Column, Gap = 4,
    };

    /// <summary>
    /// A panel.
    /// </summary>
    public UiNode Panel(string name, string style, float left, float top, float width, float height) => new(NextId(name))
    {
        Placement = new UiPlacement(width, height, Left: left, Top: top), Style = style,
    };

    /// <summary>
    /// A copy of a button that also hears the given pointer events.
    /// </summary>
    public static UiNode Pointer(UiNode button, UiPointerEvents events) => new(button.Id, button.Kind)
    {
        Placement = button.Placement, Style = button.Style, Text = button.Text, Action = button.Action, Argument = button.Argument,
        Pointer = events, Tooltip = button.Tooltip,
    };

    /// <summary>
    /// The room kept between a left-aligned caption and its button's sides, in pixels.
    /// </summary>
    public const float TextInset = 6;

    /// <summary>
    /// A caption's width in pixels when the interface cannot measure it (a headless host): an average letter's.
    /// </summary>
    const float LetterWidth = 9;

    /// <summary>
    /// Text cut to fit <paramref name="width"/> pixels as <paramref name="frame"/> measures it (or by <see cref="LetterWidth"/> where it cannot),
    /// three dots marking the cut.
    /// </summary>
    public static string Fit(UiFrameContext? frame, string text, float width)
    {
        if (WidthOf(frame, text) <= width) return text;

        int low = 0, high = text.Length - 1;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (WidthOf(frame, Shortened(text, mid)) <= width) low = mid;
            else high = mid - 1;
        }

        return Shortened(text, low);
    }

    /// <summary>
    /// The first <paramref name="length"/> characters of a text and three dots.
    /// </summary>
    static string Shortened(string text, int length) => text[..length].TrimEnd() + "...";

    /// <summary>
    /// A caption's width in pixels.
    /// </summary>
    static float WidthOf(UiFrameContext? frame, string text)
    {
        float measured = frame?.Measure(text).X ?? 0;
        return measured > 0 ? measured : text.Length * LetterWidth;
    }

    /// <summary>
    /// Text cut to <paramref name="most"/> characters, a full stop marking the cut.
    /// </summary>
    public static string Cut(string text, int most) => text.Length <= most ? text : text[..(most - 1)] + ".";

    /// <summary>
    /// A new id for a node of <paramref name="kind"/>.
    /// </summary>
    string NextId(string kind) => $"{Node}.{kind}{_made++}";
}
