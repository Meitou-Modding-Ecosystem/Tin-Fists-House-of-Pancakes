using Meitou.Simulation;

namespace HouseOfPancakes.Network;

/// <summary>
/// The pieces the restaurant's commands and view are written with (docs/house-of-pancakes.md "Multiplayer"): ids, optional strings and
/// collections, each read back in the order it was written.
/// </summary>
public static class Wire
{
    #region Values

    /// <summary>
    /// Writes a character id.
    /// </summary>
    public static void Write(this BinaryWriter w, CharacterId id)
    {
        w.Write(id.Slot);
        w.Write(id.Generation);
    }

    /// <summary>
    /// Reads a character id.
    /// </summary>
    public static CharacterId ReadId(this BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());

    /// <summary>
    /// Writes a string that may be null.
    /// </summary>
    public static void WriteMaybe(this BinaryWriter w, string? text)
    {
        w.Write(text is not null);
        if (text is not null) w.Write(text);
    }

    /// <summary>
    /// Reads a string that may be null.
    /// </summary>
    public static string? ReadMaybe(this BinaryReader r) => r.ReadBoolean() ? r.ReadString() : null;

    /// <summary>
    /// Writes a number that may be missing.
    /// </summary>
    public static void WriteMaybe(this BinaryWriter w, double? value)
    {
        w.Write(value.HasValue);
        if (value is { } v) w.Write(v);
    }

    /// <summary>
    /// Reads a number that may be missing.
    /// </summary>
    public static double? ReadMaybeDouble(this BinaryReader r) => r.ReadBoolean() ? r.ReadDouble() : null;

    #endregion

    #region Collections

    /// <summary>
    /// Writes a list, each item by <paramref name="item"/>.
    /// </summary>
    public static void WriteList<T>(this BinaryWriter w, IReadOnlyCollection<T> items, Action<BinaryWriter, T> item)
    {
        w.Write(items.Count);
        foreach (var x in items) item(w, x);
    }

    /// <summary>
    /// Reads a list written by <see cref="WriteList{T}"/>.
    /// </summary>
    public static List<T> ReadList<T>(this BinaryReader r, Func<BinaryReader, T> item)
    {
        int count = Count(r);
        var list = new List<T>(count);
        for (int i = 0; i < count; i++) list.Add(item(r));
        return list;
    }

    /// <summary>
    /// Writes a set of character ids.
    /// </summary>
    public static void WriteIds(this BinaryWriter w, IReadOnlyCollection<CharacterId> ids) => w.WriteList(ids, static (w, id) => w.Write(id));

    /// <summary>
    /// Reads a set of character ids.
    /// </summary>
    public static HashSet<CharacterId> ReadIds(this BinaryReader r) => [.. r.ReadList(static r => r.ReadId())];

    /// <summary>
    /// Writes a dictionary, each key and value by <paramref name="key"/> and <paramref name="value"/>.
    /// </summary>
    public static void WriteMap<TKey, TValue>(this BinaryWriter w, IReadOnlyDictionary<TKey, TValue> map, Action<BinaryWriter, TKey> key,
        Action<BinaryWriter, TValue> value)
    {
        w.Write(map.Count);
        foreach (var (k, v) in map)
        {
            key(w, k);
            value(w, v);
        }
    }

    /// <summary>
    /// Reads a dictionary written by <see cref="WriteMap{TKey, TValue}"/>.
    /// </summary>
    public static Dictionary<TKey, TValue> ReadMap<TKey, TValue>(this BinaryReader r, Func<BinaryReader, TKey> key, Func<BinaryReader, TValue> value,
        IEqualityComparer<TKey>? comparer = null) where TKey : notnull
    {
        int count = Count(r);
        var map = new Dictionary<TKey, TValue>(count, comparer);
        for (int i = 0; i < count; i++)
        {
            var k = key(r);
            map[k] = value(r);
        }

        return map;
    }

    /// <summary>
    /// Most items a collection may say it holds: a longer count is a broken payload, refused rather than allocated.
    /// </summary>
    public const int MaxCount = 1 << 16;

    /// <summary>
    /// Reads a collection's count, refusing a negative or too long one.
    /// </summary>
    static int Count(BinaryReader r)
    {
        int count = r.ReadInt32();
        if (count is < 0 or > MaxCount) throw new InvalidDataException($"A collection of {count} items is not one the restaurant writes.");

        return count;
    }

    #endregion
}
