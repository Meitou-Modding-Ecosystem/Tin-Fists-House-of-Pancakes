using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The Serving Menu (docs/house-of-pancakes.md "Welcome stand"): approved ingredients, at most six dishes, opening hours, saved with the book.
/// </summary>
public sealed class ServingMenuTests
{
    [Fact]
    public void The_menu_holds_at_most_six_dishes()
    {
        var menu = new ServingMenu();
        for (int k = 0; k < ServingMenu.MaxDishes; k++) Assert.True(menu.Offer($"dish{k}", true));

        Assert.False(menu.Offer("one too many", true));
        Assert.True(menu.Offer("dish0", false));
        Assert.True(menu.Offer("one too many", true));
        Assert.Equal(ServingMenu.MaxDishes, menu.Dishes.Count);
    }

    [Theory]
    [InlineData(0, 24, 3.5, true)]
    [InlineData(8, 20, 7.9, false)]
    [InlineData(8, 20, 8, true)]
    [InlineData(8, 20, 20, false)]
    [InlineData(20, 4, 23, true)]
    [InlineData(20, 4, 2, true)]
    [InlineData(20, 4, 12, false)]
    [InlineData(8, 20, 32, true)]
    public void Opening_hours_wrap_round_midnight(int opens, int closes, double hour, bool open)
    {
        var menu = new ServingMenu();
        menu.SetHours(opens, closes);

        Assert.Equal(open, menu.IsOpen(hour));
    }

    [Fact]
    public void The_menu_comes_through_the_system_and_survives_a_save()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        var toast = Kitchen.Grid([Kitchen.Bread, Kitchen.Egg, null], Kitchen.Empty, Kitchen.Empty);
        system.Inputs(NewWorld(),
        [
            new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 1 },
            new OfferDishCommand(toast.Key, true) { Tick = 1 },
            new OpeningHoursCommand(8, 20) { Tick = 1 },
            new LargestGroupCommand(4) { Tick = 1 },
        ]);

        var saved = new MemoryStream();
        system.Write(saved);
        saved.Position = 0;
        var loaded = new PancakesSystem(Kitchen.Catalogue);
        loaded.Read(saved);

        var menu = loaded.View.Menu;
        Assert.Equal([Kitchen.Bread], menu.Approved);
        Assert.Equal([toast.Key], menu.Dishes);
        Assert.Equal((8, 20), (menu.OpensAt, menu.ClosesAt));
        Assert.Equal(4, menu.LargestGroup);
        Assert.NotNull(loaded.View.Find(toast.Key));
    }

    [Fact]
    public void The_stove_lists_every_ingredient_until_some_are_approved()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        system.Inputs(NewWorld(), []);
        Assert.Equal(Kitchen.Catalogue.All.Count, system.Approved().Count());

        system.Inputs(NewWorld(), [new ApproveIngredientCommand(Kitchen.Meat, true) { Tick = 1 }]);
        Assert.Equal([Kitchen.Meat], system.Approved().Select(i => i.Id));
    }

    [Fact]
    public void A_save_from_before_the_menu_loads_with_an_empty_menu()
    {
        var saved = new MemoryStream();
        using (var writer = new BinaryWriter(saved, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((byte)1);
            new RecipeBook().Write(writer);
            writer.Write(0);
        }

        saved.Position = 0;
        var loaded = new PancakesSystem(Kitchen.Catalogue);
        loaded.Read(saved);

        Assert.Empty(loaded.View.Menu.Dishes);
    }

    [Fact]
    public void A_save_from_before_the_group_limit_lets_in_the_largest_groups()
    {
        var saved = new MemoryStream();
        using (var writer = new BinaryWriter(saved, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((byte)2);
            new RecipeBook().Write(writer);
            writer.Write(0);
            writer.Write(0);
            writer.Write((byte)8);
            writer.Write((byte)20);
            writer.Write(0);
        }

        saved.Position = 0;
        var loaded = new PancakesSystem(Kitchen.Catalogue);
        loaded.Read(saved);

        Assert.Equal((8, 20, ServingMenu.MostGuests), (loaded.View.Menu.OpensAt, loaded.View.Menu.ClosesAt, loaded.View.Menu.LargestGroup));
        Assert.Empty(loaded.Guests.Parties);
    }

    static World NewWorld() => new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
}
