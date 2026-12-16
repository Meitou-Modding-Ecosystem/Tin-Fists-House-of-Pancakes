using HouseOfPancakes.Cooking;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The kitchen system: its commands keep the recipe book and the stoves' bills, publish them for the windows, and survive a save
/// (docs/house-of-pancakes.md "Recipe book", "Cooking grid").
/// </summary>
public sealed class SystemTests
{
    static readonly RecipeGrid Toast = Kitchen.Grid([Kitchen.Bread, Kitchen.Egg, null], Kitchen.Empty, Kitchen.Empty);

    [Fact]
    public void Adding_a_dish_to_a_stoves_bill_names_it_and_publishes_it()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);

        Run(system, new ToggleBillCommand("site-1", Toast.Key) { Tick = 1 });

        Assert.Equal(new BillLine(Toast.Key, StoveBills.NewKeep), Assert.Single(system.Bill("site-1")));
        Assert.Equal(Toast.Key, Assert.Single(system.View.BillOf("site-1")).Key);
        Assert.NotNull(system.View.Find(Toast.Key));
    }

    [Fact]
    public void A_shape_set_off_the_corner_is_kept_slid_to_the_top_left()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        var lower = Kitchen.Grid(Kitchen.Empty, [null, Kitchen.Bread, Kitchen.Egg], Kitchen.Empty);

        Run(system, new ToggleBillCommand("site-1", lower.Key) { Tick = 1 }, new BillKeepCommand("site-1", lower.Key, 3) { Tick = 1 });

        Assert.Equal(new BillLine(Toast.Key, 3), Assert.Single(system.Bill("site-1")));
    }

    [Fact]
    public void Adding_a_dish_again_takes_it_off_and_an_empty_grid_adds_nothing()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        Run(system, new ToggleBillCommand("site-1", new RecipeGrid(new string?[RecipeGrid.Cells]).Key) { Tick = 1 });
        Assert.Empty(system.Bill("site-1"));

        Run(system, new ToggleBillCommand("site-1", Toast.Key) { Tick = 2 });
        Run(system, new ToggleBillCommand("site-1", Toast.Key) { Tick = 3 });

        Assert.Empty(system.Bill("site-1"));
        Assert.Empty(system.View.Bills);
    }

    [Fact]
    public void Renaming_and_starring_show_in_the_view()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);

        Run(system,
            new RenameRecipeCommand(Toast.Key, "  Morning Toast ") { Tick = 1 },
            new FavouriteRecipeCommand(Toast.Key, true) { Tick = 1 });

        var recipe = system.View.Find(Toast.Key)!;
        Assert.Equal("Morning Toast", recipe.Name);
        Assert.True(recipe.Favourite);
    }

    [Fact]
    public void The_book_and_stoves_survive_a_save()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        Run(system,
            new ToggleBillCommand("site-1", Toast.Key) { Tick = 1 },
            new BillKeepCommand("site-1", Toast.Key, 4) { Tick = 1 },
            new RenameRecipeCommand(Toast.Key, "Morning Toast") { Tick = 1 });

        var saved = new MemoryStream();
        system.Write(saved);
        saved.Position = 0;
        var loaded = new PancakesSystem(Kitchen.Catalogue);
        loaded.Read(saved);

        Assert.Equal(new BillLine(Toast.Key, 4), Assert.Single(loaded.Bill("site-1")));
        Assert.Equal("Morning Toast", loaded.View.Find(Toast.Key)!.Name);
    }

    [Fact]
    public void A_stoves_one_recipe_from_an_older_save_becomes_its_bills_only_dish()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(1);
            writer.Write("site-1");
            writer.Write(Kitchen.Grid(Kitchen.Empty, [null, Kitchen.Bread, Kitchen.Egg], Kitchen.Empty).Key);
        }

        stream.Position = 0;
        var bills = new StoveBills();
        using (var reader = new BinaryReader(stream)) bills.ReadSingle(reader);

        Assert.Equal(new BillLine(Toast.Key, StoveBills.NewKeep), Assert.Single(bills.Of("site-1")));
    }

    /// <summary>
    /// Runs the system's input step on an empty world with the given commands.
    /// </summary>
    static void Run(PancakesSystem system, params SimCommand[] commands)
    {
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        system.Inputs(world, commands);
    }
}
