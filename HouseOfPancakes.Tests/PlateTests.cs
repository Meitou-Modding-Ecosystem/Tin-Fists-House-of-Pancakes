using System.Numerics;
using System.Text.Json;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Dishes on the table (docs/house-of-pancakes.md "Dishes on the table"): while a guest or a squad diner eats, its dish's look stands on the
/// table top in front of it, picked by the dish's shape.
/// </summary>
public sealed class PlateTests
{
    /// <summary>
    /// A bake: starch mixed in, on no whole edge.
    /// </summary>
    static readonly RecipeGrid Bake = Kitchen.Grid([Kitchen.Meat, Kitchen.Bread, Kitchen.Meat], [Kitchen.Bread, Kitchen.Meat, Kitchen.Bread],
        [Kitchen.Meat, Kitchen.Bread, Kitchen.Meat]);

    [Theory]
    [InlineData(DishShape.Bake, Ids.CasseroleLook)]
    [InlineData(DishShape.Salad, Ids.GrilledMeatLook)]
    [InlineData(DishShape.Skewer, Ids.GrilledMeatLook)]
    [InlineData(DishShape.Soup, Ids.RiceBowlLook)]
    [InlineData(DishShape.Toast, Ids.CactusJackLook)]
    [InlineData(DishShape.OddToast, Ids.CactusJackLook)]
    [InlineData(DishShape.Taco, Ids.TacoLook)]
    [InlineData(DishShape.OddTaco, Ids.TacoLook)]
    [InlineData(DishShape.Calzone, Ids.RiceBowlLook)]
    public void A_dish_shape_picks_its_look_and_shapes_without_one_show_the_rice_bowl(DishShape shape, string look) =>
        Assert.Equal(look, Plates.LookOf(shape));

    [Fact]
    public void The_dish_looks_are_the_imported_models_blocks()
    {
        var blocks = JsonDocument.Parse(File.ReadAllText(Structures("ids.json"))).RootElement.GetProperty("blocks");

        Assert.Equal(Ids.CasseroleLook, Look(blocks, "dish-casserole"));
        Assert.Equal(Ids.GrilledMeatLook, Look(blocks, "dish-grilled-meat"));
        Assert.Equal(Ids.RiceBowlLook, Look(blocks, "dish-rice-bowl"));
        Assert.Equal(Ids.CactusJackLook, Look(blocks, "dish-cactus-jack"));
        Assert.Equal(Ids.TacoLook, Look(blocks, "dish-taco"));
    }

    [Fact]
    public void An_eating_guest_has_its_dish_on_the_table_top_facing_it_and_a_waiting_guest_none()
    {
        var rig = new DiningRig();
        var table = rig.Site("table", Ids.Table4, new Vector3(0, 0, 200));
        var party = rig.Seated(2, table);
        var (eating, waiting) = (rig.Members(party)[0], rig.Members(party)[1]);
        DiningRig.Order(eating, Bake.Key, 10);
        DiningRig.Order(waiting, Bake.Key, 10);
        eating.Phase = GuestPhase.Eating;
        Put(rig.World, eating.Who, new Vector3(0, 0, 190));

        var plate = Assert.Single(Plates.Of(rig.World, rig.Dining, new Meals(rig.Dining, k => k), Kitchen.Catalogue));

        Assert.Equal(DishShape.Bake, DishShapes.Of(Bake, Kitchen.Catalogue));
        Assert.Equal((Ids.CasseroleLook, $"plate.{eating.Who.Value}"), (plate.Look, plate.Key));
        float reach = Seating.Unmeasured - Seating.Clearance - Plates.Inset;
        AssertNear(new Vector3(0, Plates.Tops[Ids.Table4], 200 - reach), plate.Transform.Translation);
        AssertNear(-Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, plate.Transform));
    }

    [Fact]
    public void A_seated_squad_diner_has_its_own_dish_on_the_table_and_none_before_it_sits()
    {
        var rig = new DiningRig();
        var table = rig.Site("table", Ids.Table2, new Vector3(0, 0, 200));
        var meals = new Meals(rig.Dining, k => k);
        rig.Dining.Meals = meals;
        var who = rig.Spawn(new Vector3(30, 0, 200));
        var cold = rig.World.Characters.Cold(who.Slot)!;
        cold.Inventory = new Inventory();
        cold.Medical = new MedicalState([]) { Hunger = 1 };
        Assert.True(cold.Inventory.Add(DiningRig.Dish(Bake, 10)));
        meals.Ask(rig.World, table.Id, [who]);
        var diner = meals.Diners.Single();

        Assert.Empty(Plates.Of(rig.World, rig.Dining, meals, Kitchen.Catalogue));

        (diner.Sitting, diner.EatenAt) = (true, rig.World.Tick + 100);
        var plate = Assert.Single(Plates.Of(rig.World, rig.Dining, meals, Kitchen.Catalogue));

        Assert.Equal(Ids.CasseroleLook, plate.Look);
        AssertNear(new Vector3(Seating.Unmeasured - Seating.Clearance - Plates.Inset, Plates.Tops[Ids.Table2], 200), plate.Transform.Translation);
        AssertNear(Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitZ, plate.Transform));
    }

    [Fact]
    public void A_dish_stands_the_inset_in_from_the_edge_the_game_measures()
    {
        var table = new BuildSite { Id = "t", Record = Ids.Table6, Materials = [], Position = new Vector3(100, 5, 100) };
        Func<BuildSite, Vector2, float?> round = (site, at) => Math.Max(Vector2.Distance(at, new Vector2(site.Position.X, site.Position.Z)) - 8, 0);

        var at = Plates.Place(table, new Vector3(100, 5, 130), round).Translation;

        Assert.InRange(at.Z - 100, 8 - Plates.Inset - 0.5f, 8 - Plates.Inset + 0.5f);
        Assert.Equal((100f, 5 + Plates.Tops[Ids.Table6]), (at.X, at.Y));
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1000 + PlateDrawing.Stale, true)]
    [InlineData(1001 + PlateDrawing.Stale, false)]
    [InlineData(999, false)]
    public void Plates_are_drawn_only_in_the_world_that_made_them(long tick, bool drawn) =>
        Assert.Equal(drawn, PlateDrawing.Current(KitchenView.Empty with { Tick = 1000 }, tick));

    /// <summary>
    /// Stands a character at a point.
    /// </summary>
    static void Put(World world, LastingId who, Vector3 at)
    {
        Assert.True(world.Characters.TryResolveNext(world.LastingIds.Find(who), out int slot));
        world.Characters.Next[slot].Position = at;
    }

    /// <summary>
    /// The look building id of an imported model's block.
    /// </summary>
    static string Look(JsonElement blocks, string model) => $"{900000 + 100 * blocks.GetProperty(model).GetInt32()}-{Ids.FileName}";

    /// <summary>
    /// A file of the mod's Structures folder, found walking up from the test's output folder.
    /// </summary>
    static string Structures(string file)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "HouseOfPancakes", "Structures", file);
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException(file);
    }

    static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 0.01f, $"Expected {expected}, got {actual}.");
}
