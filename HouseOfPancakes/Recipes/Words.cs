namespace HouseOfPancakes.Recipes;

/// <summary>
/// The namer's word lists (<see cref="RecipeNamer"/>), all written for this mod. Nonsense is welcome; no dashes or semicolons, as in all the mod's text.
/// </summary>
public static class Words
{
    /// <summary>
    /// The nouns for each shape (the namer picks one).
    /// </summary>
    public static IReadOnlyList<string> Nouns(DishShape shape) => shape switch
    {
        DishShape.Single => ["Plate", "Bite", "Morsel", "Portion"],
        DishShape.Stack => ["Pile", "Heap", "Stack", "Tower", "Mound"],
        DishShape.Drink => ["Cocktail", "Punch", "Tonic", "Slammer", "Cooler", "Fizz", "Nightcap"],
        DishShape.Soup => ["Stew", "Soup", "Broth", "Chowder", "Hotpot", "Gumbo"],
        DishShape.Skewer => ["Skewer", "Kebab", "Stick", "Row"],
        DishShape.Salad => ["Salad", "Platter", "Spread", "Medley", "Scramble"],
        DishShape.Bake => ["Bake", "Casserole", "Hash", "Crumble", "Loaf"],
        DishShape.Toast => ["Toast", "Open Sandwich", "Flatbread"],
        DishShape.OddToast => ["Leaning Toast", "Upside Down Toast", "Wall Toast"],
        DishShape.HalfTaco => ["Half Taco", "Corner Wrap", "Folded Toast"],
        DishShape.Sandwich => ["Sandwich", "Sub", "Stacker", "Club"],
        DishShape.SidewaysSandwich => ["Sideways Sandwich", "Wrap", "Roll"],
        DishShape.Taco => ["Taco", "Boat", "Shell"],
        DishShape.OddTaco => ["Sideways Taco", "Upside Down Taco", "Tipped Taco"],
        DishShape.Calzone => ["Calzone", "Pie", "Dumpling", "Pocket", "Pasty"],
        _ => ["Dish"],
    };

    /// <summary>
    /// The size word of a dish filling the whole grid.
    /// </summary>
    public static IReadOnlyList<string> Big { get; } = ["Mega", "Super", "Grand", "Colossal", "Everything"];

    /// <summary>
    /// The count word of a stack, by cells filled.
    /// </summary>
    public static IReadOnlyList<string> Counts { get; } =
        ["", "", "Double", "Triple", "Quadruple", "Fivefold", "Sixfold", "Sevenfold", "Eightfold", "Ninefold"];

    /// <summary>
    /// Adjectives in front of a dish.
    /// </summary>
    public static IReadOnlyList<string> Adjectives { get; } =
    [
        "Dusty", "Rusty", "Ashen", "Holy", "Sinful", "Hungry", "Wandering", "Swampy", "Gritty", "Crunchy", "Soggy", "Smoky", "Salted", "Spicy",
        "Sunbaked", "Grumbling", "Lucky", "Cursed", "Honest", "Sneaky", "Lonely", "Furious", "Polite", "Suspicious", "Tiny", "Enormous",
        "Forbidden", "Secondhand", "Blessed", "Heretical", "Nameless", "Shady", "Respectable", "Feral", "Midnight", "Legendary", "Mysterious",
        "Overcooked", "Undercooked", "Questionable", "Imperial", "Outlaw", "Deluxe", "Peasant", "Noble", "Haunted", "Wobbly", "Glorious",
    ];

    /// <summary>
    /// Whose dish it is, for "Old Rashi's Greenfruit Taco".
    /// </summary>
    public static IReadOnlyList<string> People { get; } =
    [
        "Tin Fist's", "Old Rashi's", "Grandma Tula's", "Big Hoby's", "Mad Kesh's", "Captain Dorn's", "Uncle Barro's", "Sister Wenna's",
        "The Drifter's", "The Cook's", "Nobody's", "Somebody's", "The Bandit's", "The Mercenary's", "The Hermit's", "Lady Omma's",
        "Brother Tamsk's", "Little Pell's", "The Night Shift's", "Your Mother's",
    ];

    /// <summary>
    /// Endings after a dish.
    /// </summary>
    public static IReadOnlyList<string> Endings { get; } =
    [
        "Supreme", "Deluxe", "Special", "Surprise", "of Regret", "of Many Regrets", "Royale", "Extreme", "for Two", "Classic", "Unlimited",
        "the Second", "of the Wastes", "Reloaded", "Prime", "Ultra", "on Credit", "of Destiny", "Lite", "Maximum",
    ];

    /// <summary>
    /// Syllables of made up words.
    /// </summary>
    public static IReadOnlyList<string> Syllables { get; } =
    [
        "zor", "bla", "gun", "mok", "fra", "tib", "skal", "oo", "wib", "dun", "kra", "pim", "sho", "rak", "bu", "gli", "tok", "mur", "zap",
        "flo", "nug", "dra", "pek", "vu", "lop",
    ];
}
