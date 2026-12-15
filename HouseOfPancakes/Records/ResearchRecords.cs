using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// The research tree (docs/house-of-pancakes.md "Research"): Culinary Arts, then Mixology and Heat Lamps after it. All are first bench projects
/// paid in books, as the game's own Cooking is.
/// </summary>
static class ResearchRecords
{
    /// <summary>
    /// One project: its id, name, research bench level, hours, books it costs, the projects it needs, what it unlocks and its text.
    /// </summary>
    sealed record Spec(string Id, string Name, int Level, int Hours, int Books, string[] Needs, string[] Buildings, string Text);

    /// <summary>
    /// The book the game's first bench projects cost (<c>ITEM</c> Book).
    /// </summary>
    const string Book = "16855-nodes_otto1.mod";

    /// <summary>
    /// The research list the projects show in (the game's lists are Core, Crafting, Defence, Electrics, Farming, Industry, Smithing, Training).
    /// </summary>
    const string Category = "Crafting";

    /// <summary>
    /// The projects, in id order. Hours and books are the owner's numbers.
    /// </summary>
    static readonly Spec[] Specs =
    [
        new(Ids.CulinaryResearch, "Culinary Arts", 1, 5, 3, [], [Ids.Stove, Ids.ServingTable, Ids.WelcomeStand, Ids.Table2, Ids.Table4, Ids.Table6,
            Ids.Stool, Ids.SittingBox, Ids.Bench],
            "Cooking for paying guests. Unlocks the restaurant stove, the serving table, the welcome stand, the dining tables and their seats."),
        new(Ids.MixologyResearch, "Mixology", 1, 4, 3, [Ids.CulinaryResearch], [],
            "Mixing drinks worth paying for. Unlocks serving drinks."),
        new(Ids.HeatLampResearch, "Heat Lamps", 1, 4, 1, [Ids.CulinaryResearch], [Ids.HeatedServingTable],
            "Lamps that keep plated food warm. Upgrades a serving table so its dishes stay fresh twice as long."),
    ];

    /// <summary>
    /// Every project.
    /// </summary>
    public static IEnumerable<FcsRecord> Build() => Specs.Select(Project);

    /// <summary>
    /// One project: no blueprint, its books as the cost, never repeated.
    /// </summary>
    static FcsRecord Project(Spec spec)
    {
        var record = RecordKit.New(spec.Id, FcsRecordType.Research, spec.Name);
        record.Ints["level"] = spec.Level;
        record.Ints["time"] = spec.Hours;
        record.Ints["money"] = 0;
        record.Ints["repeats"] = 0;
        record.Ints["power capacity increase"] = 0;
        record.Ints["power increase"] = 0;
        record.Floats["production mult"] = 1;
        record.Floats["repeat mult"] = 1;
        record.Bools["blueprint only"] = false;
        record.Bools["is level upgrade"] = false;
        record.Strings["category"] = Category;
        record.Strings["description"] = spec.Text;

        RecordKit.Links(record, "cost", (Book, spec.Books, 0));
        RecordKit.Links(record, "requirements", [.. spec.Needs.Select(n => (n, 0, 100))]);
        RecordKit.Links(record, "enable buildings", [.. spec.Buildings.Select(b => (b, 0, 0))]);
        return record;
    }
}
