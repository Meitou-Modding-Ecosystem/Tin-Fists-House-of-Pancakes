using HouseOfPancakes.Recipes;
using Meitou.Modding;
using Meitou.Simulation;

namespace HouseOfPancakes;

/// <summary>
/// The mod's world state (docs/house-of-pancakes.md): the save's recipe book. Changes come in as commands from the windows, so every one lands
/// between ticks and is saved with the world.
/// </summary>
public sealed class PancakesSystem(IngredientCatalogue catalogue) : ITickSystem, IModSaveData, IStateHashed
{
    /// <summary>
    /// The ingredients of the loaded data.
    /// </summary>
    public IngredientCatalogue Catalogue { get; } = catalogue;

    /// <summary>
    /// The save's recipe book.
    /// </summary>
    public RecipeBook Book { get; } = new();

    /// <summary>
    /// The world's seed, which names its recipes (0 until the first tick).
    /// </summary>
    public ulong Seed { get; private set; }

    /// <inheritdoc />
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        Seed = world.Seed;
        foreach (var command in commands)
        {
            switch (command)
            {
                case SeeRecipeCommand see:
                    Book.See(RecipeGrid.FromKey(see.Key), Catalogue, Seed);
                    break;
                case RenameRecipeCommand rename:
                    Book.See(RecipeGrid.FromKey(rename.Key), Catalogue, Seed).CustomName = rename.Name.Trim();
                    break;
                case FavouriteRecipeCommand favourite:
                    Book.See(RecipeGrid.FromKey(favourite.Key), Catalogue, Seed).Favourite = favourite.On;
                    break;
            }
        }
    }

    /// <inheritdoc />
    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        Book.Write(writer);
    }

    /// <inheritdoc />
    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        Book.Read(reader);
    }

    /// <inheritdoc />
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Book.Count);
        foreach (var entry in Book.Entries)
        {
            hasher.Add(entry.Key.Length);
            hasher.Add(entry.Favourite ? 1 : 0);
        }
    }
}

/// <summary>
/// Keeps the recipe of this key in the book, naming it now if it was never seen.
/// </summary>
public sealed record SeeRecipeCommand(string Key) : SimCommand;

/// <summary>
/// Gives a recipe the player's own name ("" goes back to the made one).
/// </summary>
public sealed record RenameRecipeCommand(string Key, string Name) : SimCommand;

/// <summary>
/// Marks a recipe a favourite or not.
/// </summary>
public sealed record FavouriteRecipeCommand(string Key, bool On) : SimCommand;
