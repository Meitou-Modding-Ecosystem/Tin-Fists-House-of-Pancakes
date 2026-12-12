using HouseOfPancakes.Records;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The records the data phase adds, applied to the installed game's data as a last .mod file would be: every link lands and the pieces are
/// what docs/house-of-pancakes.md "Records" says. Skipped without a game install.
/// </summary>
public sealed class RecordTests
{
    /// <summary>
    /// The base game with the mod's records applied, loaded once for the class.
    /// </summary>
    static readonly Lazy<GameDatabase?> LoadedGame = new(Load);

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
    public void The_pieces_are_in_the_restaurant_build_menu(string id)
    {
        var piece = Game().Find(id)!;

        Assert.Equal("RESTAURANT", piece.Strings["building category"]);
        Assert.True(piece.Bools["creates player town"]);
    }

    [Fact]
    public void Culinary_arts_unlocks_the_stove_and_serving_table_for_three_books_and_five_hours()
    {
        var research = Game().Find(Ids.CulinaryResearch)!;

        Assert.Equal(1, research.Ints["level"]);
        Assert.Equal(5, research.Ints["time"]);
        Assert.Equal([("16855-nodes_otto1.mod", 3)], research.GetReferences("cost").Select(l => (l.TargetStringId, l.Values.Value0)));
        Assert.Equal([Ids.Stove, Ids.ServingTable], research.GetReferences("enable buildings").Select(l => l.TargetStringId));
    }

    [Fact]
    public void Mixology_follows_culinary_arts_for_three_books_and_four_hours()
    {
        var research = Game().Find(Ids.MixologyResearch)!;

        Assert.Equal(4, research.Ints["time"]);
        Assert.Equal([("16855-nodes_otto1.mod", 3)], research.GetReferences("cost").Select(l => (l.TargetStringId, l.Values.Value0)));
        Assert.Equal([Ids.CulinaryResearch], research.GetReferences("requirements").Select(l => l.TargetStringId));
    }

    /// <summary>
    /// The loaded game, or a skip without an install.
    /// </summary>
    static GameDatabase Game()
    {
        Assert.SkipWhen(LoadedGame.Value is null, "No game install (KENSHI_PATH).");
        return LoadedGame.Value!;
    }

    /// <summary>
    /// Loads the base game and applies the mod's records as its .mod file; null without an install.
    /// </summary>
    static GameDatabase? Load()
    {
        if (GameInstall.Locate() is not { } install) return null;

        return GameDatabase.Load(LoadOrder.BaseGame(install), game => game.Apply(PancakesData.File(game), Ids.FileName));
    }
}
