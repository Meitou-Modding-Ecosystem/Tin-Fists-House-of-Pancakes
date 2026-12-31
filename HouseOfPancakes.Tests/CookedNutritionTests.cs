using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Recipes.CookedNutrition;

namespace HouseOfPancakes.Tests;

/// <summary>
/// What an ingredient feeds in a dish (docs/house-of-pancakes.md "Nutrition"), on the game's own recipes and numbers (charges times food quality
/// mult 0.5): food keeps its own, raw meat and crops what the game's cooking makes of them, liquids nothing, the rest the floor.
/// </summary>
public sealed class CookedNutritionTests
{
    static readonly Dictionary<string, Item> Items = new(StringComparer.Ordinal)
    {
        ["meat"] = new(10, Food: false, Liquid: false),
        ["dried meat"] = new(15, Food: true, Liquid: false),
        ["greenfruit"] = new(0, Food: false, Liquid: false),
        ["cooked vegetables"] = new(30, Food: true, Liquid: false),
        ["bread"] = new(30, Food: true, Liquid: false),
        ["strawflour"] = new(0, Food: false, Liquid: false),
        ["wheatstraw"] = new(0, Food: false, Liquid: false),
        ["foodcube"] = new(75, Food: true, Liquid: false),
        ["riceweed"] = new(0, Food: false, Liquid: false),
        ["gohan"] = new(40, Food: true, Liquid: false),
        ["meat gohan"] = new(40, Food: true, Liquid: false),
        ["tobacco"] = new(0, Food: false, Liquid: false),
        ["hemp"] = new(0, Food: false, Liquid: false),
        ["hashish"] = new(0, Food: false, Liquid: false),
        ["water"] = new(0, Food: false, Liquid: true),
        ["rum"] = new(0, Food: false, Liquid: true),
    };

    static readonly Recipe[] Recipes =
    [
        new("dried meat", [("meat", 1)]),
        new("cooked vegetables", [("greenfruit", 8), ("water", 1)]),
        new("bread", [("strawflour", 1), ("water", 0.25f)]),
        new("strawflour", [("wheatstraw", 10)]),
        new("foodcube", [("bread", 1), ("greenfruit", 8)]),
        new("gohan", [("riceweed", 10), ("greenfruit", 8)]),
        new("meat gohan", [("riceweed", 10), ("meat", 4)]),
        new("hashish", [("water", 1), ("hemp", 5)]),
    ];

    static readonly Dictionary<string, float> Values = Of(Items, Recipes);

    [Theory]
    [InlineData("bread", 30)]
    [InlineData("dried meat", 15)]
    [InlineData("foodcube", 75)]
    public void Food_feeds_its_own_nutrition(string id, float value) => Assert.Equal(value, Values[id]);

    [Fact]
    public void Raw_meat_feeds_what_it_does_cooked()
    {
        Assert.Equal(15, Values["meat"]);
    }

    [Theory]
    [InlineData("greenfruit", 45f / 8)]
    [InlineData("strawflour", 30)]
    [InlineData("wheatstraw", 3)]
    [InlineData("riceweed", 40f / 14)]
    public void A_crop_feeds_the_most_any_game_recipe_makes_of_one_unit(string id, float value)
    {
        Assert.Equal(value, Values[id], 3);
    }

    [Theory]
    [InlineData("tobacco")]
    [InlineData("hemp")]
    [InlineData("hashish")]
    public void What_no_recipe_cooks_into_food_feeds_the_floor(string id) => Assert.Equal(Floor, Values[id]);

    [Theory]
    [InlineData("water")]
    [InlineData("rum")]
    public void Liquids_feed_nothing(string id) => Assert.Equal(0, Values[id]);

    [Fact]
    public void Three_meat_and_three_tobacco_feed_three_cooked_meats_and_three_floors()
    {
        Assert.Equal(57, 3 * Values["meat"] + 3 * Values["tobacco"]);
    }
}
