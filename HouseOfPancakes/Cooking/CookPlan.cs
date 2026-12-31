using System.Numerics;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// One stop of an errand: where to stand, how long to work there (game hours), what happens when the work is done (false ends the errand), and
/// whether the cook is preparing a dish.
/// </summary>
public sealed record Leg(Vector3 Point, double Hours, Func<World, int, bool> Done, bool IsCooking = false)
{
    /// <summary>The caption while preparing a dish.</summary>
    public string? Bar => IsCooking ? CookPlan.Cooking : null;
}

/// <summary>
/// The cook's next errand at a stove (docs/house-of-pancakes.md "Cook"), worked out fresh each time: put away a dish in hand, clear the stove's
/// oldest dish to a serving table when the stove is full, fetch one missing ingredient from the base's stores into the stove (only when the base
/// holds the whole recipe), or cook once everything is in it, the dish going into the stove. The recipe is the oldest order the base's serving
/// tables and stoves do not already cover and the base can make, else the first line of the stove's bill the base holds too few of. Null when
/// there is nothing to do.
/// </summary>
public sealed class CookPlan(PancakesSystem kitchen)
{
    /// <summary>
    /// The work bar's caption while cooking.
    /// </summary>
    public const string Cooking = "Cooking";

    /// <summary>
    /// How long putting things down or picking them up takes, in game hours.
    /// </summary>
    public const double Handling = 0.05;

    /// <summary>
    /// The errand for the cook in <paramref name="slot"/> at <paramref name="stove"/>, or null.
    /// </summary>
    public Queue<Leg>? Plan(World world, int slot, BuildSite stove) => Decide(world, slot, stove).Legs;

    /// <summary>
    /// The errand for the cook in <paramref name="slot"/> (-1: none, nothing carried) at <paramref name="stove"/>, or null, and in a few words
    /// for the player what it does or why it does nothing (the stove's Cook line).
    /// </summary>
    public (Queue<Leg>? Legs, string Why) Decide(World world, int slot, BuildSite stove)
    {
        var carried = Goods.Carried(world, slot);
        if (Goods.StoreOf(world, stove) is not { } larder) return (null, "The stove has no store");
        if (carried?.Items.Find(Dishes.IsDish) is { } held) return PutAway(world, stove, larder, held);
        if (Recipe(world, stove, larder, carried) is not { } grid) return (null, Idle(stove));

        string dish = NameOf(grid);
        if (Dishes.Make(world, grid, kitchen.Catalogue) is not { } probe) return (null, $"Can't make {dish}");
        if (Full(world, grid, larder, probe) && Dishes.Oldest(larder.Items.Where(Dishes.IsDish)) is { } oldest) return Clear(world, stove, oldest);

        var missing = Missing(grid, larder);
        if (missing is null) return (Queue(Cook(stove, grid)), $"Cooking {dish}");

        var (ingredient, lacking) = missing.Value;
        if (Goods.Count(carried, ingredient) > 0) return (Queue(Stock(stove, grid)), $"Putting {IngredientName(ingredient)} in the stove");
        if (Short(world, stove, grid, larder, carried) is { } shortOf)
            return (null, $"Short of {IngredientName(shortOf.Ingredient)} for {dish}: {shortOf.Have} of {shortOf.Need} in the base's stores");

        return (Queue(Fetch(world, stove, ingredient, lacking), Stock(stove, grid)), $"Fetching {IngredientName(ingredient)} for {dish}");
    }

    /// <summary>
    /// A dish in the cook's hands goes to the nearest serving table with room, else back into the stove.
    /// </summary>
    static (Queue<Leg>? Legs, string Why) PutAway(World world, BuildSite stove, Inventory larder, ItemInstance held)
    {
        if (Queue(Serve(world, stove, held)) is { } serve) return (serve, "Taking a dish to a serving table");
        if (larder.HasRoomFor(held)) return (Queue(Return(stove)), "Putting a dish in the stove");

        return (null, "Holding a dish. The stove is full and no serving table has room");
    }

    /// <summary>
    /// Takes the stove's oldest dish to the nearest serving table with room, to make room in the stove.
    /// </summary>
    static (Queue<Leg>? Legs, string Why) Clear(World world, BuildSite stove, ItemInstance oldest)
    {
        if (Serve(world, stove, oldest) is not { } serve) return (null, "The stove is full of dishes and no serving table has room");

        return (Queue(Unload(stove), serve), "Taking a dish from the stove to a serving table");
    }

    /// <summary>
    /// Whether the stove has no room for the next dish, or for the next ingredient the recipe lacks.
    /// </summary>
    static bool Full(World world, RecipeGrid grid, Inventory larder, ItemInstance probe)
    {
        if (!larder.HasRoomFor(probe)) return true;

        return Missing(grid, larder) is ({ } ingredient, _) && Goods.Make(world, ingredient) is { } unit && !larder.HasRoomFor(unit);
    }

    /// <summary>
    /// A recipe's name as the book shows it, or as it would be named (the book is not changed).
    /// </summary>
    string NameOf(RecipeGrid grid) => kitchen.View.Find(grid.Key)?.Name ?? RecipeNamer.Name(grid, kitchen.Catalogue, kitchen.View.Seed);

    /// <summary>
    /// An ingredient's name.
    /// </summary>
    string IngredientName(string id) => kitchen.Catalogue.Find(id)?.Name ?? id;

    /// <summary>
    /// What the cook makes: the oldest order not yet covered by dishes in the base whose ingredients the base holds, else the first line of the
    /// stove's bill the base holds fewer of than its orders and its keep-ready count and can make, else the first such order or line it can't
    /// make (so the Cook line names what it is short of). Null when nothing is wanted.
    /// </summary>
    RecipeGrid? Recipe(World world, BuildSite stove, Inventory larder, Inventory? carried)
    {
        var orders = kitchen.Guests.Wanted(stove.Owner).ToList();
        var uncovered = Uncovered(world, stove, orders);
        if (uncovered.FirstOrDefault(grid => InBase(world, stove, grid, larder, carried)) is { } order) return order;

        var lacking = kitchen.Bill(stove.Id)
            .Where(line => Base.DishCount(world, stove, line.Key) < orders.Where(o => o.Key == line.Key).Sum(o => o.Count) + line.Keep)
            .Select(line => RecipeGrid.FromKey(line.Key))
            .ToList();
        return lacking.FirstOrDefault(grid => InBase(world, stove, grid, larder, carried)) ?? uncovered.FirstOrDefault() ?? lacking.FirstOrDefault();
    }

    /// <summary>
    /// The ordered recipes, oldest order first, that the base's serving tables and stoves hold fewer dishes of than are ordered.
    /// </summary>
    static List<RecipeGrid> Uncovered(World world, BuildSite stove, IEnumerable<(string Key, int Count)> orders) =>
        [.. orders.Where(o => Base.DishCount(world, stove, o.Key) < o.Count).Select(o => RecipeGrid.FromKey(o.Key))];

    /// <summary>
    /// Why a cook with nothing to make does nothing: every order's dish waiting for a server, an empty bill, or every line's dishes ready (or
    /// made only to order).
    /// </summary>
    string Idle(BuildSite stove)
    {
        if (kitchen.Guests.Wanted(stove.Owner).Any()) return "Every order has its dish ready. Waiting for a server to take it";

        var bill = kitchen.Bill(stove.Id);
        if (bill.Count == 0) return "No orders and nothing on the stove's bill";
        if (bill.All(line => line.Keep == 0)) return "Waiting for orders. The bill's dishes are made only to order";

        return "Waiting for orders. Every dish on the bill has enough ready";
    }

    #region Legs

    /// <summary>
    /// Carries a held dish to the nearest serving table with room; null when none has room.
    /// </summary>
    static Leg? Serve(World world, BuildSite stove, ItemInstance dish)
    {
        if (Base.TableFor(world, stove, dish) is not { } table) return null;

        return new Leg(Base.FrontOf(table), Handling, (w, s) => Put(w, s, table));
    }

    /// <summary>
    /// Takes up to <paramref name="most"/> of an ingredient from the nearest store holding it; null when no store does.
    /// </summary>
    static Leg? Fetch(World world, BuildSite stove, string ingredient, int most)
    {
        if (Base.StoresWith(world, stove, ingredient).FirstOrDefault() is not ({ } store, _)) return null;

        return new Leg(Base.FrontOf(store), Handling, (w, s) => Pick(w, s, store, ingredient, most));
    }

    /// <summary>
    /// Picks the stove's oldest dish into the cook's hands.
    /// </summary>
    static Leg Unload(BuildSite stove) => new(AtStove(stove), Handling, (w, s) => PickDish(w, s, stove));

    /// <summary>
    /// Puts the held dish back into the stove.
    /// </summary>
    static Leg Return(BuildSite stove) => new(AtStove(stove), Handling, (w, s) => Put(w, s, stove));

    /// <summary>
    /// Puts the carried ingredients the recipe still lacks into the stove.
    /// </summary>
    static Leg Stock(BuildSite stove, RecipeGrid grid) => new(AtStove(stove), Handling, (w, s) => Load(w, s, stove, grid));

    /// <summary>
    /// Cooks the recipe at the stove for the flat cooking time.
    /// </summary>
    Leg Cook(BuildSite stove, RecipeGrid grid) => new(AtStove(stove), DishValue.CookHours, (w, s) => Cooked(w, s, stove, grid), IsCooking: true);

    /// <summary>
    /// Where the cook stands at the stove: its middle use node, at the front.
    /// </summary>
    static Vector3 AtStove(BuildSite stove) => Base.FrontOf(stove, KitchenRecords.StoveFront);

    #endregion

    #region Done

    /// <summary>
    /// Puts the held dish in a serving table or the stove; false when it is gone or there is no room.
    /// </summary>
    static bool Put(World world, int slot, BuildSite holder)
    {
        if (Goods.Carried(world, slot) is not { } carried || Goods.StoreOf(world, holder) is not { } store) return false;
        if (carried.Items.Find(Dishes.IsDish) is not { } dish || !store.HasRoomFor(dish)) return false;

        carried.Remove(dish);
        store.Add(dish);
        world.Machines.Touch();
        return true;
    }

    /// <summary>
    /// Picks the stove's oldest dish into the cook's hands; false when there is none or no room.
    /// </summary>
    static bool PickDish(World world, int slot, BuildSite stove)
    {
        if (Goods.Carried(world, slot) is not { } carried || Goods.StoreOf(world, stove) is not { } larder) return false;
        if (Dishes.Oldest(larder.Items.Where(Dishes.IsDish)) is not { } dish) return false;

        larder.Remove(dish);
        if (!carried.Add(dish))
        {
            larder.Add(dish);
            return false;
        }

        world.Machines.Touch();
        return true;
    }

    /// <summary>
    /// Picks an ingredient from a store into the cook's hands; false when nothing came.
    /// </summary>
    static bool Pick(World world, int slot, BuildSite store, string ingredient, int most)
    {
        if (Goods.Carried(world, slot) is not { } carried || Goods.StoreOf(world, store) is not { } from) return false;

        int moved = Goods.Move(world, from, carried, ingredient, most);
        if (moved > 0) world.Machines.Touch();
        return moved > 0;
    }

    /// <summary>
    /// Puts what the cook carries of the recipe's ingredients into the stove, as many as it still lacks; false when nothing went in.
    /// </summary>
    static bool Load(World world, int slot, BuildSite stove, RecipeGrid grid)
    {
        if (Goods.Carried(world, slot) is not { } carried || Goods.StoreOf(world, stove) is not { } larder) return false;

        int moved = 0;
        foreach (var (ingredient, need) in Needs(grid))
            moved += Goods.Move(world, carried, larder, ingredient, need - Goods.Count(larder, ingredient));

        if (moved > 0) world.Machines.Touch();
        return moved > 0;
    }

    /// <summary>
    /// Uses up the recipe's ingredients in the stove and puts the dish in the stove (in the cook's hands when the stove has no room); false when an
    /// ingredient went missing meanwhile.
    /// </summary>
    bool Cooked(World world, int slot, BuildSite stove, RecipeGrid grid)
    {
        if (Goods.StoreOf(world, stove) is not { } larder || Missing(grid, larder) is not null) return false;
        if (Dishes.Make(world, grid, kitchen.Catalogue) is not { } dish) return false;

        foreach (var (ingredient, need) in Needs(grid))
        {
            for (int i = 0; i < need; i++) Goods.Take(larder, ingredient);
        }

        Dishes.Stamp(dish, world.GameHours);
        if (!larder.Add(dish)) Goods.Carried(world, slot)?.Add(dish);
        kitchen.Cooked(grid.Key);
        world.Machines.Touch();
        return true;
    }

    #endregion

    #region Reading

    /// <summary>
    /// How many of each ingredient one dish of the recipe uses, in grid order.
    /// </summary>
    public static IEnumerable<(string Ingredient, int Need)> Needs(RecipeGrid grid) =>
        Enumerable.Range(0, RecipeGrid.Cells)
            .Select(cell => grid[cell])
            .OfType<string>()
            .Where(id => id.Length > 0)
            .GroupBy(id => id, StringComparer.Ordinal)
            .Select(g => (g.Key, g.Count()));

    /// <summary>
    /// The first ingredient the larder lacks and how many short it is; null when it holds the whole recipe.
    /// </summary>
    public static (string Ingredient, int Short)? Missing(RecipeGrid grid, Inventory larder)
    {
        foreach (var (ingredient, need) in Needs(grid))
        {
            int have = Goods.Count(larder, ingredient);
            if (have < need) return (ingredient, need - have);
        }

        return null;
    }

    /// <summary>
    /// Whether the stove, the cook's hands and the base's stores hold the whole recipe between them, so fetching never half fills the stove.
    /// </summary>
    static bool InBase(World world, BuildSite stove, RecipeGrid grid, Inventory larder, Inventory? carried) =>
        Short(world, stove, grid, larder, carried) is null;

    /// <summary>
    /// The first ingredient the stove, the cook's hands and the base's stores hold too few of between them, with how many they hold and the recipe
    /// needs; null when they hold the whole recipe.
    /// </summary>
    static (string Ingredient, int Have, int Need)? Short(World world, BuildSite stove, RecipeGrid grid, Inventory larder, Inventory? carried)
    {
        foreach (var (ingredient, need) in Needs(grid))
        {
            int have = Goods.Count(larder, ingredient) + Goods.Count(carried, ingredient)
                + Base.StoresWith(world, stove, ingredient).Sum(s => Goods.Count(s.Store, ingredient));
            if (have < need) return (ingredient, have, need);
        }

        return null;
    }

    /// <summary>
    /// The legs as an errand; null when any is missing.
    /// </summary>
    static Queue<Leg>? Queue(params Leg?[] legs) => legs.Any(l => l is null) ? null : new Queue<Leg>(legs!);

    #endregion
}
