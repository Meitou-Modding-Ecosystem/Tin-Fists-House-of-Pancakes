using HouseOfPancakes.Records;
using Meitou.Simulation;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// Heat lamps (docs/house-of-pancakes.md "Heat lamps"): on each check, every dish in a finished Serving Table with Heat Lamp gains the game hours
/// since the last check as heat lamp hours (<see cref="Dishes.Warm"/>), which age it at half the rate.
/// </summary>
public sealed class HeatLamps
{
    /// <summary>
    /// The game hour of the last check; NaN before the first (the first check after a load warms nothing).
    /// </summary>
    double _last = double.NaN;

    /// <summary>
    /// Warms the dishes under every heat lamp by the hours since the last check.
    /// </summary>
    public void Step(World world)
    {
        double since = double.IsNaN(_last) ? 0 : world.GameHours - _last;
        _last = world.GameHours;
        if (since <= 0) return;

        foreach (var site in world.Buildings.All)
        {
            if (site.Record != Ids.HeatedServingTable || !site.Complete || site.Destroyed) continue;
            if (Goods.StoreOf(world, site) is not { } store) continue;

            foreach (var dish in store.Items.Where(Dishes.IsDish)) Dishes.Warm(dish, since);
        }
    }
}
