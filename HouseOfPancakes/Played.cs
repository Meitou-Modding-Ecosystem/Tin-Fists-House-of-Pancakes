using Meitou.Simulation;

namespace HouseOfPancakes;

/// <summary>
/// Who plays (docs/house-of-pancakes.md "Multiplayer"): in a shared game every clan is a faction of its own (the engine's <c>PlayerRoster</c>), so
/// "the player's" stand, table or cook is one of any faction a human plays, and money goes to that faction, never only to the host's.
/// </summary>
public static class Played
{
    /// <summary>
    /// Whether a human plays <paramref name="faction"/>: the host's faction or any clan's.
    /// </summary>
    public static bool Faction(World world, int faction) =>
        faction >= 0 && (faction == world.Player.Faction || world.Players.Of(faction) is not null);

    /// <summary>
    /// The money of a played faction.
    /// </summary>
    public static long Money(World world, int faction) =>
        world.Players.Of(faction) is { } played ? played.Money : faction == world.Player.Faction ? world.Player.Money : 0;

    /// <summary>
    /// Pays <paramref name="cats"/> to a played faction (a negative amount takes them); nothing for a faction no human plays.
    /// </summary>
    public static void Pay(World world, int faction, long cats)
    {
        if (world.Players.Of(faction) is { } played) played.Money += cats;
        else if (faction >= 0 && faction == world.Player.Faction) world.Player.Money += cats;
    }

    /// <summary>
    /// Posts <paramref name="message"/> to a played faction only (the host's: the world's own message list); nothing for a faction no human plays.
    /// </summary>
    public static void Post(World world, int faction, string message)
    {
        if (faction >= 0 && faction == world.Player.Faction) world.Post(message);
        else if (world.Players.Of(faction) is { } played) world.Post(played, message);
    }
}
