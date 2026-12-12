using HouseOfPancakes.Cooking;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The pieces that count as decorations round a dining table (docs/house-of-pancakes.md "Bills"), by record id: Bathhouse's, which are every piece
/// of its build menu whose text starts "Decoration:" (by id only, no assembly reference), and every building unlocked by a research project named
/// <see cref="HouseplantsResearch"/> in the loaded data (Universal Wasteland Expansion's houseplants; nothing when it is not loaded).
/// </summary>
public sealed class Decorations
{
    /// <summary>
    /// Bathhouse's decorations.
    /// </summary>
    public static readonly IReadOnlySet<string> Bathhouse = new HashSet<string>(StringComparer.Ordinal)
    {
        "57-Bathhouse.mod", "60-Bathhouse.mod", "61-Bathhouse.mod", "62-Bathhouse.mod", "63-Bathhouse.mod", "64-Bathhouse.mod", "65-Bathhouse.mod",
        "100-Bathhouse.mod", "101-Bathhouse.mod", "102-Bathhouse.mod", "103-Bathhouse.mod",
    };

    /// <summary>
    /// The name of Universal Wasteland Expansion's research whose unlocks are decorations (matched trimmed, any case).
    /// </summary>
    public const string HouseplantsResearch = "Interior Decorating Items and Houseplants";

    /// <summary>
    /// Bathhouse's decorations alone, for a world without loaded data (tests).
    /// </summary>
    public static readonly Decorations Default = new(Bathhouse);

    /// <summary>
    /// The record ids that count.
    /// </summary>
    public IReadOnlySet<string> Ids { get; }

    /// <summary>
    /// The decorations of these record ids.
    /// </summary>
    public Decorations(IEnumerable<string> ids) => Ids = new HashSet<string>(ids, StringComparer.Ordinal);

    /// <summary>
    /// Bathhouse's decorations and the buildings the houseplants research of the loaded data unlocks.
    /// </summary>
    public static Decorations From(GameDatabase data) => new(Bathhouse.Concat(Unlocks(data, HouseplantsResearch)));

    /// <summary>
    /// The buildings unlocked (<c>enable buildings</c>) by every research project of this name.
    /// </summary>
    public static IEnumerable<string> Unlocks(GameDatabase data, string research) =>
        data.OfType(FcsRecordType.Research)
            .Where(r => string.Equals(r.Name.Trim(), research, StringComparison.OrdinalIgnoreCase))
            .SelectMany(r => r.GetReferences("enable buildings"))
            .Select(reference => reference.TargetStringId);

    /// <summary>
    /// The finished decorations within 100 m of a table.
    /// </summary>
    public int Near(World world, BuildSite table) =>
        world.Buildings.All.Count(s => Ids.Contains(s.Record) && s.Complete && !s.Destroyed
            && Base.Flat(s.Position, table.Position) <= Seating.Reach);
}
