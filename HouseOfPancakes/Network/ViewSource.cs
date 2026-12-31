using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;

namespace HouseOfPancakes.Network;

/// <summary>
/// Publishes <see cref="KitchenView"/> with each snapshot (docs/house-of-pancakes.md "Multiplayer"): the view the system published last, the same
/// object until the next one.
/// </summary>
public sealed class ViewSource(Func<PancakesSystem?> system) : ISnapshotSource
{
    public object? Publish(World world) => system()?.View ?? KitchenView.Empty;
}

/// <summary>
/// The kitchen the windows and panels read (docs/house-of-pancakes.md "Multiplayer"): the view taken from the shown snapshot once a frame, on the
/// host and on a joined player's game alike, with the Serving Menu of the faction its viewer plays.
/// </summary>
public sealed class KitchenFeed(IngredientCatalogue catalogue) : IKitchenScreen
{
    /// <summary>
    /// The view of the snapshot shown now, as the viewer's faction sees it (<see cref="KitchenView.Empty"/> before a world runs).
    /// </summary>
    public KitchenView View { get; private set; } = KitchenView.Empty;

    /// <inheritdoc />
    public IngredientCatalogue Catalogue { get; } = catalogue;

    /// <summary>
    /// The faction the viewer plays (-1 before a game starts for it).
    /// </summary>
    public int Faction { get; private set; } = -1;

    /// <summary>
    /// Whether a world runs (its view has arrived).
    /// </summary>
    public bool Running { get; private set; }

    /// <summary>
    /// The feed while a world runs, else null: what the windows read.
    /// </summary>
    public KitchenFeed? Shown => Running ? this : null;

    /// <summary>
    /// Takes the view and the viewer's faction out of <paramref name="snapshot"/>.
    /// </summary>
    public void Take(WorldSnapshot? snapshot)
    {
        var view = snapshot?.Extra<KitchenView>();
        Faction = snapshot?.Viewer.Faction ?? -1;
        Running = view is not null;
        View = view?.For(Faction) ?? KitchenView.Empty;
    }
}
