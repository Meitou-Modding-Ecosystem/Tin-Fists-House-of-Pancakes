using System.Numerics;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;

namespace HouseOfPancakes.Guests;

/// <summary>
/// Sending for guest groups (docs/house-of-pancakes.md "Guests"): which kind comes, how many, and the held platoon sent toward the Welcome stand.
/// </summary>
public static class Arrivals
{
    /// <summary>
    /// The ring around the stand a group spawns in, in world units (Bathhouse's).
    /// </summary>
    public const float MinRadius = 800, MaxRadius = 1500;

    /// <summary>
    /// How far in front of the stand guests wait, past the steward's post.
    /// </summary>
    public const float Queue = 40;

    /// <summary>
    /// How far apart guests wait across the stand's front.
    /// </summary>
    public const float Spacing = 8;

    /// <summary>
    /// The kind roll's counter salt.
    /// </summary>
    const ulong KindSalt = 0x9E57_0C0E;

    /// <summary>
    /// The size roll's counter salt.
    /// </summary>
    const ulong SizeSalt = 0x9E57_5123;

    /// <summary>
    /// A kind that may come to <paramref name="faction"/>'s restaurant now, by the world's random numbers; null for none.
    /// </summary>
    public static GuestKind? Pick(World world, PopulationData data, int serial, RngPurpose purpose, int faction)
    {
        var welcome = GuestKinds.Welcome(data, faction).ToList();
        if (welcome.Count == 0) return null;

        float roll = Rng.Float(Rng.Hash(world.Seed, (ulong)serial, purpose, KindSalt ^ (ulong)world.Tick));
        return welcome[(int)(roll * welcome.Count) % welcome.Count];
    }

    /// <summary>
    /// A group's size, from <see cref="GuestRecords.FewestMembers"/> to <paramref name="cap"/>, by the world's random numbers.
    /// </summary>
    public static int Roll(World world, int serial, RngPurpose purpose, int cap)
    {
        int most = Math.Clamp(cap, GuestRecords.FewestMembers, GuestRecords.MostMembers);
        int choices = most - GuestRecords.FewestMembers + 1;
        float roll = Rng.Float(Rng.Hash(world.Seed, (ulong)serial, purpose, SizeSalt ^ (ulong)world.Tick));
        return GuestRecords.FewestMembers + Math.Min((int)(roll * choices), choices - 1);
    }

    /// <summary>
    /// Where a guest waits at the stand: <see cref="Queue"/> in front of it, the group side by side across its front.
    /// </summary>
    public static Vector3 WaitSpot(BuildSite stand, int place, int size)
    {
        float across = (place - (size - 1) / 2f) * Spacing;
        return stand.Position + Vector3.Transform(new Vector3(across, 0, Queue), stand.Rotation);
    }

    /// <summary>
    /// Spawns a held group of a kind and size around the stand, homed at the nearest town, tagged and sent to the stand; false when the game
    /// refused.
    /// </summary>
    public static bool Spawn(World world, PopulationData data, GuestKind kind, int size, BuildSite stand, string tag)
    {
        var population = world.Systems.OfType<PopulationSystem>().FirstOrDefault();
        if (population is null || Home(data, stand.Position) is not { } home) return false;

        string template = GuestRecords.Template(GuestKinds.IndexOf(kind.Key), size);
        var around = Flat(stand.Position);
        int id = population.SpawnPlatoon(world, data.FactionIndex(kind.Faction), template, home, around, MinRadius, MaxRadius);
        if (id < 0 || world.Platoons.Find(id) is not { } platoon) return false;

        platoon.ModTag = tag;
        PopulationSystem.HoldPlatoon(world, id, true);
        PopulationSystem.SendPlatoon(world, id, Flat(WaitSpot(stand, 0, 1)));
        return true;
    }

    /// <summary>
    /// The town site nearest a point; null with no sites.
    /// </summary>
    static int? Home(PopulationData data, Vector3 at) =>
        data.Sites.Count == 0 ? null : data.Sites.MinBy(s => Vector3.DistanceSquared(s.Position, at))!.Index;

    /// <summary>
    /// A point on the ground plane.
    /// </summary>
    public static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
}
