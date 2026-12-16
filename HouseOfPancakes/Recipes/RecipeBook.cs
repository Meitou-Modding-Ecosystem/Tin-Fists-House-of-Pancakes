namespace HouseOfPancakes.Recipes;

/// <summary>
/// The recipes a save has seen (docs/house-of-pancakes.md "Recipe book"): each one's name, made the first time the recipe is seen and never made
/// again, the player's own name for it, whether it is a favourite and when a guest last ordered it. Only recipes seen are kept; the grids nobody
/// has looked at are never made.
/// </summary>
public sealed class RecipeBook
{
    /// <summary>
    /// The save format's version. 2 kept a per recipe count of dishes to keep ready, which stove bills now hold; it is read and dropped.
    /// </summary>
    const byte Version = 3;

    /// <summary>
    /// The entries by recipe key, in the order first seen.
    /// </summary>
    readonly Dictionary<string, RecipeEntry> _entries = new(StringComparer.Ordinal);

    /// <summary>
    /// Every recipe seen, in the order first seen.
    /// </summary>
    public IEnumerable<RecipeEntry> Entries => _entries.Values;

    /// <summary>
    /// How many recipes the book holds.
    /// </summary>
    public int Count => _entries.Count;

    /// <summary>
    /// The entry of this recipe key, or null when it was never seen.
    /// </summary>
    public RecipeEntry? Find(string key) => _entries.GetValueOrDefault(key);

    /// <summary>
    /// The entry of the recipe the grid makes, naming it now when it was never seen.
    /// </summary>
    public RecipeEntry See(RecipeGrid grid, IngredientCatalogue catalogue, ulong seed)
    {
        string key = grid.Key;
        if (_entries.TryGetValue(key, out var entry)) return entry;

        entry = new RecipeEntry(key, RecipeNamer.Name(grid, catalogue, seed));
        _entries.Add(key, entry);
        return entry;
    }

    /// <summary>
    /// The name to show for a grid: its entry's, or the name it would be given (without keeping it) when never seen.
    /// </summary>
    public string NameOf(RecipeGrid grid, IngredientCatalogue catalogue, ulong seed) =>
        Find(grid.Key)?.Shown ?? RecipeNamer.Name(grid, catalogue, seed);

    #region Save

    /// <summary>
    /// Writes the book.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(Version);
        writer.Write(_entries.Count);
        foreach (var entry in _entries.Values) entry.Write(writer);
    }

    /// <summary>
    /// Reads a book written by <see cref="Write"/>, replacing this one's entries.
    /// </summary>
    public void Read(BinaryReader reader)
    {
        _entries.Clear();
        byte version = reader.ReadByte();
        if (version > Version) throw new InvalidDataException($"Recipe book version {version} is newer than this mod ({Version}).");

        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            var entry = RecipeEntry.Read(reader, version);
            _entries[entry.Key] = entry;
        }
    }

    #endregion
}

/// <summary>
/// One recipe a save has seen.
/// </summary>
public sealed class RecipeEntry(string key, string name)
{
    /// <summary>
    /// The recipe's key (<see cref="RecipeGrid.Key"/>).
    /// </summary>
    public string Key { get; } = key;

    /// <summary>
    /// The name made when the recipe was first seen.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// The player's own name for it, "" for none.
    /// </summary>
    public string CustomName { get; set; } = "";

    /// <summary>
    /// Whether the player marked it a favourite.
    /// </summary>
    public bool Favourite { get; set; }

    /// <summary>
    /// The tick a guest last ordered it, -1 never.
    /// </summary>
    public long LastOrdered { get; set; } = -1;

    /// <summary>
    /// The name shown: the player's own, else the made one.
    /// </summary>
    public string Shown => CustomName.Length > 0 ? CustomName : Name;

    /// <summary>
    /// The grid it is made of.
    /// </summary>
    public RecipeGrid Grid => RecipeGrid.FromKey(Key);

    /// <summary>
    /// Writes the entry.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(Key);
        writer.Write(Name);
        writer.Write(CustomName);
        writer.Write(Favourite);
        writer.Write(LastOrdered);
    }

    /// <summary>
    /// Reads an entry written by <see cref="Write"/> in book format <paramref name="version"/> (format 2's count of dishes to keep ready is
    /// skipped).
    /// </summary>
    public static RecipeEntry Read(BinaryReader reader, byte version)
    {
        var entry = new RecipeEntry(reader.ReadString(), reader.ReadString())
        {
            CustomName = reader.ReadString(),
            Favourite = reader.ReadBoolean(),
            LastOrdered = reader.ReadInt64(),
        };

        if (version == 2) reader.ReadInt32();
        return entry;
    }
}
