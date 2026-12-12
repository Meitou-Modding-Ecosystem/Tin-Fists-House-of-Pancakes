namespace HouseOfPancakes.Recipes;

/// <summary>
/// One cell of a search: open to any active ingredient, kept blank (the player's X), or holding the ingredient the player put there.
/// </summary>
/// <param name="Blocked">Kept blank: no recipe found uses it.</param>
/// <param name="Fixed">The ingredient every recipe found has here, "" for none.</param>
public readonly record struct SearchCell(bool Blocked = false, string? Fixed = "")
{
    /// <summary>
    /// The ingredient held, "" for none (also in a default cell).
    /// </summary>
    public string Holds => Fixed ?? "";

    /// <summary>
    /// A cell open to any active ingredient.
    /// </summary>
    public static SearchCell Open => default;

    /// <summary>
    /// A cell kept blank.
    /// </summary>
    public static SearchCell Blank => new(Blocked: true);

    /// <summary>
    /// A cell holding this ingredient.
    /// </summary>
    public static SearchCell Holding(string id) => new(Fixed: id);
}

/// <summary>
/// A recipe the search found and the service quality it gives.
/// </summary>
public readonly record struct FoundRecipe(RecipeGrid Grid, int Quality);

/// <summary>
/// The Welcome stand's and cocktail bar's "Check Recipes: X" (docs/house-of-pancakes.md "Check Recipes"): the best X recipes that can be made from
/// the active ingredients in the cells the player left open. The grids are never all listed (there are more than can be counted); the search walks
/// them from the highest service quality down (most cells, then most different ingredients) and stops once it has X that nothing left can beat. The
/// same inputs always give the same list.
/// </summary>
public static class RecipeSearch
{
    /// <summary>
    /// The most recipes one search lists.
    /// </summary>
    public const int MaxResults = 5000;

    /// <summary>
    /// The most grids one search tries before it stops with what it has.
    /// </summary>
    public const int MaxSteps = 4_000_000;

    /// <summary>
    /// The best <paramref name="limit"/> recipes of the wanted kind (drinks or dishes) from <paramref name="active"/> in these nine cells.
    /// </summary>
    public static IReadOnlyList<FoundRecipe> Find(IReadOnlyList<SearchCell> cells, IReadOnlyList<string> active, IngredientCatalogue catalogue,
        bool drinks, int limit)
    {
        limit = Math.Clamp(limit, 0, MaxResults);
        if (limit == 0) return [];

        var ordered = active
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => Rank(catalogue.Find(id), drinks))
            .ToArray();
        var run = new Run(cells, ordered, catalogue, drinks, limit);
        run.Walk();
        return run.Results();
    }

    /// <summary>
    /// Where an ingredient comes in the walk, so it meets the best of the wanted kind early: liquids first for drinks; for dishes alcohol first (its
    /// bonus), then food, then Water.
    /// </summary>
    static int Rank(Ingredient? ingredient, bool drinks)
    {
        bool liquid = ingredient?.Liquid == true;
        if (drinks) return liquid ? 0 : 1;
        if (ingredient?.Alcohol == true) return 0;
        return liquid ? 2 : 1;
    }

    /// <summary>
    /// One search's state.
    /// </summary>
    sealed class Run(IReadOnlyList<SearchCell> cells, string[] active, IngredientCatalogue catalogue, bool drinks, int limit)
    {
        /// <summary>
        /// How many times X recipes the search gathers before it stops: room for the tiers' alcohol bonus to reorder them.
        /// </summary>
        const int Spare = 2;

        /// <summary>
        /// The recipes found by key.
        /// </summary>
        readonly Dictionary<string, FoundRecipe> _found = new(StringComparer.Ordinal);

        /// <summary>
        /// The open cells' indices.
        /// </summary>
        readonly int[] _open = [.. Enumerable.Range(0, RecipeGrid.Cells).Where(i => !cells[i].Blocked && cells[i].Holds.Length == 0)];

        /// <summary>
        /// The grid being filled.
        /// </summary>
        readonly string?[] _grid = [.. cells.Select(c => c.Blocked || c.Holds.Length == 0 ? null : c.Holds)];

        /// <summary>
        /// How many open cells hold each active ingredient now.
        /// </summary>
        readonly int[] _uses = new int[active.Length];

        /// <summary>
        /// The ingredients the player put in cells.
        /// </summary>
        readonly HashSet<string> _fixed = [.. cells.Where(c => !c.Blocked && c.Holds.Length > 0).Select(c => c.Holds)];

        /// <summary>
        /// How many different ingredients the grid holds now.
        /// </summary>
        int _distinct;

        /// <summary>
        /// Grids tried so far.
        /// </summary>
        int _steps;

        /// <summary>
        /// Walks the tiers (cells used, different ingredients) from the best down, until X found beat all the rest or the step budget runs out.
        /// </summary>
        public void Walk()
        {
            int fixedCells = _grid.Count(c => c is not null);
            int fixedIds = _fixed.Count;
            _distinct = fixedIds;
            foreach (var (filled, distinct) in Tiers(fixedCells, fixedIds))
            {
                int best = filled * DishValue.QualityPerCell + distinct * DishValue.QualityPerIngredient + DishValue.QualityForAlcoholInFood;
                if (_found.Count >= limit && best < Cutoff()) return;
                if (Done()) return;

                var subsets = Choose(_open, filled - fixedCells).ToList();
                int widest = (active.Length - 1) * (filled - fixedCells);
                for (int spread = 0; spread <= widest && !Done(); spread++)
                {
                    foreach (var chosen in subsets) Fill(chosen, 0, distinct, spread);
                }
            }
        }

        /// <summary>
        /// Whether the search has gathered enough, or run out of steps.
        /// </summary>
        bool Done() => _steps >= MaxSteps || _found.Count >= limit * Spare;

        /// <summary>
        /// The found recipes, best first, ties by key.
        /// </summary>
        public IReadOnlyList<FoundRecipe> Results() =>
        [
            .. _found.Values
                .OrderByDescending(r => r.Quality)
                .ThenBy(r => r.Grid.Key, StringComparer.Ordinal)
                .Take(limit),
        ];

        /// <summary>
        /// The quality of the X-th best found so far.
        /// </summary>
        int Cutoff() => _found.Values.Select(r => r.Quality).OrderDescending().ElementAt(limit - 1);

        /// <summary>
        /// Every (cells used, different ingredients) a recipe can have, best quality first.
        /// </summary>
        IEnumerable<(int Filled, int Distinct)> Tiers(int fixedCells, int fixedIds)
        {
            var tiers = new List<(int, int)>();
            for (int filled = Math.Max(fixedCells, 1); filled <= fixedCells + _open.Length; filled++)
            {
                int most = Math.Min(filled, fixedIds + Math.Min(filled - fixedCells, active.Length));
                for (int distinct = Math.Max(fixedIds, 1); distinct <= most; distinct++) tiers.Add((filled, distinct));
            }

            return tiers
                .OrderByDescending(t => t.Item1 * DishValue.QualityPerCell + t.Item2 * DishValue.QualityPerIngredient)
                .ThenByDescending(t => t.Item1);
        }

        /// <summary>
        /// Fills the chosen cells from <paramref name="at"/> on with active ingredients, so the grid ends with exactly <paramref name="distinct"/>
        /// different ones and the ingredients' places in the active list add up to exactly <paramref name="spread"/>: walking the spreads from 0 up
        /// varies every cell early instead of running through one cell's choices at a time, so the first X are a mix.
        /// </summary>
        void Fill(int[] chosen, int at, int distinct, int spread)
        {
            int left = chosen.Length - at;
            int need = distinct - _distinct;
            if (need < 0 || need > left || spread > (active.Length - 1) * left || spread < need * (need - 1) / 2) return;

            if (at == chosen.Length)
            {
                if (spread == 0) Keep();
                return;
            }

            for (int i = 0; i < active.Length && i <= spread; i++)
            {
                if (Done()) return;

                Put(chosen[at], i);
                Fill(chosen, at + 1, distinct, spread - i);
                Take(chosen[at], i);
            }
        }

        /// <summary>
        /// Puts active ingredient <paramref name="i"/> in a cell, counting it.
        /// </summary>
        void Put(int cell, int i)
        {
            _grid[cell] = active[i];
            if (_uses[i]++ == 0 && !_fixed.Contains(active[i])) _distinct++;
        }

        /// <summary>
        /// Takes active ingredient <paramref name="i"/> back out of a cell.
        /// </summary>
        void Take(int cell, int i)
        {
            _grid[cell] = null;
            if (--_uses[i] == 0 && !_fixed.Contains(active[i])) _distinct--;
        }

        /// <summary>
        /// Keeps the grid as it is when it is of the wanted kind.
        /// </summary>
        void Keep()
        {
            _steps++;
            var grid = new RecipeGrid(_grid);
            if (DishValue.IsDrink(grid, catalogue) != drinks) return;

            string key = grid.Key;
            if (!_found.ContainsKey(key)) _found.Add(key, new FoundRecipe(grid.Canonical(), DishValue.Quality(grid, catalogue)));
        }

        /// <summary>
        /// Every way to choose <paramref name="count"/> of these cells, in order.
        /// </summary>
        static IEnumerable<int[]> Choose(int[] from, int count)
        {
            if (count == 0)
            {
                yield return [];
                yield break;
            }

            for (int i = 0; i <= from.Length - count; i++)
            {
                foreach (var rest in Choose(from[(i + 1)..], count - 1)) yield return [from[i], .. rest];
            }
        }
    }
}
