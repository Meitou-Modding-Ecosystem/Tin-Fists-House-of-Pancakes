using System.Collections.Immutable;
using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// One line of a stove's bill: a recipe and how many dishes of it the cook keeps ready in the base beyond the guests' orders (0: only to order).
/// </summary>
public sealed record BillLine(string Key, int Keep);

/// <summary>
/// Each stove's bill (docs/house-of-pancakes.md "Cooking grid"): up to <see cref="MostLines"/> recipes in the order the player added them, each
/// with its keep-ready count. Its cook works down it after the guests' orders. Saved with the kitchen.
/// </summary>
public sealed class StoveBills
{
    /// <summary>
    /// The most recipes one stove's bill holds.
    /// </summary>
    public const int MostLines = 10;

    /// <summary>
    /// The most dishes of one line a cook can be told to keep ready.
    /// </summary>
    public const int MostKeep = 20;

    /// <summary>
    /// How many dishes a new line keeps ready: none, so it is made only to order until the player raises it.
    /// </summary>
    public const int NewKeep = 0;

    /// <summary>
    /// The lines of each stove (by site id) with any.
    /// </summary>
    readonly Dictionary<string, List<BillLine>> _bills = new(StringComparer.Ordinal);

    /// <summary>
    /// How many stoves have a bill.
    /// </summary>
    public int Count => _bills.Count;

    /// <summary>
    /// A stove's lines, in order; empty when it has none.
    /// </summary>
    public IReadOnlyList<BillLine> Of(string site) => _bills.TryGetValue(site, out var lines) ? lines : [];

    /// <summary>
    /// Adds a recipe to the end of a stove's bill, or takes it off when it is on it; false when the bill is full and nothing changed.
    /// </summary>
    public bool Toggle(string site, string key)
    {
        var lines = Lines(site);
        int at = lines.FindIndex(l => l.Key == key);
        if (at >= 0) lines.RemoveAt(at);
        else if (lines.Count < MostLines) lines.Add(new BillLine(key, NewKeep));
        else return false;

        if (lines.Count == 0) _bills.Remove(site);
        return true;
    }

    /// <summary>
    /// Sets how many of a line's dish the cook keeps ready, within 0 and <see cref="MostKeep"/>; false when the recipe is not on the bill.
    /// </summary>
    public bool SetKeep(string site, string key, int keep)
    {
        if (!_bills.TryGetValue(site, out var lines)) return false;

        int at = lines.FindIndex(l => l.Key == key);
        if (at < 0) return false;

        lines[at] = lines[at] with { Keep = Math.Clamp(keep, 0, MostKeep) };
        return true;
    }

    /// <summary>
    /// Every bill as the windows read it.
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<BillLine>> View() =>
        _bills.ToImmutableDictionary(b => b.Key, b => b.Value.ToImmutableArray(), StringComparer.Ordinal);

    /// <summary>
    /// A stove's list, made when it has none.
    /// </summary>
    List<BillLine> Lines(string site)
    {
        if (_bills.TryGetValue(site, out var lines)) return lines;

        lines = [];
        _bills.Add(site, lines);
        return lines;
    }

    #region Save

    /// <summary>
    /// Writes every bill.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(_bills.Count);
        foreach (var (site, lines) in _bills.OrderBy(b => b.Key, StringComparer.Ordinal))
        {
            writer.Write(site);
            writer.Write(lines.Count);
            foreach (var line in lines)
            {
                writer.Write(line.Key);
                writer.Write(line.Keep);
            }
        }
    }

    /// <summary>
    /// Reads bills written by <see cref="Write"/>, replacing these.
    /// </summary>
    public void Read(BinaryReader reader)
    {
        _bills.Clear();
        int stoves = reader.ReadInt32();
        for (int i = 0; i < stoves; i++)
        {
            string site = reader.ReadString();
            int count = reader.ReadInt32();
            var lines = new List<BillLine>(count);
            for (int j = 0; j < count; j++) lines.Add(new BillLine(reader.ReadString(), reader.ReadInt32()));
            if (lines.Count > 0) _bills[site] = lines;
        }
    }

    /// <summary>
    /// Reads the one recipe per stove that saves before bills kept, each becoming its stove's only line, kept ready <see cref="NewKeep"/>.
    /// </summary>
    public void ReadSingle(BinaryReader reader)
    {
        _bills.Clear();
        int stoves = reader.ReadInt32();
        for (int i = 0; i < stoves; i++)
        {
            string site = reader.ReadString();
            _bills[site] = [new BillLine(RecipeGrid.FromKey(reader.ReadString()).Key, NewKeep)];
        }
    }

    #endregion
}
