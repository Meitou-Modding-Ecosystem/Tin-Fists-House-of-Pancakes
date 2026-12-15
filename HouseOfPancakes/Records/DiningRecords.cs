using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// The dining tables (docs/house-of-pancakes.md "Dining tables"): a 2 top, a 4 top and a 6 top, each on its own model or a game table's look,
/// with no storage, in the restaurant build menu. Each works as the game's tables do, so a stool near it faces it.
/// </summary>
static class DiningRecords
{
    /// <summary>
    /// A table: its id, name, the game table it stands in for (id and name), its seats and its own model's building (null for none yet).
    /// </summary>
    sealed record Spec(string Id, string Name, string Model, string ModelName, int Seats, string? Look = null);

    /// <summary>
    /// The game's <c>table</c> functionality (function 16, BF_TABLE): the game's tables', which a chair of the <c>chair</c> kind (Stool, Sitting
    /// Box) turns its sitter to (engine docs/game/ai-tasks.md "Seat facing").
    /// </summary>
    public const string TableFunction = "14498-gamedata.base";

    /// <summary>
    /// The tables, smallest first.
    /// </summary>
    static readonly Spec[] Specs =
    [
        new(Ids.Table2, "Dining Table (2 seats)", "3471-otto.mod", "Small Table", 2, Ids.Table2Look),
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
    public static IEnumerable<FcsRecord> Build(GameDatabase game) => [.. Specs.Select(spec => Table(game, spec)), .. SeatSpecs.Select(spec => Seat(game, spec))];

    /// <summary>
    /// A restaurant seat: its id, name and the game seat it copies (id and name).
    /// </summary>
    sealed record SeatSpec(string Id, string Name, string Model, string ModelName);

    /// <summary>
    /// The restaurant's seats.
    /// </summary>
    static readonly SeatSpec[] SeatSpecs =
    [
        new(Ids.Stool, "Restaurant Stool", "3468-otto.mod", "Stool"),
        new(Ids.SittingBox, "Restaurant Sitting Box", "16858-nodes_otto1.mod", "Sitting Box"),
        new(Ids.Bench, "Restaurant Bench", "3461-otto.mod", "Bench"),
    ];

    /// <summary>
    /// The restaurant seats' record ids.
    /// </summary>
    public static IReadOnlySet<string> SeatIds { get; } = SeatSpecs.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// One restaurant seat: the game seat's look, cost and chair, kept for the restaurant's guests and squad meals.
    /// </summary>
    static FcsRecord Seat(GameDatabase game, SeatSpec spec)
    {
        var record = RecordKit.Copy(RecordKit.Model(game, FcsRecordType.Building, spec.Model, spec.ModelName), spec.Id, spec.Name, "upgrades to");
        RecordKit.Listed(record, "A seat for the restaurant's guests at a dining table. Idle townsfolk leave it alone.");
        return record;
    }

    /// <summary>
    /// One table: its own model or the game table's look, at the game table's cost, a table and nothing more (no storage).
    /// </summary>
    static FcsRecord Table(GameDatabase game, Spec spec)
    {
        var standIn = RecordKit.Model(game, FcsRecordType.Building, spec.Model, spec.ModelName);
        string[] skip = ["functionality", "upgrades to", "produces", "limit inventory"];
        var record = spec.Look is { } look
            ? RecordKit.OnOwnLook(game, look, standIn, spec.Id, spec.Name, skip)
            : RecordKit.Copy(standIn, spec.Id, spec.Name, skip);
        record.Bools["has inventory"] = false;
        RecordKit.Links(record, "functionality", (TableFunction, 0, 0));
        RecordKit.Listed(record, $"A table that seats {spec.Seats}. The steward seats a group here when it fits, the smallest table first.");
        return record;
    }
}
