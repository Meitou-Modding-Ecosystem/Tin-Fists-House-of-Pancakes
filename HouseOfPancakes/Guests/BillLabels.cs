using System.Globalization;
using System.Numerics;
using HouseOfPancakes.Kitchen;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The open bills over the dining tables (docs/house-of-pancakes.md "Bills"): from a group's first order until it pays, a label over its table
/// says what the orders are worth at full worth. Each frame places the published bills (<see cref="KitchenView.TableBills"/>) at their screen
/// points; the overlay draws them under the HUD, in the game's floater font.
/// </summary>
public sealed class BillLabels(Func<IKitchenScreen?> system) : IUiExtension
{
    /// <summary>
    /// How far over the table's centre a label sits, in world units: where the shop sale's floater starts.
    /// </summary>
    public const float Height = 15;

    /// <summary>
    /// The labels' font: the game's floaters'.
    /// </summary>
    const string Font = "Kenshi_FloaterFont_Medium";

    /// <summary>
    /// The labels' colour: the game's price floater's pale yellow.
    /// </summary>
    static readonly Vector4 Colour = new(1, 1, 0.6f, 0.9f);

    /// <summary>
    /// The labels' height in pixels.
    /// </summary>
    const float LineHeight = 24;

    /// <summary>
    /// The labels of this frame: each text and its screen point (the top centre).
    /// </summary>
    IReadOnlyList<(string Text, Vector2 At)> _shown = [];

    /// <summary>
    /// The labels' registered style.
    /// </summary>
    string _style = "";

    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id + ".bills";

    /// <inheritdoc />
    public void Register(UiRegistration registration)
    {
        _style = registration.RegisterStyle("bill-label", new UiStyle { Text = Colour, FontName = Font, TextAlign = "Center" });
        registration.Contribute(UiSlots.Overlay, Node);
    }

    /// <summary>
    /// Places this frame's labels: the published bills while the shown world is the one they were made in (<see cref="PlateDrawing.Current"/>),
    /// none otherwise.
    /// </summary>
    public void Frame(ModFrame frame) =>
        _shown = system() is { } latest && PlateDrawing.Current(latest.View, frame.Tick) ? Place(latest.View.TableBills, frame.Project) : [];

    /// <summary>
    /// Each bill's label text and screen point; a table behind the camera has none.
    /// </summary>
    public static IReadOnlyList<(string Text, Vector2 At)> Place(IEnumerable<TableBill> bills, Func<Vector3, Vector2?> project)
    {
        var shown = new List<(string, Vector2)>();
        foreach (var bill in bills)
        {
            if (project(bill.At + new Vector3(0, Height, 0)) is { } at) shown.Add((Text(bill.Worth), at));
        }

        return shown;
    }

    /// <summary>
    /// A bill's label: its worth in the game's money format.
    /// </summary>
    public static string Text(long worth) => "Bill c." + worth.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>
    /// The overlay: a label centred on each bill's point, letting the pointer through.
    /// </summary>
    UiNode Node(UiFrameContext frame)
    {
        var root = new UiNode(Id, UiNodeKind.Panel) { Placement = UiPlacement.Fill, Pickable = false, Animated = true, Layer = UiOverlayLayer.Back };
        int n = 0;
        foreach (var (text, at) in _shown)
        {
            float width = Math.Max(frame.Measure(text, Font).X, 1) + 8;
            var placement = new UiPlacement(width, LineHeight, at.X - width / 2, at.Y);
            root.Children.Add(new UiNode($"{Id}-{n++}", UiNodeKind.Label) { Placement = placement, Text = text, Style = _style });
        }

        return root;
    }
}
