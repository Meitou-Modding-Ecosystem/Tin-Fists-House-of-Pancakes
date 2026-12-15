using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// A dish's tooltip lines (docs/house-of-pancakes.md "Dishes"): its recipe's name as the save's book keeps it, and what it is worth and feeds.
/// </summary>
public sealed class DishTooltip(Func<PancakesSystem?> system) : IUiExtension
{
    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id + ".dish";

    /// <inheritdoc />
    public void Register(UiRegistration registration) => registration.AddItemTooltipLines(Lines);

    /// <summary>
    /// The lines of a dish; none for any other item.
    /// </summary>
    public IEnumerable<UiItemTooltipLine> Lines(UiItemTooltipContext item)
    {
        if (!DishKinds.IsDish(item.Record) || item.TagOf(HouseOfPancakesMod.Id) is not { Length: > 0 } key || system() is not { } kitchen) return [];

        var grid = RecipeGrid.FromKey(key);
        string name = kitchen.View.Find(grid.Key)?.Name ?? kitchen.Book.NameOf(grid, kitchen.Catalogue, kitchen.Seed);
        return
        [
            new UiItemTooltipLine("Recipe", name),
            new UiItemTooltipLine("Worth", $"{DishValue.Worth(grid, kitchen.Catalogue)} cats"),
        ];
    }
}
