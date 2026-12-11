namespace HouseOfPancakes.Recipes;

/// <summary>
/// Makes a dish's name from its grid (docs/house-of-pancakes.md "Names"): the food cube shape (<see cref="DishShapes"/>) picks the noun, the main
/// filling the flavour, and a hash of the save's seed and the recipe picks the nonsense around them. The same grid always gets the same name in one
/// save; the recipe book keeps the first name made, so a name never changes once seen.
/// </summary>
public static class RecipeNamer
{
    /// <summary>
    /// The name of the recipe this grid makes, for a save of this seed.
    /// </summary>
    public static string Name(RecipeGrid grid, IngredientCatalogue catalogue, ulong seed)
    {
        if (grid.IsEmpty) return "";

        var canonical = grid.Canonical();
        var picks = new Picks(Hash(seed, canonical.Key));
        var shape = DishShapes.Of(canonical, catalogue);
        string flavour = Flavour(canonical, catalogue, shape);
        string noun = Noun(canonical, catalogue, shape, picks);
        return Dress(flavour, noun, shape, picks);
    }

    #region Parts

    /// <summary>
    /// What the dish tastes of: the name of its most used filling (a drink's liquid; ties to the first cell), or of its first cell when it has none.
    /// </summary>
    static string Flavour(RecipeGrid grid, IngredientCatalogue catalogue, DishShape shape)
    {
        var cells = Enumerable.Range(0, RecipeGrid.Cells).Select(i => grid[i]).Where(id => id.Length > 0).ToList();
        var main = cells
            .Where(id => shape switch
            {
                DishShape.Single or DishShape.Stack => true,
                DishShape.Drink => KindOf(id, catalogue) == IngredientKind.Liquid,
                _ => KindOf(id, catalogue) == IngredientKind.Filling,
            })
            .GroupBy(id => id)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => cells.IndexOf(g.Key))
            .Select(g => g.Key)
            .FirstOrDefault() ?? cells[0];
        return catalogue.Find(main)?.Name ?? main;
    }

    /// <summary>
    /// The dish's noun from its shape, with its size: a full 3x3 dish is a mega one, a stack counts its cells.
    /// </summary>
    static string Noun(RecipeGrid grid, IngredientCatalogue catalogue, DishShape shape, Picks picks)
    {
        if (shape == DishShape.Stack) return Stack(grid, catalogue, picks);

        string noun = picks.One(Words.Nouns(shape));
        var (_, _, height, width) = grid.Bounds();
        return height == RecipeGrid.Size && width == RecipeGrid.Size && shape is not DishShape.Single ? $"{picks.One(Words.Big)} {noun}" : noun;
    }

    /// <summary>
    /// A grid of one ingredient: a full grid of food cubes is a 4D food cube, anything else a pile counted out.
    /// </summary>
    static string Stack(RecipeGrid grid, IngredientCatalogue catalogue, Picks picks)
    {
        string name = catalogue.Find(grid.Distinct[0])?.Name ?? grid.Distinct[0];
        if (grid.Filled == RecipeGrid.Cells && name.Replace(" ", "").Equals("foodcube", StringComparison.OrdinalIgnoreCase)) return "4D";

        return $"{Words.Counts[grid.Filled]} {picks.One(Words.Nouns(DishShape.Stack))}";
    }

    /// <summary>
    /// The full name: the flavour and noun dressed by one of the templates.
    /// </summary>
    static string Dress(string flavour, string noun, DishShape shape, Picks picks)
    {
        if (noun == "4D") return $"{picks.One(Words.Adjectives)} 4D {flavour}";

        return picks.Below(6) switch
        {
            0 => $"{picks.One(Words.Adjectives)} {flavour} {noun}",
            1 => $"{picks.One(Words.People)} {flavour} {noun}",
            2 => $"{flavour} {noun} {picks.One(Words.Endings)}",
            3 => $"{Coined(picks)} {noun}",
            4 => $"{picks.One(Words.Adjectives)} {Coined(picks)} {flavour} {noun}",
            _ => shape == DishShape.Single ? $"{picks.One(Words.Adjectives)} {flavour}" : $"{flavour} {noun}",
        };
    }

    /// <summary>
    /// A made up word of two or three syllables.
    /// </summary>
    static string Coined(Picks picks)
    {
        int syllables = 2 + picks.Below(2);
        string word = string.Concat(Enumerable.Range(0, syllables).Select(_ => picks.One(Words.Syllables)));
        return char.ToUpperInvariant(word[0]) + word[1..];
    }

    /// <summary>
    /// The kind of an ingredient (an unknown item is a filling).
    /// </summary>
    static IngredientKind KindOf(string id, IngredientCatalogue catalogue) => catalogue.Find(id)?.Kind ?? IngredientKind.Filling;

    #endregion

    #region Hash

    /// <summary>
    /// A 64-bit FNV-1a hash of the seed and the recipe key: the same in every run and on every platform (string.GetHashCode is not).
    /// </summary>
    public static ulong Hash(ulong seed, string key)
    {
        ulong hash = 14695981039346656037UL ^ seed;
        foreach (char c in key)
        {
            hash ^= c;
            hash *= 1099511628211UL;
        }

        return hash;
    }

    /// <summary>
    /// A stream of choices drawn from one hash (SplitMix64), so each part of a name is picked independently of the others.
    /// </summary>
    sealed class Picks(ulong state)
    {
        /// <summary>
        /// The generator's state.
        /// </summary>
        ulong _state = state;

        /// <summary>
        /// A number from 0 to <paramref name="count"/> - 1.
        /// </summary>
        public int Below(int count) => (int)(Next() % (ulong)count);

        /// <summary>
        /// One of these words.
        /// </summary>
        public string One(IReadOnlyList<string> words) => words[Below(words.Count)];

        /// <summary>
        /// The next 64 bits.
        /// </summary>
        ulong Next()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    #endregion
}
