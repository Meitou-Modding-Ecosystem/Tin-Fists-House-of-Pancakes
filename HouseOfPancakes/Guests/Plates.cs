using System.Collections.Immutable;
using System.Numerics;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace HouseOfPancakes.Guests;

/// <summary>
/// A dish shown on a table: its draw key, the look building drawn and where (docs/house-of-pancakes.md "Dishes on the table").
/// </summary>
/// <param name="Key">The draw key, one per eater.</param>
/// <param name="Look">The look building's record id.</param>
/// <param name="Transform">Where it is drawn: turned so its front faces the eater, on the table top.</param>
public readonly record struct Plate(string Key, string Look, Matrix4x4 Transform);

/// <summary>
/// The dishes on the tables (docs/house-of-pancakes.md "Dishes on the table"): while a guest eats its order, or a squad diner its meal, the
/// dish's look stands on the table top in front of it, <see cref="Inset"/> in from the table's edge on the line from the table's centre to the
/// eater. The look follows the dish's shape (<see cref="LookOf"/>).
/// </summary>
public static class Plates
{
    /// <summary>
    /// How far in from the table's edge a dish's centre sits, in world units (0.1 m).
    /// </summary>
    public const float Inset = 2.5f;

    /// <summary>
    /// The step the table's edge is looked for in, and the farthest out.
    /// </summary>
    const float Step = 0.5f, Farthest = 60;

    /// <summary>
    /// Each dining table's top above its origin, in world units: measured on its model (the 2 top's own model 8.9; the game's Table
    /// <c>table1.mesh</c> 9.1, between its planks' 8.9 and 9.3, at its scale 1.1; the game's Round table <c>roundTable.mesh</c> 7.6).
    /// </summary>
    public static IReadOnlyDictionary<string, float> Tops { get; } = new Dictionary<string, float>(StringComparer.Ordinal)
    {
        [Ids.Table2] = 8.9f,
        [Ids.Table4] = 10.0f,
        [Ids.Table6] = 7.6f,
    };

    /// <summary>
    /// The look a dish of this shape is shown with: a bake the casserole, a salad or skewer the grilled meat, a toast or odd toast the cactus
    /// jack flapjacks, a taco or odd taco the taco, any other the rice bowl.
    /// </summary>
    public static string LookOf(DishShape shape) => shape switch
    {
        DishShape.Bake => Ids.CasseroleLook,
        DishShape.Salad or DishShape.Skewer => Ids.GrilledMeatLook,
        DishShape.Toast or DishShape.OddToast => Ids.CactusJackLook,
        DishShape.Taco or DishShape.OddTaco => Ids.TacoLook,
        _ => Ids.RiceBowlLook,
    };

    /// <summary>
    /// The dishes on the tables now: each eating guest's order and each seated squad diner's meal.
    /// </summary>
    public static ImmutableArray<Plate> Of(World world, Dining dining, Meals meals, IngredientCatalogue catalogue)
    {
        var plates = ImmutableArray.CreateBuilder<Plate>();
        foreach (var guest in dining.Guests.Where(g => g.Phase == GuestPhase.Eating && g.Order is not null))
        {
            if (dining.PartyOf(guest.Party)?.Table is not { } table) continue;
            if (On(world, guest.Who, table, guest.Order!, catalogue) is { } plate) plates.Add(plate);
        }

        foreach (var diner in meals.Diners)
        {
            if (meals.DishKeyOf(world, diner) is not { } key) continue;
            if (On(world, diner.Who, diner.Table, key, catalogue) is { } plate) plates.Add(plate);
        }

        return plates.ToImmutable();
    }

    /// <summary>
    /// The plate of an eater at a table, of the recipe <paramref name="key"/>; null when the eater or the table is gone.
    /// </summary>
    static Plate? On(World world, LastingId who, string tableId, string key, IngredientCatalogue catalogue)
    {
        if (world.Buildings.Find(tableId) is not { } table || !Seating.IsTable(world, table)) return null;
        if (!world.Characters.TryResolveNext(world.LastingIds.Find(who), out int slot)) return null;

        var look = LookOf(DishShapes.Of(RecipeGrid.FromKey(key), catalogue));
        var at = Place(table, world.Characters.Next[slot].Position, Chairs.Production(world)?.Settings.EdgeGap);
        return new Plate($"plate.{who.Value}", look, at);
    }

    /// <summary>
    /// Where a dish stands for an eater at <paramref name="eater"/>: toward it from the table's centre, <see cref="Inset"/> in from the edge
    /// <paramref name="gap"/> measures (or from <see cref="Seating.Unmeasured"/> less <see cref="Seating.Clearance"/> without one), on the
    /// table's top, its front (+Z) facing the eater.
    /// </summary>
    public static Matrix4x4 Place(BuildSite table, Vector3 eater, Func<BuildSite, Vector2, float?>? gap)
    {
        var way = new Vector3(eater.X - table.Position.X, 0, eater.Z - table.Position.Z);
        way = way.LengthSquared() > 1e-6f ? Vector3.Normalize(way) : Vector3.Transform(Vector3.UnitZ, table.Rotation);

        float reach = Math.Max(Edge(table, way, gap) - Inset, 0);
        var at = table.Position + way * reach + Vector3.UnitY * Tops.GetValueOrDefault(table.Record, Tops[Ids.Table4]);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(way.X, way.Z));
        return Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
    }

    /// <summary>
    /// How far out from the table's centre its edge is along <paramref name="way"/>: the first point the game puts outside its footprint.
    /// </summary>
    static float Edge(BuildSite table, Vector3 way, Func<BuildSite, Vector2, float?>? gap)
    {
        if (gap is null) return Seating.Unmeasured - Seating.Clearance;

        for (float reach = Step; reach <= Farthest; reach += Step)
        {
            var at = table.Position + way * reach;
            if (gap(table, new Vector2(at.X, at.Z)) is not { } edge) return Seating.Unmeasured - Seating.Clearance;
            if (edge > 0) return reach - Step / 2;
        }

        return Farthest;
    }
}
