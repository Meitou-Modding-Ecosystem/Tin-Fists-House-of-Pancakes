using System.Numerics;
using HouseOfPancakes.Cooking;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The game's chairs a dining table's guests sit on (docs/house-of-pancakes.md "Dining tables"): the player's finished chairs of the kind that
/// faces the nearest table (chair functionality, flags 1: Stool, Old Stool, Sitting Box, Sitting Pillow) within <see cref="Near"/> of the table's
/// edge, whose nearest table is this one, so the sitter faces it. A bench or a throne faces its own way and is left out.
/// </summary>
public static class Chairs
{
    /// <summary>
    /// How far past a table's edge a chair may stand and still be one of its chairs, in world units (0.1 m).
    /// </summary>
    public const float Near = 15;

    /// <summary>
    /// How near a floor seat may be to a guest's chair before another floor seat is taken first, in world units.
    /// </summary>
    public const float Clear = 6;

    /// <summary>
    /// The chair functionality's flags of a chair that faces the nearest table.
    /// </summary>
    const int FacesTable = 1;

    /// <summary>
    /// The world's production system, which seats characters on chairs and measures pieces; null without one (tests).
    /// </summary>
    public static ProductionSystem? Production(World world) => world.Systems.OfType<ProductionSystem>().FirstOrDefault();

    /// <summary>
    /// A table's chairs, going round it from its front (as its floor seats do), then by id; none without a production system.
    /// </summary>
    public static IReadOnlyList<BuildSite> Round(World world, BuildSite table)
    {
        if (Production(world) is not { } production) return [];

        return
        [
            .. world.Buildings.All
                .Where(c => IsChair(world, production, c) && Beside(production, table, c) && Faces(world, production, c, table))
                .OrderBy(c => AngleFrom(table, c.Position))
                .ThenBy(c => c.Id, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// Whether a piece is a finished chair of the player's that faces the nearest table.
    /// </summary>
    static bool IsChair(World world, ProductionSystem production, BuildSite site) =>
        site.Complete && !site.Destroyed && site.Owner == world.Player.Faction
        && production.Data(site.Record) is { Function: TownBuildings.ChairFunction, FunctionFlags: FacesTable };

    /// <summary>
    /// Whether a chair stands within <see cref="Near"/> of the table's edge (of its centre plus <see cref="Seating.Unmeasured"/> when the game gives
    /// no measure of the edge).
    /// </summary>
    static bool Beside(ProductionSystem production, BuildSite table, BuildSite chair)
    {
        var at = new Vector2(chair.Position.X, chair.Position.Z);
        if (production.Settings.EdgeGap?.Invoke(table, at) is { } gap) return gap <= Near;

        return Base.Flat(chair.Position, table.Position) <= Seating.Unmeasured + Near;
    }

    /// <summary>
    /// Whether the chair faces this table: the table is one the game turns the chair's sitter to (in the chair's building, else its outpost) and no
    /// other is nearer (the game's rule, docs/game/ai-tasks.md "Seat facing" in the engine).
    /// </summary>
    static bool Faces(World world, ProductionSystem production, BuildSite chair, BuildSite table)
    {
        if (!Faceable(production, chair, table)) return false;

        float own = Vector3.DistanceSquared(table.Position, chair.Position);
        if (chair.Parent is { } parent && world.Fixtures.TablesOfBuilding(parent).Any(at => Vector3.DistanceSquared(at, chair.Position) < own))
            return false;

        return !world.Buildings.All.Any(other => other != table && Faceable(production, chair, other)
            && Vector3.DistanceSquared(other.Position, chair.Position) < own);
    }

    /// <summary>
    /// Whether the game may turn a chair's sitter to a piece: a finished table, corpse disposal or refinery in the chair's building, or in its
    /// outpost when the chair stands in none.
    /// </summary>
    static bool Faceable(ProductionSystem production, BuildSite chair, BuildSite other) =>
        other.Complete && !other.Destroyed && other.Parent == chair.Parent && (chair.Parent is not null || other.Town == chair.Town)
        && production.Data(other.Record)?.Function is TownBuildings.TableFunction or TownBuildings.CorpseDisposalFunction
            or TownBuildings.RefineryFunction;

    /// <summary>
    /// The angle of a point round a table from its front (local +Z), from 0 to a full turn.
    /// </summary>
    static float AngleFrom(BuildSite table, Vector3 at)
    {
        var local = Vector3.Transform(at - table.Position, Quaternion.Inverse(table.Rotation));
        float angle = MathF.Atan2(local.X, local.Z);
        return angle < 0 ? angle + MathF.Tau : angle;
    }
}
