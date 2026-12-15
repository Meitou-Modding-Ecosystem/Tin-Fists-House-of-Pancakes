using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Gameplay;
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
/// stove holds the whole recipe, a guest's order before the stove's recipe, and nothing without a recipe, a serving table or the ingredient
/// anywhere in the base. Skipped without an install.
/// </summary>
public sealed class CookTests
{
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
    public void Nothing_to_do_without_a_serving_table()
    {
        var rig = new Rig(table: false);
        rig.Stock(rig.Stove, rig.Bread, 1);
        rig.Stock(rig.Stove, rig.Meat, 1);

        Assert.Null(rig.Plan());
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
        Assert.Equal("No orders and no recipe set on the stove", new Rig(recipe: false).Why());

        var noTable = new Rig(table: false);
        noTable.Stock(noTable.Stove, noTable.Bread, 1);
        Assert.Equal("No serving table in this base has room", noTable.Why());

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

        public Rig(bool table = true, bool recipe = true)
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
            Table = Site("table", table ? Ids.ServingTable : StoreRecord(game), new Vector3(0, 0, 200));

            var grid = new RecipeGrid([Bread, Meat, null, null, null, null, null, null, null]);
            Kitchen.Inputs(World, recipe ? [new SetStoveRecipeCommand(Stove.Id, grid.Key) { Tick = 1 }] : []);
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
