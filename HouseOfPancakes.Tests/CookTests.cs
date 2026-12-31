using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The cook's errands (docs/house-of-pancakes.md "Cook") on the installed game's records: fetch a missing ingredient into the stove, cook once the
/// stove holds the whole recipe into the stove, with or without a serving table, a guest's order before the stove's recipe, a full stove's oldest
/// dish to a serving table, servers' dishes from serving tables first and oldest first, and nothing without a recipe or the ingredient anywhere in
/// the base. Skipped without an install.
/// </summary>
public sealed class CookTests
{
    [Fact]
    public void A_cooked_dish_is_the_kind_its_shape_shows()
    {
        var rig = new Rig();
        string bread = rig.Bread, meat = rig.Meat;
        var taco = new RecipeGrid([bread, null, bread, bread, meat, bread, bread, bread, bread]);

        var dish = Dishes.Make(rig.World, taco, rig.Kitchen.Catalogue)!;

        Assert.Equal(DishShape.Taco, DishShapes.Of(taco, rig.Kitchen.Catalogue));
        Assert.Equal(Ids.TacoDish, dish.Record);
        Assert.Equal(taco.Key, Dishes.KeyOf(dish));
    }

    [Fact]
    public void A_missing_ingredient_is_fetched_from_a_store_into_the_stove()
    {
        var rig = new Rig();
        rig.Stock(rig.Store, rig.Bread, 5);
        rig.Stock(rig.Store, rig.Meat, 5);

        var legs = rig.Plan()!.ToList();

        Assert.Equal([Base.FrontOf(rig.Store), Base.FrontOf(rig.Stove, KitchenRecords.StoveFront)], legs.Select(l => l.Point));
    }

    [Fact]
    public void A_stove_holding_the_whole_recipe_cooks_it_for_ten_minutes()
    {
        var rig = new Rig();
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);

        var leg = Assert.Single(rig.Plan()!);

        Assert.Equal(Base.FrontOf(rig.Stove, KitchenRecords.StoveFront), leg.Point);
        Assert.Equal(DishValue.CookHours, leg.Hours);
        Assert.Equal(CookPlan.Cooking, leg.Bar);
    }

    [Fact]
    public void The_cook_learns_during_a_dish_and_stops_when_the_job_is_cancelled()
    {
        var rig = new Rig();
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);
        var world = rig.World;
        var cooks = rig.Kitchen.CookJobs;
        var stats = new CharacterStats();
        var cook = new CharacterCold { Stats = stats, Race = new RaceData(), IsPlayer = true };
        cook.Jobs.Add(new PermaJob(Cooks.Type, rig.Stove.Id));
        var at = Assert.Single(rig.Plan()!).Point;
        int slot = world.Characters.Spawn(new CharacterHot { Position = at, Health = 100 }, cook, 0).Slot;
        float before = stats.Stored(StatsEnumerated.Cooking);
        cooks.Start(world, slot, 0);
        world.Characters.Next[slot].Task = (byte)CharacterTask.Idle;
        cooks.Step(world);
        Assert.Equal(before, stats.Stored(StatsEnumerated.Cooking));

        world.GameHours += DishValue.CookHours / 2;
        cooks.Step(world);
        float halfway = stats.Stored(StatsEnumerated.Cooking);
        Assert.True(halfway > before);
        cooks.Stop(world, slot, 0);
        world.GameHours += DishValue.CookHours;
        cooks.Step(world);
        Assert.Equal(halfway, stats.Stored(StatsEnumerated.Cooking));
    }

    [Fact]
    public void Nothing_to_do_without_the_ingredient_in_the_base()
    {
        var rig = new Rig();
        rig.Stock(rig.Store, rig.Bread, 5);

        Assert.Null(rig.Plan());
    }

    [Fact]
    public void A_guests_order_the_base_can_make_is_cooked_before_the_stoves_recipe()
    {
        var rig = new Rig();
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Ordered(rig.BreadOnly);

        var leg = Assert.Single(rig.Plan()!);

        Assert.Equal(CookPlan.Cooking, leg.Bar);
    }

    [Fact]
    public void An_order_already_waiting_on_the_serving_table_is_not_cooked_again()
    {
        var rig = new Rig();
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Ordered(rig.BreadOnly);
        var dish = Dishes.Make(rig.World, rig.BreadOnly, rig.Kitchen.Catalogue)!;
        Assert.True(rig.World.Machines.Find(rig.Table.Id)!.Storage!.Add(dish));

        Assert.Null(rig.Plan());
    }

    [Fact]
    public void A_load_that_left_dishes_holding_more_than_their_full_value_is_mended_everywhere()
    {
        var rig = new Rig();
        float full = DishValue.Nutrition(rig.BreadOnly, rig.Kitchen.Catalogue);
        var stored = Loaded(rig);
        var carried = Loaded(rig);
        var bagged = Loaded(rig);
        var dropped = Loaded(rig);
        var eaten = Loaded(rig);
        eaten.Charges = 5;
        Assert.True(rig.World.Machines.Find(rig.Stove.Id)!.Storage!.Add(stored));
        var who = rig.World.Characters.Spawn(new CharacterHot { Position = new Vector3(5000, 0, 0), Health = 100 },
            new CharacterCold { Name = "C", Inventory = new Inventory() }, 0);
        var own = rig.World.Characters.Cold(who.Slot)!.Inventory!;
        own.Items.Add(carried);
        own.Items.Add(eaten);
        own.Items.Add(new ItemInstance { Record = "bag", Contents = new Inventory { Items = { bagged } } });
        rig.World.GroundItems.Drop(dropped, new Vector3(5000, 0, 10), 0);

        Assert.Equal(5, Dishes.Mend(rig.World, rig.Kitchen.Catalogue));

        Assert.All(new[] { stored, carried, bagged, dropped, eaten }, dish => Assert.Equal(full, dish.MaxCharges));
        Assert.Equal(0, Dishes.Mend(rig.World, rig.Kitchen.Catalogue));
    }

    [Fact]
    public void Mending_leaves_a_whole_dish_and_other_items_alone()
    {
        var rig = new Rig();
        var dish = Dishes.Make(rig.World, rig.BreadOnly, rig.Kitchen.Catalogue)!;
        var bread = new ItemInstance { Record = rig.Bread, Charges = 30, MaxCharges = 1 };

        Assert.False(Dishes.Mend(dish, rig.Kitchen.Catalogue));
        Assert.False(Dishes.Mend(bread, rig.Kitchen.Catalogue));
        Assert.Equal(1, bread.MaxCharges);
    }

    /// <summary>
    /// A dish as a load leaves it: its charges kept, its full value rebuilt from the Dish record (1).
    /// </summary>
    static ItemInstance Loaded(Rig rig)
    {
        var dish = Dishes.Make(rig.World, rig.BreadOnly, rig.Kitchen.Catalogue)!;
        dish.MaxCharges = 1;
        return dish;
    }

    [Fact]
    public void A_stove_cooks_without_a_serving_table_and_keeps_the_dish()
    {
        var rig = new Rig(table: false);
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);

        var leg = Assert.Single(rig.Plan()!);
        Assert.True(leg.Done(rig.World, -1));

        var larder = rig.World.Machines.Find(rig.Stove.Id)!.Storage!;
        var dish = Assert.Single(larder.Items);
        Assert.Equal(rig.Grid.Key, Dishes.KeyOf(dish));
    }

    [Fact]
    public void A_bill_line_is_cooked_until_the_base_holds_its_keep_ready_count()
    {
        var rig = new Rig(extras: 2);
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);
        rig.Dish(rig.Table, 1);

        Assert.Equal(CookPlan.Cooking, Assert.Single(rig.Plan()!).Bar);

        rig.Dish(rig.Stove, 2);

        Assert.Null(rig.Plan());
        Assert.Equal("Waiting for orders. Every dish on the bill has enough ready", rig.Why());
    }

    [Fact]
    public void A_new_bill_line_is_cooked_only_to_order()
    {
        var rig = new Rig(extras: StoveBills.NewKeep);
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);

        Assert.Equal(0, StoveBills.NewKeep);
        Assert.Null(rig.Plan());
        Assert.Equal("Waiting for orders. The bill's dishes are made only to order", rig.Why());

        rig.Ordered(rig.Grid);

        Assert.Equal(CookPlan.Cooking, Assert.Single(rig.Plan()!).Bar);
    }

    [Fact]
    public void Dishes_kept_ready_come_on_top_of_the_orders_for_them()
    {
        var rig = new Rig();
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);
        rig.Extras(1);
        rig.Dish(rig.Table, 1);
        rig.Ordered(rig.Grid);

        Assert.Equal(CookPlan.Cooking, Assert.Single(rig.Plan()!).Bar);

        rig.Dish(rig.Table, 2);

        Assert.Null(rig.Plan());
    }

    [Fact]
    public void The_cook_works_down_the_bill_to_the_first_dish_short_that_the_base_can_make()
    {
        var rig = new Rig(extras: 1);
        rig.Kitchen.Inputs(rig.World,
        [
            new ToggleBillCommand(rig.Stove.Id, rig.BreadOnly.Key) { Tick = 2 },
            new BillKeepCommand(rig.Stove.Id, rig.BreadOnly.Key, 1) { Tick = 2 },
        ]);
        rig.Stock(rig.Stove, rig.Bread, 1);
        Assert.Equal([rig.Grid.Key, rig.BreadOnly.Key], rig.Kitchen.Bill(rig.Stove.Id).Select(l => l.Key));

        Assert.StartsWith("Cooking ", rig.Why(), StringComparison.Ordinal);
        Assert.EndsWith(rig.Kitchen.View.Find(rig.BreadOnly.Key)!.Name, rig.Why(), StringComparison.Ordinal);

        rig.Stock(rig.Stove, rig.Meat, 1);

        Assert.EndsWith(rig.Kitchen.View.Find(rig.Grid.Key)!.Name, rig.Why(), StringComparison.Ordinal);

        rig.Dish(rig.Table, 1);

        Assert.EndsWith(rig.Kitchen.View.Find(rig.BreadOnly.Key)!.Name, rig.Why(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_bill_keeps_ten_dishes_in_the_order_added_and_counts_within_zero_and_the_most()
    {
        var rig = new Rig();

        rig.Extras(99);
        Assert.Equal(StoveBills.MostKeep, rig.Kitchen.Bill(rig.Stove.Id)[0].Keep);
        rig.Extras(-3);
        Assert.Equal(0, rig.Kitchen.Bill(rig.Stove.Id)[0].Keep);

        var dishes = Enumerable.Range(1, RecipeGrid.Cells)
            .Select(n => new RecipeGrid([.. Enumerable.Repeat<string?>(rig.Bread, n), .. Enumerable.Repeat<string?>(null, RecipeGrid.Cells - n)]))
            .Append(new RecipeGrid([rig.Meat, null, null, null, null, null, null, null, null]))
            .ToList();
        rig.Kitchen.Inputs(rig.World, [.. dishes.Select(d => new ToggleBillCommand(rig.Stove.Id, d.Key) { Tick = 3 })]);

        Assert.Equal([rig.Grid.Key, .. dishes.Take(StoveBills.MostLines - 1).Select(d => d.Key)], rig.Kitchen.Bill(rig.Stove.Id).Select(l => l.Key));

        rig.Kitchen.Inputs(rig.World, [new ToggleBillCommand(rig.Stove.Id, rig.Grid.Key) { Tick = 4 }]);

        Assert.Equal(dishes.Take(StoveBills.MostLines - 1).Select(d => d.Key), rig.Kitchen.Bill(rig.Stove.Id).Select(l => l.Key));
    }

    [Fact]
    public void A_full_stove_takes_its_oldest_dish_to_a_serving_table()
    {
        var rig = new Rig();
        var oldest = rig.FillStove();

        var legs = rig.Plan()!.ToList();

        Assert.Equal([Base.FrontOf(rig.Stove, KitchenRecords.StoveFront), Base.FrontOf(rig.Table)], legs.Select(l => l.Point));
        Assert.Equal("Taking a dish from the stove to a serving table", rig.Why());

        Assert.Same(oldest, Dishes.Oldest(rig.World.Machines.Find(rig.Stove.Id)!.Storage!.Items));
    }

    [Fact]
    public void A_full_stove_with_no_serving_table_says_so()
    {
        var rig = new Rig(table: false);
        rig.FillStove();

        Assert.Null(rig.Plan());
        Assert.Equal("The stove is full of dishes and no serving table has room", rig.Why());
    }

    [Fact]
    public void Servers_take_from_serving_tables_first_and_the_oldest_dish_first()
    {
        var rig = new Rig();
        rig.Dish(rig.Stove, 1);
        var newer = rig.Dish(rig.Table, 5);
        var older = rig.Dish(rig.Table, 3);

        var first = Base.DishesOf(rig.World, rig.Table, rig.Grid.Key).First();

        Assert.Equal(rig.Table.Id, first.Site.Id);
        Assert.Same(older, first.Dish);
        Assert.NotSame(newer, first.Dish);
    }

    [Fact]
    public void Servers_take_from_the_stove_when_no_serving_table_holds_the_dish()
    {
        var rig = new Rig(table: false);
        var dish = rig.Dish(rig.Stove, 1);

        var only = Assert.Single(Base.DishesOf(rig.World, rig.Stove, rig.Grid.Key));

        Assert.Equal(rig.Stove.Id, only.Site.Id);
        Assert.Same(dish, only.Dish);
    }

    [Fact]
    public void A_cook_whose_orders_all_have_a_dish_ready_says_it_waits_for_a_server()
    {
        var rig = new Rig(extras: StoveBills.NewKeep);
        rig.Ordered(rig.Grid);
        rig.Dish(rig.Stove, 1);

        Assert.Null(rig.Plan());
        Assert.Equal("Every order has its dish ready. Waiting for a server to take it", rig.Why());
    }

    [Fact]
    public void An_order_the_base_cannot_make_names_what_it_is_short_of_even_off_the_bill()
    {
        var rig = new Rig(recipe: false);
        rig.Ordered(rig.Grid);
        rig.Stock(rig.Store, rig.Bread, 1);

        Assert.Null(rig.Plan());
        Assert.StartsWith("Short of Raw Meat for ", rig.Why(), StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_to_do_without_a_recipe_on_the_stove()
    {
        var rig = new Rig(recipe: false);
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);

        Assert.Null(rig.Plan());
    }

    [Fact]
    public void The_cook_line_says_what_the_cook_does_or_why_it_does_nothing()
    {
        Assert.Equal("No orders and nothing on the stove's bill", new Rig(recipe: false).Why());

        var shortOf = new Rig();
        shortOf.Stock(shortOf.Store, shortOf.Bread, 5);
        Assert.StartsWith("Short of Raw Meat for ", shortOf.Why(), StringComparison.Ordinal);
        Assert.EndsWith(": 0 of 1 in the base's stores", shortOf.Why(), StringComparison.Ordinal);

        var fetching = new Rig();
        fetching.Stock(fetching.Store, fetching.Bread, 5);
        fetching.Stock(fetching.Store, fetching.Meat, 5);
        Assert.StartsWith("Fetching Bread for ", fetching.Why(), StringComparison.Ordinal);

        var cooking = new Rig();
        cooking.Stock(cooking.Stove, cooking.Bread, 1);
        cooking.Stock(cooking.Stove, cooking.Meat, 1);
        Assert.StartsWith("Cooking ", cooking.Why(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_stove_with_no_cook_says_so()
    {
        var rig = new Rig();

        Assert.Equal("No cook. Pick Work as: Cook on the stove", rig.Kitchen.CookJobs.Status(rig.World, rig.Stove));
    }

    [Fact]
    public void A_store_in_another_outpost_is_not_used()
    {
        var rig = new Rig();
        rig.Store.Town = 2;
        rig.Stock(rig.Store, rig.Bread, 5);
        rig.Stock(rig.Store, rig.Meat, 5);

        Assert.Null(rig.Plan());
    }

    [Fact]
    public void A_heat_lamp_table_warms_its_dishes_by_the_hours_between_checks()
    {
        var rig = new Rig(heated: true);
        var dish = rig.Dish(rig.Table, 1);
        rig.Powered(rig.Table, 1);
        var lamps = new HeatLamps();

        rig.World.GameHours = 2;
        lamps.Step(rig.World);
        rig.World.GameHours = 3.5;
        lamps.Step(rig.World);

        Assert.Equal(1.5, Dishes.WarmHours(dish), 6);
        Assert.Equal(rig.Table.Id, Base.DishesOf(rig.World, rig.Stove, rig.Grid.Key).First().Site.Id);
    }

    [Fact]
    public void A_heat_lamp_warms_by_its_power_share_and_not_at_all_without_power()
    {
        var rig = new Rig(heated: true);
        var dish = rig.Dish(rig.Table, 1);
        var lamps = new HeatLamps();
        lamps.Step(rig.World);

        rig.World.GameHours += 2;
        lamps.Step(rig.World);
        Assert.Equal(0, Dishes.WarmHours(dish));

        rig.Powered(rig.Table, 0.5f);
        rig.World.GameHours += 2;
        lamps.Step(rig.World);
        Assert.Equal(1, Dishes.WarmHours(dish), 6);
    }

    [Fact]
    public void A_plain_serving_table_warms_nothing()
    {
        var rig = new Rig();
        var dish = rig.Dish(rig.Table, 1);
        rig.Powered(rig.Table, 1);
        var lamps = new HeatLamps();

        lamps.Step(rig.World);
        rig.World.GameHours += 2;
        lamps.Step(rig.World);

        Assert.Equal(0, Dishes.WarmHours(dish));
    }

    /// <summary>
    /// A world on the installed game with a stove (set to bread beside raw meat), a store and a serving table in outpost 1.
    /// </summary>
    sealed class Rig
    {
        public readonly World World;
        public readonly PancakesSystem Kitchen;
        public readonly ProductionSystem Production;
        public readonly BuildSite Stove, Store, Table;
        public readonly string Bread, Meat;

        public Rig(bool table = true, bool recipe = true, bool heated = false, int extras = 1)
        {
            var game = Installed.Game();
            var constants = GameConstants.FromDatabase(game);
            Production = new ProductionSystem(game, constants, BodyOptions.Default, new ItemFactory(game, constants), null);
            World = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0), [Production]);

            var catalogue = IngredientCatalogue.From(game);
            Bread = catalogue.All.First(i => i.Name == "Bread").Id;
            Meat = catalogue.All.First(i => i.Name == "Raw Meat").Id;
            Kitchen = new PancakesSystem(catalogue);

            Stove = Site("stove", Ids.Stove, new Vector3(0, 0, 0));
            Store = Site("store", StoreRecord(game), new Vector3(200, 0, 0));
            Table = Site("table", table ? heated ? Ids.HeatedServingTable : Ids.ServingTable : StoreRecord(game), new Vector3(0, 0, 200));

            Grid = new RecipeGrid([Bread, Meat, null, null, null, null, null, null, null]);
            SimCommand[] setUp = [new ToggleBillCommand(Stove.Id, Grid.Key) { Tick = 1 }, new BillKeepCommand(Stove.Id, Grid.Key, extras) { Tick = 1 }];
            Kitchen.Inputs(World, recipe ? setUp : []);
        }

        /// <summary>
        /// The stove's recipe: bread beside raw meat.
        /// </summary>
        public RecipeGrid Grid { get; }

        /// <summary>
        /// A dish of the stove's recipe cooked at <paramref name="hour"/>, put in a piece's storage.
        /// </summary>
        public ItemInstance Dish(BuildSite site, double hour)
        {
            var dish = Dishes.Make(World, Grid, Kitchen.Catalogue)!;
            Dishes.Stamp(dish, hour);
            Assert.True(World.Machines.Find(site.Id)!.Storage!.Add(dish));
            return dish;
        }

        /// <summary>
        /// Gives a piece's machine power at <paramref name="share"/> of its draw, as the game's power frame would.
        /// </summary>
        public void Powered(BuildSite site, float share)
        {
            var machine = World.Machines.Find(site.Id)!;
            machine.HasPower = true;
            machine.Power = share;
        }

        /// <summary>
        /// Fills the stove with dishes of another recipe (bread alone, as orders' dishes pile up), each cooked an hour after the last; the first
        /// (oldest).
        /// </summary>
        public ItemInstance FillStove()
        {
            var larder = World.Machines.Find(Stove.Id)!.Storage!;
            ItemInstance? first = null;
            for (int hour = 1; ; hour++)
            {
                var dish = Dishes.Make(World, BreadOnly, Kitchen.Catalogue)!;
                Dishes.Stamp(dish, hour);
                if (!larder.Add(dish)) return first!;

                first ??= dish;
            }
        }

        /// <summary>
        /// A guest's order of a recipe (no group needed to be wanted).
        /// </summary>
        public void Ordered(RecipeGrid grid)
        {
            var guest = new Guest { Who = new LastingId(7), Party = "p", Place = 0, Phase = GuestPhase.Ordered, Order = grid.Key, OrderedAt = 1 };
            Kitchen.Guests.Restore(guest);
        }

        /// <summary>
        /// Sets how many of the stove's recipe (its bill's first line) the cook keeps ready.
        /// </summary>
        public void Extras(int extras) => Kitchen.Inputs(World, [new BillKeepCommand(Stove.Id, Grid.Key, extras) { Tick = 2 }]);

        /// <summary>
        /// A recipe of bread alone.
        /// </summary>
        public RecipeGrid BreadOnly => new([Bread, null, null, null, null, null, null, null, null]);

        /// <summary>
        /// The cook's plan at the stove (no cook spawned: nothing carried).
        /// </summary>
        public Queue<Leg>? Plan() => new CookPlan(Kitchen).Plan(World, -1, Stove);

        /// <summary>
        /// The stove's Cook line for a cook carrying nothing.
        /// </summary>
        public string Why() => new CookPlan(Kitchen).Decide(World, -1, Stove).Why;

        /// <summary>
        /// Puts units of an item in a piece's storage.
        /// </summary>
        public void Stock(BuildSite site, string record, int units)
        {
            var store = World.Machines.Find(site.Id)!.Storage!;
            for (int i = 0; i < units; i++) Assert.True(store.Add(Production.Items.Create(record)!));
        }

        /// <summary>
        /// A built piece in outpost 1, with its machine.
        /// </summary>
        BuildSite Site(string id, string record, Vector3 at)
        {
            var site = new BuildSite { Id = id, Record = record, Materials = [], Position = at, Complete = true, Town = 1 };
            World.Buildings.Add(site);
            Assert.NotNull(Production.Ensure(World, site));
            return site;
        }

        /// <summary>
        /// The game's first general store (any item).
        /// </summary>
        string StoreRecord(GameDatabase game) =>
            game.OfType(Meitou.Data.Fcs.FcsRecordType.Building)
                .First(r => Production.Data(r.StringId) is { IsStorage: true, Function: MachineData.GeneralStorageFunction, StorageWidth: >= 8, StorageHeight: >= 8 })
                .StringId;
    }
}
