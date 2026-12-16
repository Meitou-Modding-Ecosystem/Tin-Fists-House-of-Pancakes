using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The recipe book keeps a recipe's first name for good, the player's own name and favourites, through a save.
/// </summary>
public sealed class RecipeBookTests
{
    static readonly RecipeGrid Taco = Grid([Bread, null, Bread], [Bread, Meat, Bread], [Bread, Bread, Bread]);

    [Fact]
    public void A_recipe_seen_twice_keeps_its_first_name()
    {
        var book = new RecipeBook();

        var first = book.See(Taco, Catalogue, 1);
        var again = book.See(Taco, Catalogue, 99);

        Assert.Same(first, again);
        Assert.Equal(RecipeNamer.Name(Taco, Catalogue, 1), again.Name);
    }

    [Fact]
    public void New_ingredients_leave_named_recipes_alone()
    {
        var book = new RecipeBook();
        string name = book.See(Taco, Catalogue, 1).Name;
        var bigger = new IngredientCatalogue(Catalogue.All.Append(new Ingredient("leaf", "Aaa Leaf", IngredientKind.Filling, false, 1, 1)));

        Assert.Equal(name, book.See(Taco, bigger, 1).Name);
    }

    [Fact]
    public void The_players_name_shows_and_survives_a_save()
    {
        var book = new RecipeBook();
        var entry = book.See(Taco, Catalogue, 1);
        entry.CustomName = "Tin Fist's Pride";
        entry.Favourite = true;
        entry.LastOrdered = 1234;

        var loaded = RoundTrip(book);

        var back = Assert.Single(loaded.Entries);
        Assert.Equal("Tin Fist's Pride", back.Shown);
        Assert.Equal(entry.Name, back.Name);
        Assert.True(back.Favourite);
        Assert.Equal(1234, back.LastOrdered);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Older_books_still_load(byte version)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(version);
            writer.Write(2);
            foreach (string name in new[] { "Old Taco", "Old Toast" })
            {
                writer.Write(name == "Old Taco" ? Taco.Key : "x");
                writer.Write(name);
                writer.Write("");
                writer.Write(true);
                writer.Write(55L);
                if (version == 2) writer.Write(3);
            }
        }

        stream.Position = 0;
        var loaded = new RecipeBook();
        using (var reader = new BinaryReader(stream)) loaded.Read(reader);

        Assert.Equal(["Old Taco", "Old Toast"], loaded.Entries.Select(e => e.Name));
        Assert.All(loaded.Entries, e => Assert.Equal(55, e.LastOrdered));
    }

    [Fact]
    public void An_unseen_grid_shows_its_name_without_keeping_it()
    {
        var book = new RecipeBook();

        Assert.Equal(RecipeNamer.Name(Taco, Catalogue, 1), book.NameOf(Taco, Catalogue, 1));
        Assert.Equal(0, book.Count);
    }

    static RecipeBook RoundTrip(RecipeBook book)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) book.Write(writer);
        stream.Position = 0;
        var loaded = new RecipeBook();
        using var reader = new BinaryReader(stream);
        loaded.Read(reader);
        return loaded;
    }
}
