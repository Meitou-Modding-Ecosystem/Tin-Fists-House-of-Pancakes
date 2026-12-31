using HouseOfPancakes.Kitchen;
using Meitou.Modding;

namespace HouseOfPancakes.Guests;

/// <summary>
/// Draws the published plates (<see cref="Plates"/>) each frame, on the host's thread: only while the shown world is the one they were made in,
/// judged by its tick, so a world left for the main menu or another save shows none.
/// </summary>
public sealed class PlateDrawing(Func<IKitchenScreen?> system, ModMeshes meshes)
{
    /// <summary>
    /// How many ticks the shown world may be past the plates' publish before they count as another world's: a few checks.
    /// </summary>
    public const long Stale = 4 * PancakesSystem.CheckEveryTicks;

    /// <summary>
    /// Draws this frame's plates.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        if (system() is not { } latest || !Current(latest.View, frame.Tick)) return;

        foreach (var plate in latest.View.Plates) meshes.DrawBuilding(plate.Key, plate.Look, plate.Transform);
    }

    /// <summary>
    /// Whether a view's plates belong to the world at tick <paramref name="tick"/>.
    /// </summary>
    public static bool Current(KitchenView view, long tick) => tick >= view.Tick && tick - view.Tick <= Stale;
}
