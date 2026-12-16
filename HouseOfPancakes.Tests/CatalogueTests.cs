using HouseOfPancakes.Recipes;
using C = HouseOfPancakes.Recipes.IngredientCatalogue;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Which items go into the grid and what they count as (docs/house-of-pancakes.md "Ingredients").
/// </summary>
public sealed class CatalogueTests
{
    static C.Candidate Item(string name, int function = 0, int sound = 0, string description = "", bool crop = false, bool madeFrom = false) =>
        new(name, function, sound, description, crop, madeFrom);

    [Fact]
    public void Food_drugs_raw_meat_eggs_crops_and_cooking_ingredients_go_in()
    {
        Assert.True(C.Includes(Item("Bread", C.FoodFunction)));
        Assert.True(C.Includes(Item("Hashish", C.NarcoticFunction)));
        Assert.True(C.Includes(Item("Raw Meat", C.RawMeatFunction)));
        Assert.True(C.Includes(Item("Spider Eggs")));
        Assert.True(C.Includes(Item("Greenfruit", crop: true)));
        Assert.True(C.Includes(Item("Strawflour", madeFrom: true)));
        Assert.True(C.Includes(Item("Water")));
        Assert.False(C.Includes(Item("Eggplant Statue")));
        Assert.False(C.Includes(Item("Iron Plates")));
    }

    [Fact]
    public void Bottled_narcotics_are_alcohol_and_hashish_is_not()
    {
        Assert.True(C.IsAlcohol(Item("Sake", C.NarcoticFunction, C.BottleSound)));
        Assert.True(C.IsAlcohol(Item("Blood Rum", C.NarcoticFunction)));
        Assert.False(C.IsAlcohol(Item("Hashish", C.NarcoticFunction, 8, "A narcotic product")));
    }

    [Fact]
    public void Water_and_alcohol_are_liquids_bread_is_starch_riceweed_is_not()
    {
        Assert.Equal(IngredientKind.Liquid, C.KindOf(Item("Water")));
        Assert.Equal(IngredientKind.Liquid, C.KindOf(Item("Grog", C.NarcoticFunction, C.BottleSound)));
        Assert.Equal(IngredientKind.Starch, C.KindOf(Item("Bread", C.FoodFunction)));
        Assert.Equal(IngredientKind.Starch, C.KindOf(Item("Foodcube", C.FoodFunction)));
        Assert.Equal(IngredientKind.Filling, C.KindOf(Item("Riceweed", crop: true)));
        Assert.Equal(IngredientKind.Filling, C.KindOf(Item("Raw Meat", C.RawMeatFunction)));
    }
}
