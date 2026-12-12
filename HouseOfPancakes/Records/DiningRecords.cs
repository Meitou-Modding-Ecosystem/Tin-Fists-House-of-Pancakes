using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// The dining tables (docs/house-of-pancakes.md "Dining tables"): a 2 top, a 4 top and a 6 top, each a copy of a game table for its look, with no
/// storage, in the restaurant build menu.
/// </summary>
static class DiningRecords
{
    /// <summary>
    /// A table: its id, name, the game table it copies (id and name) and its seats.
    /// </summary>
    sealed record Spec(string Id, string Name, string Model, string ModelName, int Seats);

    /// <summary>
    /// The tables, smallest first.
    /// </summary>
    static readonly Spec[] Specs =
    [
        new(Ids.Table2, "Dining Table (2 seats)", "3471-otto.mod", "Small Table", 2),
        new(Ids.Table4, "Dining Table (4 seats)", "3472-otto.mod", "Table", 4),
        new(Ids.Table6, "Dining Table (6 seats)", "900-gamedata.base", "Round table", 6),
    ];

    /// <summary>
    /// Each table's seats, by record id.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Seats { get; } = Specs.ToDictionary(s => s.Id, s => s.Seats, StringComparer.Ordinal);

    /// <summary>
    /// The tables.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase game) => Specs.Select(spec => Table(game, spec));

    /// <summary>
    /// One table: the game table's look and fields without storage or work.
    /// </summary>
    static FcsRecord Table(GameDatabase game, Spec spec)
    {
        var model = RecordKit.Model(game, FcsRecordType.Building, spec.Model, spec.ModelName);
        var record = RecordKit.Copy(model, spec.Id, spec.Name, "functionality", "upgrades to", "produces", "limit inventory");
        record.Bools["has inventory"] = false;
        RecordKit.Listed(record, $"A table that seats {spec.Seats}. The steward seats a group here when it fits, the smallest table first.");
        return record;
    }
}
