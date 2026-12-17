using System.Runtime.CompilerServices;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace Fiefdom;

/// <summary>
/// Not the real Fiefdom: a stand-in with the methods Fiefdom sums a town's draw in (0.8.1) and lists its visitors' seats in (0.9.8), for the
/// patches to find by name; its town draw is 1 (one stocked mixed shop) and its seats are every finished piece of the world.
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

    /// <summary>
    /// Calls the private seat list as Fiefdom's own code does.
    /// </summary>
    public static List<(BuildSite Site, bool Indoors)> Seats(World world, PlayerTown town) => PublicSeats(world, town);

    /// <summary>
    /// Every finished piece, before any mod drops one.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static List<(BuildSite Site, bool Indoors)> PublicSeats(World world, PlayerTown town) =>
        [.. world.Buildings.All.Where(s => s.Complete).Select(s => (s, s.Parent is not null))];
}
