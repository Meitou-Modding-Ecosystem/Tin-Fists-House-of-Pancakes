using HouseOfPancakes.Cooking;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Trading;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Dishes (docs/house-of-pancakes.md "Dishes"): the recipe on the tag, as filling as their ingredients, priced by their recipe, named in their
/// tooltip, and a cooked recipe enters the book.
/// </summary>
public sealed class DishTests
{
    static readonly RecipeGrid Toast = Kitchen.Grid([Kitchen.Bread, Kitchen.Egg, null], Kitchen.Empty, Kitchen.Empty);

    [Fact]
    public void A_dish_keeps_its_recipe_and_feeds_what_its_ingredients_feed()
    {
        var dish = Dish(Toast);

        Assert.Equal(Toast.Key, Dishes.KeyOf(dish));
        Assert.Equal(DishValue.Nutrition(Toast, Kitchen.Catalogue), dish.Charges);
        Assert.Equal(dish.Charges, dish.MaxCharges);
    }

    [Fact]
    public void Hours_under_a_heat_lamp_age_a_dish_at_half_the_rate()
    {
        var cold = Dish(Toast);
        var warm = Dish(Toast);
        Dishes.Stamp(cold, 10);
        Dishes.Stamp(warm, 10);
        Dishes.Warm(warm, 4);
        Dishes.Warm(warm, 2);

        Assert.Equal(6, Dishes.WarmHours(warm));
        Assert.Equal(13, Dishes.FreshFrom(warm));
        Assert.False(Dishes.IsFresh(cold, 16, 4));
        Assert.True(Dishes.IsFresh(warm, 16, 4));
        Assert.False(Dishes.IsFresh(warm, 17.5, 4));
        Assert.Same(cold, Dishes.Oldest([warm, cold]));
    }

    [Fact]
    public void Only_a_dish_record_has_a_recipe()
    {
        var other = new ItemInstance { Record = "bread" };
        other.SetTag(HouseOfPancakesMod.Id, Toast.Key);

        Assert.Null(Dishes.KeyOf(other));
        Assert.Null(Dishes.KeyOf(new ItemInstance { Record = Ids.Dish }));
    }

    [Fact]
    public void A_dish_is_priced_from_its_recipe_worth()
    {
        var system = new PancakesSystem(Kitchen.Catalogue, dishBase: 100);
        var deal = new TradeDeal(1, Ids.Dish, 1, true, default, -1) { Item = Dish(Toast) };

        long price = system.Price(null!, deal, 50);

        Assert.Equal((long)Math.Round(50.0 * DishValue.Worth(Toast, Kitchen.Catalogue) / 100), price);
    }

    [Fact]
    public void Other_items_keep_their_price()
    {
        var system = new PancakesSystem(Kitchen.Catalogue, dishBase: 100);
        var deal = new TradeDeal(1, "bread", 1, true, default, -1) { Item = new ItemInstance { Record = "bread" } };

        Assert.Equal(50, system.Price(null!, deal, 50));
    }

    [Fact]
    public void A_cooked_recipe_enters_the_book_at_the_next_step()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        system.Inputs(world, []);

        system.Cooked(Toast.Key);
        system.SlowWorld(world);

        Assert.NotNull(system.View.Find(Toast.Key));
    }

    [Fact]
    public void The_tooltip_names_the_recipe()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        system.Inputs(new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0)), [new RenameRecipeCommand(Toast.Key, "Morning Toast") { Tick = 1 }]);
        var dish = Dish(Toast);
        var tip = new DishTooltip(() => system);

        var lines = tip.Lines(new UiItemTooltipContext(Ids.Dish, "Dish", "", 1, 0, 0) { Tags = dish.Tags }).ToList();

        Assert.Contains(lines, l => l.Label == "Recipe" && l.Value == "Morning Toast");
        Assert.Empty(tip.Lines(new UiItemTooltipContext("bread", "Bread", "", 1, 0, 0)));
    }

    /// <summary>
    /// A dish item of a recipe, made without a world.
    /// </summary>
    static ItemInstance Dish(RecipeGrid grid)
    {
        var dish = new ItemInstance { Record = Ids.Dish };
        Dishes.Mark(dish, grid, Kitchen.Catalogue);
        return dish;
    }
}
