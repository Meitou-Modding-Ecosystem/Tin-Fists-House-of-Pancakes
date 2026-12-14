using System.Runtime.CompilerServices;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace Fiefdom;

/// <summary>
/// Not the real Fiefdom: a stand-in with the method Fiefdom 0.8.1 sums a town's draw in, for the patch to find by name; its town draw is 1 (one
/// stocked mixed shop).
/// </summary>
sealed class FiefdomSystem
{
    /// <summary>
    /// Calls the private draw as Fiefdom's own code does.
    /// </summary>
    public double Draw(World world, PlayerTown town) => VisitorDrawOf(world, town, out _);

    /// <summary>
    /// The town's draw before any mod adds to it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    double VisitorDrawOf(World world, PlayerTown town, out int stockedShops)
    {
        stockedShops = 1;
        return 1.0;
    }
}
