using System.Buffers.Binary;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.World;
using Meitou.Data.Fcs;
using Meitou.Simulation.Items;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The records the data phase adds, applied to the installed game's data as a last .mod file would be: every link lands and the pieces are
/// what docs/house-of-pancakes.md "Records" says. Skipped without a game install.
/// </summary>
public sealed class RecordTests
{
    [Fact]
    public void Every_link_names_a_record_the_game_has()
    {
        var game = Game();

        var broken = PancakesData.Records(game)
            .SelectMany(r => r.References.SelectMany(l => l.Value.Select(link => (r.Name, l.Key, link.TargetStringId))))
            .Where(link => game.Find(link.TargetStringId) is null)
            .Select(link => $"{link.Name}.{link.Key} -> {link.TargetStringId}");

        Assert.Empty(broken);
    }

    [Fact]
    public void The_dish_is_food_made_by_no_game_recipe()
    {
        var dish = Game().Find(Ids.Dish)!;

        Assert.Equal(3, dish.Ints["item function"]);
        Assert.Equal(1, dish.Ints["stackable"]);
        Assert.Empty(dish.GetReferences("ingredients"));
    }

    [Fact]
    public void Every_dish_kind_is_a_dish_with_its_own_icon_in_the_mods_items_folder()
    {
        var game = Game();

        foreach (var kind in DishKinds.All)
        {
            var dish = game.Find(kind.Record)!;
            string file = $"houseofpancakes-dish-{kind.Icon}.png";

            Assert.Equal("Dish", dish.Name);
            Assert.Equal(3, dish.Ints["item function"]);
            Assert.Equal($@".\mods\{KitchenRecords.ModFolder}\items\icons\{file}", dish.Filenames["icon"]);
            Assert.False(dish.Bools["auto icon image"]);
            Assert.Equal((dish.Ints["inventory footprint width"] * 50, dish.Ints["inventory footprint height"] * 50), PngSize(Icon(file)));
        }
    }

    [Fact]
    public void The_dish_kinds_are_no_ingredients_but_the_first_dish_record_stays_one()
    {
        var catalogue = IngredientCatalogue.From(Game());

        Assert.NotNull(catalogue.Find(Ids.Dish));
        Assert.All(DishKinds.All.Skip(1), kind => Assert.Null(catalogue.Find(kind.Record)));
    }

    [Fact]
    public void The_serving_table_is_an_eight_by_eight_store_no_hauler_fills()
    {
        var game = Game();
        var table = game.Find(Ids.ServingTable)!;

        Assert.True(table.Bools["has inventory"]);
        Assert.Equal((int)FcsRecordType.Building, table.Ints["itemtype limit"]);
        Assert.Empty(table.GetReferences("limit inventory"));
        Assert.Equal((8, 8), MachineData.StorageGrid(game, table));
    }

    [Fact]
    public void The_stove_holds_nine_of_the_largest_ingredient_and_stacks_ingredients_five_high()
    {
        var game = Game();
        var stove = game.Find(Ids.Stove)!;

        var wheatstraw = game.Find("1913-gamedata.base")!;
        var grid = new Inventory(15, 15) { StackBonusMult = stove.Floats["stackable bonus mult"] };

        Assert.Equal((5, 5), (wheatstraw.GetInt("inventory footprint width"), wheatstraw.GetInt("inventory footprint height")));
        Assert.Equal((15, 15), MachineData.StorageGrid(game, stove));
        Assert.Equal(KitchenRecords.StoveStack, stove.Floats["stackable bonus mult"]);
        Assert.Equal(5, grid.LimitOf(new ItemInstance { Record = wheatstraw.StringId }));
    }

    [Fact]
    public void The_stove_is_a_store_no_hauler_fills()
    {
        var stove = Game().Find(Ids.Stove)!;

        Assert.Equal((int)FcsRecordType.Building, stove.Ints["itemtype limit"]);
        Assert.Empty(stove.GetReferences("produces"));
    }

    [Theory]
    [InlineData(Ids.Stove)]
    [InlineData(Ids.ServingTable)]
    [InlineData(Ids.HeatedServingTable)]
    [InlineData(Ids.WelcomeStand)]
    [InlineData(Ids.Table2)]
    [InlineData(Ids.Table4)]
    [InlineData(Ids.Table6)]
    public void The_pieces_are_in_the_restaurant_build_menu(string id)
    {
        var piece = Game().Find(id)!;

        Assert.Equal("RESTAURANT", piece.Strings["building category"]);
        Assert.True(piece.Bools["creates player town"]);
    }

    [Fact]
    public void Culinary_arts_unlocks_the_restaurant_pieces_for_three_books_and_five_hours()
    {
        var research = Game().Find(Ids.CulinaryResearch)!;

        Assert.Equal(1, research.Ints["level"]);
        Assert.Equal(5, research.Ints["time"]);
        Assert.Equal([("16855-nodes_otto1.mod", 3)], research.GetReferences("cost").Select(l => (l.TargetStringId, l.Values.Value0)));
        string[] pieces = [Ids.Stove, Ids.ServingTable, Ids.WelcomeStand, Ids.Table2, Ids.Table4, Ids.Table6, Ids.Stool, Ids.SittingBox, Ids.Bench];
        Assert.Equal(pieces, research.GetReferences("enable buildings").Select(l => l.TargetStringId));
    }

    [Fact]
    public void Mixology_follows_culinary_arts_for_three_books_and_four_hours()
    {
        var research = Game().Find(Ids.MixologyResearch)!;

        Assert.Equal(4, research.Ints["time"]);
        Assert.Equal([("16855-nodes_otto1.mod", 3)], research.GetReferences("cost").Select(l => (l.TargetStringId, l.Values.Value0)));
        Assert.Equal([Ids.CulinaryResearch], research.GetReferences("requirements").Select(l => l.TargetStringId));
    }

    [Fact]
    public void Heat_lamps_follow_culinary_arts_for_one_book_and_four_hours()
    {
        var research = Game().Find(Ids.HeatLampResearch)!;

        Assert.Equal(1, research.Ints["level"]);
        Assert.Equal(4, research.Ints["time"]);
        Assert.Equal([("16855-nodes_otto1.mod", 1)], research.GetReferences("cost").Select(l => (l.TargetStringId, l.Values.Value0)));
        Assert.Equal([Ids.CulinaryResearch], research.GetReferences("requirements").Select(l => l.TargetStringId));
        Assert.Equal([Ids.HeatedServingTable], research.GetReferences("enable buildings").Select(l => l.TargetStringId));
    }

    [Fact]
    public void The_serving_table_upgrades_to_a_heat_lamp_table_that_adds_the_lamps_goods()
    {
        var game = Game();
        var table = game.Find(Ids.ServingTable)!;
        var heated = game.Find(Ids.HeatedServingTable)!;

        Assert.Equal([Ids.HeatedServingTable], table.GetReferences("upgrades to").Select(l => l.TargetStringId));
        Assert.Empty(heated.GetReferences("upgrades to"));
        Assert.Equal(table.Ints.GetValueOrDefault("build materials"), heated.Ints.GetValueOrDefault("build materials"));

        var added = heated.GetReferences("construction").Select(l => (l.TargetStringId, l.Values.Value0))
            .Except(table.GetReferences("construction").Select(l => (l.TargetStringId, l.Values.Value0)));
        Assert.Equal([("42164-gamedata.base", 1), ("42159-gamedata.base", 1), ("42160-gamedata.base", 2)], added);
        Assert.Equal((8, 8), MachineData.StorageGrid(game, heated));
        Assert.Equal((int)FcsRecordType.Building, heated.Ints["itemtype limit"]);
        Assert.Equal(-5, heated.Ints["power output"]);
        Assert.Equal(0, table.Ints.GetValueOrDefault("power output"));
    }

    [Theory]
    [InlineData(Ids.Table2, 2)]
    [InlineData(Ids.Table4, 4)]
    [InlineData(Ids.Table6, 6)]
    public void The_dining_tables_seat_two_four_and_six_and_hold_nothing(string id, int seats)
    {
        var table = Game().Find(id)!;

        Assert.False(table.Bools["has inventory"]);
        Assert.Equal(seats, Guests.Seating.SeatsOf(id));
    }

    [Fact]
    public void Every_race_and_the_player_faction_list_the_guest_goal()
    {
        var game = Game();
        var goal = game.Find(Ids.GuestGoal)!;
        var owners = game.OfType(FcsRecordType.Race).Append(game.Find("204-gamedata.base")!);

        Assert.Equal(Ids.GuestGoalType, goal.Ints["enum"]);
        Assert.All(owners, owner => Assert.Contains(Ids.GuestGoal, owner.GetReferences("AI Goals").Select(l => l.TargetStringId)));
    }

    [Fact]
    public void Only_the_player_faction_lists_the_squad_meal_goal_beside_the_guest_goal()
    {
        var game = Game();
        var goal = game.Find(Ids.MealGoal)!;
        var player = game.Find("204-gamedata.base")!.GetReferences("AI Goals").Select(l => l.TargetStringId).ToList();

        Assert.Equal(Ids.MealGoalType, goal.Ints["enum"]);
        Assert.Contains(Ids.MealGoal, player);
        Assert.Contains(Ids.GuestGoal, player);
        Assert.All(game.OfType(FcsRecordType.Race), race =>
            Assert.DoesNotContain(Ids.MealGoal, race.GetReferences("AI Goals").Select(l => l.TargetStringId)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void Each_guest_template_comes_exactly_as_large_as_its_size(int size)
    {
        var game = Game();

        for (int kind = 0; kind < Guests.GuestKinds.All.Count; kind++)
        {
            var template = game.Find(GuestRecords.Template(kind, size))!;
            Assert.True(template.Bools["dont multiply"]);
            Assert.Equal(size - 1, Assert.Single(template.GetReferences("squad")).Values.Value0);
            Assert.Single(template.GetReferences("leader"));
        }
    }

    [Theory]
    [InlineData(Ids.Table2)]
    [InlineData(Ids.Table4)]
    [InlineData(Ids.Table6)]
    public void A_dining_table_is_a_game_table_so_stools_face_it(string table)
    {
        var record = Game().Find(table)!;

        Assert.Equal([DiningRecords.TableFunction], Targets(record, "functionality"));
        Assert.Equal(16, Game().Find(DiningRecords.TableFunction)!.Ints["function"]);
    }

    [Theory]
    [InlineData(Ids.Stool, "3468-otto.mod")]
    [InlineData(Ids.SittingBox, "16858-nodes_otto1.mod")]
    [InlineData(Ids.Bench, "3461-otto.mod")]
    public void A_restaurant_seat_is_the_games_seat_with_its_look_cost_and_chair_in_the_restaurant_menu(string seat, string game)
    {
        var record = Game().Find(seat)!;
        var original = Game().Find(game)!;

        Assert.Equal(RecordKit.BuildCategory, record.Strings["building category"]);
        Assert.Equal(Targets(original, "functionality"), Targets(record, "functionality"));
        Assert.Equal(Targets(original, "construction"), Targets(record, "construction"));
        Assert.Equal(original.GetPath("mesh"), record.GetPath("mesh"));
    }

    [Theory]
    [InlineData(Ids.WelcomeStand, Ids.WelcomeStandLook, "3469-otto.mod")]
    [InlineData(Ids.Stove, Ids.StoveLook, "1944-gamedata.base")]
    [InlineData(Ids.Table2, Ids.Table2Look, "3471-otto.mod")]
    public void A_piece_takes_its_own_model_at_its_stand_ins_cost_when_the_model_is_deployed(string piece, string look, string standIn)
    {
        Assert.SkipWhen(GameInstall.Locate() is null, "No game install (KENSHI_PATH).");
        var game = GameDatabase.Load(LoadOrder.BaseGame(GameInstall.Locate()!), WithLooks);

        var record = game.Find(piece)!;
        var cost = game.Find(standIn)!;
        Assert.Equal(Targets(game.Find(OwnModel)!, "parts"), Targets(record, "parts"));
        Assert.Equal(Targets(cost, "construction"), Targets(record, "construction"));
        Assert.Equal(cost.Ints["build materials"], record.Ints["build materials"]);
        Assert.NotNull(game.Find(look));
    }

    [Theory]
    [InlineData(Ids.WelcomeStand, "3469-otto.mod")]
    [InlineData(Ids.Stove, "1944-gamedata.base")]
    [InlineData(Ids.Table2, "3471-otto.mod")]
    public void Without_its_own_model_a_piece_looks_like_its_stand_in(string piece, string standIn)
    {
        var game = Game();

        Assert.Equal(Targets(game.Find(standIn)!, "parts"), Targets(game.Find(piece)!, "parts"));
    }

    [Fact]
    public void The_stove_on_its_own_model_is_worked_from_three_use_nodes_along_its_front()
    {
        Assert.SkipWhen(GameInstall.Locate() is null, "No game install (KENSHI_PATH).");
        var game = GameDatabase.Load(LoadOrder.BaseGame(GameInstall.Locate()!), WithLooks);

        var nodes = game.Find(Ids.Stove)!.Instances.Values.Where(i => i.Target == RecordKit.UseNode).ToList();

        Assert.Equal(3, nodes.Count);
        Assert.All(nodes, n => Assert.Equal(KitchenRecords.StoveFront, n.Position.Z));
        Assert.Equal([-7.2f, 0f, 7.2f], nodes.Select(n => n.Position.X).Order());
        var node = game.Find(RecordKit.UseNode)!;
        Assert.True(node.GetBool("is node"));
        Assert.Equal(4, node.GetInt("node type"));
    }

    [Fact]
    public void The_welcome_stand_on_its_own_model_has_one_use_node_beside_its_front_facing_out()
    {
        Assert.SkipWhen(GameInstall.Locate() is null, "No game install (KENSHI_PATH).");
        var game = GameDatabase.Load(LoadOrder.BaseGame(GameInstall.Locate()!), WithLooks);

        var node = Assert.Single(game.Find(Ids.WelcomeStand)!.Instances.Values, i => i.Target == RecordKit.UseNode);

        Assert.Equal(KitchenRecords.StandSpot, node.Position);
        Assert.Equal(0, TownBuildings.YawOf(node.Rotation) - MathF.PI / 2, 3);
    }

    [Fact]
    public void The_stove_on_its_stand_ins_look_has_no_use_nodes_of_ours()
    {
        Assert.DoesNotContain(Game().Find(Ids.Stove)!.Instances.Values, i => i.Target == RecordKit.UseNode);
    }

    /// <summary>
    /// The game's Table (the 4 seat table's stand-in, which has no model of its own yet), standing in for the imported models.
    /// </summary>
    const string OwnModel = "3472-otto.mod";

    /// <summary>
    /// Adds stand-ins for the model buildings the structure import merges into the deployed mod (copies of the Small Table), then the mod's
    /// records, as the game loads them.
    /// </summary>
    static void WithLooks(GameDatabase game)
    {
        var looks = new FcsFile { Author = "test", Description = "The imported models." };
        looks.Records.Add(RecordKit.Copy(game.Find(OwnModel)!, Ids.WelcomeStandLook, "Welcome Stand model"));
        looks.Records.Add(RecordKit.Copy(game.Find(OwnModel)!, Ids.StoveLook, "Restaurant Stove model"));
        looks.Records.Add(RecordKit.Copy(game.Find(OwnModel)!, Ids.Table2Look, "Dining Table (2 seats) model"));
        for (int k = 0; k < looks.Records.Count; k++) looks.Records[k].Id = k + 1;

        looks.NextId = looks.Records.Count + 1;
        game.Apply(looks, Ids.FileName);
        game.Apply(PancakesData.File(game), Ids.FileName);
    }

    /// <summary>
    /// The string ids a record's list links to.
    /// </summary>
    static IEnumerable<string> Targets(GameRecord record, string list) => record.GetReferences(list).Select(l => l.TargetStringId);

    /// <summary>
    /// The loaded game, or a skip without an install.
    /// </summary>
    static GameDatabase Game() => Installed.Game();

    /// <summary>
    /// A file of the mod's items/icons folder, found walking up from the test's output folder.
    /// </summary>
    static string Icon(string file)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "HouseOfPancakes", "items", "icons", file);
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException(file);
    }

    /// <summary>
    /// A PNG's width and height, from its header.
    /// </summary>
    static (int Width, int Height) PngSize(string path)
    {
        var header = File.ReadAllBytes(path).AsSpan(16, 8);
        return (BinaryPrimitives.ReadInt32BigEndian(header), BinaryPrimitives.ReadInt32BigEndian(header[4..]));
    }
}
