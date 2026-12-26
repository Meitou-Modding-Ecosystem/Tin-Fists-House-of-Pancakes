using HouseOfPancakes.Kitchen;
using Meitou.Simulation;

namespace HouseOfPancakes.Guests;

/// <summary>
/// One faction's restaurant (docs/house-of-pancakes.md "Multiplayer"): its Serving Menu and the pacing of its guests. In a shared game every clan
/// runs one of its own at its own Welcome stands.
/// </summary>
public sealed class Restaurant
{
    /// <summary>
    /// The faction key of a save's one restaurant from before restaurants were kept per faction: it goes to the host's faction at the first step.
    /// </summary>
    public const int Unclaimed = -1;

    /// <summary>
    /// The Serving Menu (an old save's is read before its restaurant, and put in after).
    /// </summary>
    public ServingMenu Menu { get; set; } = new();

    /// <summary>
    /// The game hour the next group may set out.
    /// </summary>
    public double NextGroupAt { get; set; }

    /// <summary>
    /// The game hour guests come again after a group left unserved; 0 while none did.
    /// </summary>
    public double PausedUntil { get; set; }

    /// <summary>
    /// The game day (<see cref="Dining.Day"/>) an outside group last set out; -1 for none. Residents dine only on a day one did.
    /// </summary>
    public int OutsideDay { get; set; } = -1;

    /// <summary>
    /// Whether the next group due goes to residents when any are free to come (set by each outside group, cleared by each residents' group).
    /// </summary>
    public bool ResidentsNext { get; set; }

    /// <summary>
    /// The groups, meals, cats and satisfaction of the last game days (written apart).
    /// </summary>
    public History History { get; } = new();

    /// <summary>
    /// Writes the pacing (the menu is written apart).
    /// </summary>
    public void WritePacing(BinaryWriter writer)
    {
        writer.Write(NextGroupAt);
        writer.Write(PausedUntil);
        writer.Write(OutsideDay);
        writer.Write(ResidentsNext);
    }

    /// <summary>
    /// Reads what <see cref="WritePacing"/> wrote.
    /// </summary>
    public void ReadPacing(BinaryReader reader)
    {
        NextGroupAt = reader.ReadDouble();
        PausedUntil = reader.ReadDouble();
        OutsideDay = reader.ReadInt32();
        ResidentsNext = reader.ReadBoolean();
    }

    /// <summary>
    /// Adds the restaurant to the state hash.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        Menu.Hash(ref hasher);
        hasher.Add(OutsideDay);
        hasher.Add(ResidentsNext);
        History.Hash(ref hasher);
    }
}
