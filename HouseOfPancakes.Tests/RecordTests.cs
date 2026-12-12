using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Fcs;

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
    public void The_serving_table_holds_dishes_only()
    {
        var table = Game().Find(Ids.ServingTable)!;

        Assert.True(table.Bools["has inventory"]);
        Assert.Equal([Ids.Dish], table.GetReferences("limit inventory").Select(l => l.TargetStringId));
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
        string[] pieces = [Ids.Stove, Ids.ServingTable, Ids.WelcomeStand, Ids.Table2, Ids.Table4, Ids.Table6];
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

    [Theory]
    [InlineData(Ids.Table2, 2)]
    [InlineData(Ids.Table4, 4)]
    [InlineData(Ids.Table6, 6)]
    public void The_dining_tables_seat_two_four_and_six_and_hold_nothing(string id, int seats)
    {
        var table = Game().Find(id)!;

        Assert.False(table.Bools["has inventory"]);
        Assert.Empty(table.GetReferences("functionality"));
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

    /// <summary>
    /// The loaded game, or a skip without an install.
    /// </summary>
    static GameDatabase Game() => Installed.Game();
}
