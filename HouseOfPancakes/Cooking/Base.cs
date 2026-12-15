using System.Collections.Immutable;
using System.Numerics;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// The stove's base (docs/house-of-pancakes.md "Cook"): the outpost it stands in, whose stores the cook fetches from and whose serving tables
/// take its dishes. A stove in no outpost reaches <see cref="NoOutpostReach"/>.
/// </summary>
public static class Base
{
    /// <summary>
    /// How far a stove in no outpost reaches, in world units (1 = 1 dm): the 125 m a new outpost starts with.
    /// </summary>
    public const float NoOutpostReach = 1250;

    /// <summary>
    /// How far in front of a piece a worker stands, in world units.
    /// </summary>
    const float Front = 15;

    /// <summary>
    /// The pieces of the stove's base: built, standing, the same outpost (or within reach when it has none).
    /// </summary>
    public static IEnumerable<BuildSite> PiecesOf(World world, BuildSite stove) =>
        world.Buildings.All.Where(site => site.Complete && !site.Destroyed && SameBase(stove, site));

    /// <summary>
    /// The base's stores that hold <paramref name="record"/>, nearest first; never a stove or a serving table.
    /// </summary>
    public static IEnumerable<(BuildSite Site, Inventory Store)> StoresWith(World world, BuildSite stove, string record)
    {
        foreach (var site in PiecesOf(world, stove).OrderBy(s => Flat(s.Position, stove.Position)))
        {
            if (site.Record == Ids.Stove || IsServingTable(site.Record)) continue;
            if (world.Machines.Find(site.Id) is not { Data.IsStorage: true, Storage: { } store }) continue;
            if (Goods.Count(store, record) > 0) yield return (site, store);
        }
    }

    /// <summary>
    /// How many of each catalogue ingredient the base's stores hold (stoves and serving tables included), leaving out ingredients it lacks.
    /// </summary>
    public static ImmutableDictionary<string, int> Holdings(World world, BuildSite piece, IngredientCatalogue catalogue)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var site in PiecesOf(world, piece))
        {
            if (Goods.StoreOf(world, site) is not { } store) continue;

            foreach (var item in store.Items)
            {
                if (catalogue.Find(item.Record) is not null) counts[item.Record] = counts.GetValueOrDefault(item.Record) + item.Quantity;
            }
        }

        return counts.ToImmutableDictionary(StringComparer.Ordinal);
    }

    /// <summary>
    /// The base's nearest serving table with room for <paramref name="dish"/>, or null.
    /// </summary>
    public static BuildSite? TableFor(World world, BuildSite stove, ItemInstance dish) =>
        PiecesOf(world, stove)
            .Where(site => IsServingTable(site.Record))
            .OrderBy(site => Flat(site.Position, stove.Position))
            .FirstOrDefault(site => Goods.StoreOf(world, site)?.HasRoomFor(dish) == true);

    /// <summary>
    /// The base's serving tables and stoves holding a dish of the recipe <paramref name="key"/>, each with its oldest such dish: serving tables
    /// before stoves, older dishes first, then nearest first.
    /// </summary>
    public static IEnumerable<(BuildSite Site, ItemInstance Dish)> DishesOf(World world, BuildSite piece, string key)
    {
        var held = new List<(BuildSite Site, ItemInstance Dish)>();
        foreach (var site in PiecesOf(world, piece).Where(p => HoldsDishes(p.Record)))
        {
            if (OldestOf(world, site, key) is { } dish) held.Add((site, dish));
        }

        return held
            .OrderBy(h => !IsServingTable(h.Site.Record))
            .ThenBy(h => Dishes.Age(h.Dish))
            .ThenBy(h => Flat(h.Site.Position, piece.Position));
    }

    /// <summary>
    /// The oldest dish of the recipe <paramref name="key"/> in a piece's store, or null.
    /// </summary>
    public static ItemInstance? OldestOf(World world, BuildSite site, string key) =>
        Goods.StoreOf(world, site) is { } store ? Dishes.Oldest(store.Items.Where(i => Dishes.KeyOf(i) == key)) : null;

    /// <summary>
    /// How many dishes of the recipe <paramref name="key"/> the base's serving tables and stoves hold.
    /// </summary>
    public static int DishCount(World world, BuildSite piece, string key) =>
        PiecesOf(world, piece)
            .Where(p => HoldsDishes(p.Record))
            .Sum(p => Goods.StoreOf(world, p)?.Items.Count(i => Dishes.KeyOf(i) == key) ?? 0);

    /// <summary>
    /// Whether a record is a serving table, with or without its heat lamp.
    /// </summary>
    public static bool IsServingTable(string record) => record is Ids.ServingTable or Ids.HeatedServingTable;

    /// <summary>
    /// Whether a record keeps dishes: a serving table or a stove.
    /// </summary>
    public static bool HoldsDishes(string record) => record == Ids.Stove || IsServingTable(record);

    /// <summary>
    /// Where a worker stands to use a piece: in front of it.
    /// </summary>
    public static Vector3 FrontOf(BuildSite site) => FrontOf(site, Front);

    /// <summary>
    /// The point <paramref name="front"/> in front of a piece's centre (local +Z).
    /// </summary>
    public static Vector3 FrontOf(BuildSite site, float front) => At(site, new Vector3(0, 0, front));

    /// <summary>
    /// A point in a piece's own frame (+Z its front) in the world.
    /// </summary>
    public static Vector3 At(BuildSite site, Vector3 local) => site.Position + Vector3.Transform(local, site.Rotation);

    /// <summary>
    /// The distance between two points on the ground.
    /// </summary>
    public static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    /// <summary>
    /// Whether a piece is in the stove's base.
    /// </summary>
    static bool SameBase(BuildSite stove, BuildSite site)
    {
        if (stove.InNoTown) return Flat(stove.Position, site.Position) <= NoOutpostReach;

        return !site.InNoTown && site.Town == stove.Town;
    }
}
