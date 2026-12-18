using System.Text.RegularExpressions;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Economy;

namespace HouseOfPancakes.Recipes;

/// <summary>
/// Every item of the merged data that may go into a grid cell, found once the data has loaded (docs/house-of-pancakes.md "Ingredients"): food,
/// raw meat, drugs and alcohol (<c>item function</c> 3, 15 and 8), Water, anything named an egg, food crops, and every item another food or drink
/// is made from. Sorted by name, then id, so lists and searches come out the same in every game.
/// </summary>
public sealed partial class IngredientCatalogue
{
    /// <summary>
    /// <c>item function</c> of food (bread, food cubes, dried meat).
    /// </summary>
    public const int FoodFunction = 3;

    /// <summary>
    /// <c>item function</c> of narcotics: drugs and alcohol.
    /// </summary>
    public const int NarcoticFunction = 8;

    /// <summary>
    /// <c>item function</c> of raw meat ("restricted food").
    /// </summary>
    public const int RawMeatFunction = 15;

    /// <summary>
    /// The <c>inventory sound</c> of the game's bottles and jugs (Rum, Bloodrum, Grog, Sake; hashish is 8).
    /// </summary>
    public const int BottleSound = 12;

    /// <summary>
    /// The ingredients by record id.
    /// </summary>
    readonly Dictionary<string, Ingredient> _byId;

    /// <summary>
    /// A catalogue of these ingredients, sorted by name then id.
    /// </summary>
    public IngredientCatalogue(IEnumerable<Ingredient> ingredients)
    {
        All = [.. ingredients.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Id, StringComparer.Ordinal)];
        _byId = All.ToDictionary(i => i.Id, StringComparer.Ordinal);
    }

    /// <summary>
    /// Every ingredient, by name then id.
    /// </summary>
    public IReadOnlyList<Ingredient> All { get; }

    /// <summary>
    /// The ingredient of this record id, or null when the record is not one.
    /// </summary>
    public Ingredient? Find(string id) => _byId.GetValueOrDefault(id);

    #region From the game data

    /// <summary>
    /// The ingredients of the merged data. The dish kinds of their own (<see cref="DishKinds"/>) are left out, so the plain Dish stays the one dish
    /// a grid takes, as before they were added.
    /// </summary>
    public static IngredientCatalogue From(GameDatabase db)
    {
        var prices = PriceConstants.FromDatabase(db);
        float foodMult = GameConstants.FromDatabase(db).FoodQualityMult;
        var madeFrom = MadeFromIds(db);
        var items = db.Records.Values.Where(r => r.Type == FcsRecordType.Item).ToList();
        var nutrition = CookedNutrition.Of(Facts(items, madeFrom, foodMult), Recipes(items));

        var found = new List<Ingredient>();
        foreach (var record in items)
        {
            if (DishKinds.IsDish(record.StringId) && record.StringId != Ids.Dish) continue;

            var candidate = CandidateOf(record, madeFrom.Contains(record.StringId));
            if (!Includes(candidate)) continue;

            int worth = ItemValue.Of(db, record, 50, true, prices);
            found.Add(new Ingredient(record.StringId, record.ShownName(), KindOf(candidate), IsAlcohol(candidate), worth,
                nutrition.GetValueOrDefault(record.StringId)));
        }

        return new IngredientCatalogue(found);
    }

    /// <summary>
    /// The ids of every item a food or narcotic lists in its <c>ingredients</c>: the game's cooking ingredients (Greenfruit, Strawflour, Riceweed).
    /// </summary>
    static HashSet<string> MadeFromIds(GameDatabase db)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in db.Records.Values)
        {
            if (record.Type != FcsRecordType.Item) continue;
            int function = record.GetInt("item function");
            if (function != FoodFunction && function != NarcoticFunction) continue;

            foreach (var reference in record.GetReferences("ingredients")) ids.Add(reference.TargetStringId);
        }

        return ids;
    }

    /// <summary>
    /// What the rules read of an ITEM record.
    /// </summary>
    static Candidate CandidateOf(GameRecord record, bool madeFrom) => new(
        record.BaseName,
        record.GetInt("item function"),
        record.GetInt("inventory sound"),
        record.GetString("description"),
        record.GetBool("food crop"),
        madeFrom);

    /// <summary>
    /// What <see cref="CookedNutrition"/> reads of every item: its own nutrition, whether it is food and whether it is a liquid.
    /// </summary>
    static Dictionary<string, CookedNutrition.Item> Facts(IEnumerable<GameRecord> items, HashSet<string> madeFrom, float foodMult)
    {
        var facts = new Dictionary<string, CookedNutrition.Item>(StringComparer.Ordinal);
        foreach (var record in items)
        {
            var candidate = CandidateOf(record, madeFrom.Contains(record.StringId));
            bool food = candidate.Function == FoodFunction && !DishKinds.IsDish(record.StringId);
            facts[record.StringId] = new CookedNutrition.Item(NutritionOf(record, foodMult), food, KindOf(candidate) == IngredientKind.Liquid);
        }

        return facts;
    }

    /// <summary>
    /// Every item's recipe in the data: its <c>ingredients</c>, each amount over 100 the units one item takes.
    /// </summary>
    static List<CookedNutrition.Recipe> Recipes(IEnumerable<GameRecord> items) =>
    [
        .. items
            .Select(r => new CookedNutrition.Recipe(r.StringId, [.. r.GetReferences("ingredients")
                .Where(i => i.Values.Value0 > 0)
                .Select(i => (i.TargetStringId, i.Values.Value0 / 100f))]))
            .Where(r => r.Inputs.Count > 0),
    ];

    /// <summary>
    /// The hunger points one unit feeds as it is: a food's or raw meat's charges times <c>food quality mult</c> (as the game makes the item), else 0.
    /// </summary>
    static float NutritionOf(GameRecord record, float foodMult)
    {
        int function = record.GetInt("item function");
        if (function != FoodFunction && function != RawMeatFunction) return 0;

        float charges = Math.Max(record.GetFloat("charges", 1), 1);
        return charges <= 1 ? 0 : charges * foodMult;
    }

    #endregion

    #region Rules

    /// <summary>
    /// What the rules read of an item: its data-file name (English, whatever the language), <c>item function</c>, <c>inventory sound</c>,
    /// <c>description</c>, <c>food crop</c>, and whether a food or drink is made from it.
    /// </summary>
    public readonly record struct Candidate(string Name, int Function, int InventorySound, string Description, bool FoodCrop, bool MadeFrom);

    /// <summary>
    /// Whether an item may go into a grid cell.
    /// </summary>
    public static bool Includes(Candidate item) =>
        item.Function is FoodFunction or NarcoticFunction or RawMeatFunction
        || item.FoodCrop
        || item.MadeFrom
        || IsWater(item.Name)
        || Egg().IsMatch(item.Name);

    /// <summary>
    /// An alcoholic drink: a narcotic in a bottle or jug, or one whose name or description says it is a drink.
    /// </summary>
    public static bool IsAlcohol(Candidate item) =>
        item.Function == NarcoticFunction
        && (item.InventorySound == BottleSound || Drink().IsMatch(item.Name) || Drink().IsMatch(item.Description));

    /// <summary>
    /// Starch, liquid or filling: Water and alcohol are liquids; bread, food cubes, rice dishes and flour are starch.
    /// </summary>
    public static IngredientKind KindOf(Candidate item)
    {
        if (IsWater(item.Name) || IsAlcohol(item)) return IngredientKind.Liquid;
        return Starch().IsMatch(item.Name) && !Riceweed().IsMatch(item.Name) ? IngredientKind.Starch : IngredientKind.Filling;
    }

    /// <summary>
    /// The game's Water item.
    /// </summary>
    static bool IsWater(string name) => string.Equals(name.Trim(), "Water", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// "Egg" or "Eggs" as a word: Spider Eggs, Beak Thing Egg.
    /// </summary>
    [GeneratedRegex(@"\beggs?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Egg();

    /// <summary>
    /// Words that name a drink.
    /// </summary>
    [GeneratedRegex(@"\b(alcohol\w*|rum|grog|sake|ale|beer|wine|mead|spirits?|brandy|vodka|whiske?y|liquor)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Drink();

    /// <summary>
    /// Words that name a starch.
    /// </summary>
    [GeneratedRegex(@"(bread|food ?cube|gohan|rice|flour|bun\b|buns\b|loaf|dough|tortilla|cracker|biscuit|noodle|pancake|waffle|pastry)",
        RegexOptions.IgnoreCase)]
    private static partial Regex Starch();

    /// <summary>
    /// The raw riceweed crop, which names rice but is not a starch until cooked.
    /// </summary>
    [GeneratedRegex("riceweed", RegexOptions.IgnoreCase)]
    private static partial Regex Riceweed();

    #endregion
}
