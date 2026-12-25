using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The dining tables' seats (docs/house-of-pancakes.md "Dining tables"): spaced evenly round the table from its front (local +Z), each
/// <see cref="Clearance"/> past the table's edge as the game measures it (the footprint the production system reaches pieces by), facing the
/// table. The seats of a table record are measured once and kept.
/// </summary>
public sealed class Seating
{
    /// <summary>
    /// How far past the table's edge a seat is, in world units (0.1 m): room for a body.
    /// </summary>
    public const float Clearance = 4;

    /// <summary>
    /// How far out a seat is from the table's centre when the game gives no measure of its edge (tests, a game without footprints).
    /// </summary>
    public const float Unmeasured = 10;

    /// <summary>
    /// The farthest out a seat is looked for.
    /// </summary>
    const float Farthest = 60;

    /// <summary>
    /// How far a dining table may stand from its Welcome stand and still take that stand's guests: 100 m.
    /// </summary>
    public const float Reach = 1000;

    /// <summary>
    /// Each table record's seats, in the table's own frame.
    /// </summary>
    readonly Dictionary<string, Vector3[]> _local = new(StringComparer.Ordinal);

    /// <summary>
    /// How many a table record seats; 0 for a piece that is not a dining table.
    /// </summary>
    public static int SeatsOf(string? record) => record is not null && DiningRecords.Seats.TryGetValue(record, out int seats) ? seats : 0;

    /// <summary>
    /// Whether a site is a finished dining table of a faction a human plays.
    /// </summary>
    public static bool IsTable(World world, BuildSite site) =>
        SeatsOf(site.Record) > 0 && site.Complete && !site.Destroyed && Played.Faction(world, site.Owner);

    /// <summary>
    /// Where a seat of a table is on the ground.
    /// </summary>
    public Vector3 SeatAt(World world, BuildSite table, int seat)
    {
        var local = Local(world, table);
        var at = table.Position + Vector3.Transform(local[seat % local.Length], table.Rotation);
        return at with { Y = world.Walkability.GroundHeight(at.X, at.Z, at.Y) };
    }

    /// <summary>
    /// The yaw that faces a seat's sitter at its table.
    /// </summary>
    public static float FacingTable(BuildSite table, Vector3 seat) => MathF.Atan2(table.Position.X - seat.X, table.Position.Z - seat.Z);

    /// <summary>
    /// The dining table a group of <paramref name="size"/> is seated at: the stand owner's tables within <see cref="Reach"/> of the stand that seat
    /// as many and are not <paramref name="taken"/>, the fewest seats first, then the nearest; null for none.
    /// </summary>
    public static BuildSite? FreeTable(World world, BuildSite stand, int size, IReadOnlySet<string> taken) =>
        Tables(world, stand)
            .Where(t => SeatsOf(t.Record) >= size && !taken.Contains(t.Id))
            .OrderBy(t => SeatsOf(t.Record))
            .ThenBy(t => Base.Flat(t.Position, stand.Position))
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>
    /// The most seats of any of the stand owner's tables within <see cref="Reach"/> of the stand; 0 for none.
    /// </summary>
    public static int MostSeats(World world, BuildSite stand) => Tables(world, stand).Select(t => SeatsOf(t.Record)).DefaultIfEmpty(0).Max();

    /// <summary>
    /// The stand owner's dining tables within <see cref="Reach"/> of a stand.
    /// </summary>
    static IEnumerable<BuildSite> Tables(World world, BuildSite stand) =>
        world.Buildings.All.Where(t => t.Owner == stand.Owner && IsTable(world, t) && Base.Flat(t.Position, stand.Position) <= Reach);

    /// <summary>
    /// The seats of a table's record in its own frame, measured on this table the first time.
    /// </summary>
    Vector3[] Local(World world, BuildSite table)
    {
        if (_local.TryGetValue(table.Record, out var seats)) return seats;

        int count = Math.Max(SeatsOf(table.Record), 1);
        var gap = Chairs.Production(world)?.Settings.EdgeGap;
        seats = [.. Enumerable.Range(0, count).Select(seat => Measure(table, Direction(seat, count), gap))];
        _local[table.Record] = seats;
        return seats;
    }

    /// <summary>
    /// The way out from the table's centre to a seat, in its own frame: seat 0 at the front, the rest spaced evenly round.
    /// </summary>
    static Vector3 Direction(int seat, int count)
    {
        float angle = seat * 2 * MathF.PI / count;
        return new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle));
    }

    /// <summary>
    /// A seat out along <paramref name="direction"/>: the first point <see cref="Clearance"/> past the table's edge, or <see cref="Unmeasured"/>
    /// out when the game has no measure of it.
    /// </summary>
    static Vector3 Measure(BuildSite table, Vector3 direction, Func<BuildSite, Vector2, float?>? gap)
    {
        if (gap is null) return direction * Unmeasured;

        var way = Vector3.Transform(direction, table.Rotation);
        for (float reach = 1; reach <= Farthest; reach++)
        {
            var at = table.Position + way * reach;
            if (gap(table, new Vector2(at.X, at.Z)) is not { } edge) return direction * Unmeasured;
            if (edge >= Clearance) return direction * reach;
        }

        return direction * Farthest;
    }
}
