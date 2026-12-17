using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;

namespace HouseOfPancakes.Guests;

/// <summary>
/// Where a steward or server with nothing to do goes (docs/house-of-pancakes.md "Steward", "Server"): one whose job list holds only that job keeps
/// its post; one with other jobs gives way to them, so the chooser walks on down its list, and comes back when there is work.
/// </summary>
public static class Posts
{
    /// <summary>
    /// Whether the character at <paramref name="slot"/> keeps its post with nothing to do: every job in its list is of <paramref name="type"/>.
    /// </summary>
    public static bool Keeps(World world, int slot, TaskType type) =>
        world.Characters.Cold(slot)?.Jobs is { Count: > 0 } jobs && jobs.All(job => job.Type == type);
}
