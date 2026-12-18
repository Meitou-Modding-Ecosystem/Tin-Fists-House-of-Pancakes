namespace HouseOfPancakes.Recipes;

/// <summary>
/// What one unit of an ingredient feeds in a dish (docs/house-of-pancakes.md "Nutrition"): food its own nutrition, raw meat and crops what the
/// game's own cooking makes of them, liquids nothing, and anything else <see cref="Floor"/>.
/// </summary>
public static class CookedNutrition
{
    /// <summary>
    /// What an ingredient no game recipe cooks into food feeds a dish (Tobacco, Hemp, Hashish): about what one crop gives through the game's cooking
    /// (Greenfruit 3.75 in Cooked Vegetables, Wheatstraw 3 in Bread).
    /// </summary>
    public const float Floor = 4;

    /// <summary>
    /// How many times a value is handed down through items that are not food themselves (Bread to Strawflour to Wheatstraw takes 2).
    /// </summary>
    const int Depth = 4;

    /// <summary>
    /// An item's recipe: what one unit of it is made from, in units (the <c>ingredients</c> amounts over 100).
    /// </summary>
    public sealed record Recipe(string Output, IReadOnlyList<(string Id, float Units)> Inputs);

    /// <summary>
    /// What a raw item is about: its own nutrition (a food's or raw meat's charges times <c>food quality mult</c>), whether it is food (eaten as it
    /// is, its own value kept) and whether it is a liquid (Water, alcohol: worth nothing to eat).
    /// </summary>
    public readonly record struct Item(float Own, bool Food, bool Liquid);

    /// <summary>
    /// What one unit of each listed item feeds in a dish: food its own nutrition; a liquid 0; anything else the most any game recipe of a food makes of
    /// it (<see cref="Yields"/>), raw meat at least its own; and <see cref="Floor"/> where that is nothing.
    /// </summary>
    public static Dictionary<string, float> Of(IReadOnlyDictionary<string, Item> items, IEnumerable<Recipe> recipes)
    {
        var yields = Yields(items, recipes.ToList());
        var values = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var (id, item) in items) values[id] = ValueOf(item, yields.GetValueOrDefault(id));
        return values;
    }

    /// <summary>
    /// One item's value from its facts and its best yield.
    /// </summary>
    static float ValueOf(Item item, float yield)
    {
        if (item.Food) return item.Own;
        if (item.Liquid) return 0;

        float best = Math.Max(item.Own, yield);
        return best > 0 ? best : Floor;
    }

    /// <summary>
    /// The most one unit of each raw input feeds through the game's recipes: a food's recipe splits its nutrition, less what its food inputs feed
    /// themselves, evenly over the units of its other inputs, liquids left out; the share of an input that is not food (Strawflour) is handed down
    /// the same way through that input's own recipe (Wheatstraw).
    /// </summary>
    public static Dictionary<string, float> Yields(IReadOnlyDictionary<string, Item> items, IReadOnlyList<Recipe> recipes)
    {
        var yields = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var recipe in recipes)
        {
            if (items.GetValueOrDefault(recipe.Output) is { Food: true } food) Share(items, recipe, food.Own, yields);
        }

        var byOutput = recipes.GroupBy(r => r.Output, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        for (int pass = 0; pass < Depth; pass++) HandDown(items, byOutput, yields);

        return yields;
    }

    /// <summary>
    /// Splits <paramref name="worth"/>, less its food inputs' own nutrition, evenly over the units of the recipe's raw inputs; each keeps the best
    /// share it got.
    /// </summary>
    static void Share(IReadOnlyDictionary<string, Item> items, Recipe recipe, float worth, Dictionary<string, float> yields)
    {
        float left = worth;
        float units = 0;
        foreach (var (id, count) in recipe.Inputs)
        {
            var input = items.GetValueOrDefault(id);
            if (input.Liquid) continue;
            if (input.Food) left -= input.Own * count;
            else units += count;
        }

        if (units <= 0 || left <= 0) return;

        float share = left / units;
        foreach (var (id, _) in recipe.Inputs)
        {
            var input = items.GetValueOrDefault(id);
            if (!input.Liquid && !input.Food && share > yields.GetValueOrDefault(id)) yields[id] = share;
        }
    }

    /// <summary>
    /// Hands the yield of each item that is not food but has a recipe of its own down to that recipe's inputs.
    /// </summary>
    static void HandDown(IReadOnlyDictionary<string, Item> items, Dictionary<string, List<Recipe>> byOutput, Dictionary<string, float> yields)
    {
        foreach (var (id, worth) in yields.ToList())
        {
            if (items.GetValueOrDefault(id).Food || !byOutput.TryGetValue(id, out var made)) continue;

            foreach (var recipe in made) Share(items, recipe, worth, yields);
        }
    }
}
