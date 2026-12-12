using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Guests;

/// <summary>
/// What the guests need of the kitchen: the ingredients a bill is worked out from, a recipe's name in the save's book, and a note that a recipe was
/// ordered (the stove's window lists recipes ordered in the last day).
/// </summary>
public sealed record DiningKitchen(IngredientCatalogue Catalogue, Func<string, string> Name, Action<string> Ordered);
