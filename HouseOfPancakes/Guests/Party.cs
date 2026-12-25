using Meitou.Simulation;

namespace HouseOfPancakes.Guests;

/// <summary>
/// Where a guest's visit stands.
/// </summary>
public enum GuestPhase : byte
{
    /// <summary>
    /// Walking to the Welcome stand, or waiting there to be seated.
    /// </summary>
    Arriving,

    /// <summary>
    /// Seated: walking to its seat, or sitting at the table waiting to order.
    /// </summary>
    Seated,

    /// <summary>
    /// Leaving with its group.
    /// </summary>
    Done,

    /// <summary>
    /// Ordered, waiting for its dish.
    /// </summary>
    Ordered,

    /// <summary>
    /// Eating its dish.
    /// </summary>
    Eating,

    /// <summary>
    /// Has eaten, waiting for the server to bring the bill.
    /// </summary>
    Eaten,
}

/// <summary>
/// A group of guests the restaurant sent for: its platoon's tag (<c>Platoon.ModTag</c>, saved by the game, how the group finds its platoon after a
/// load), its kind, the Welcome stand it comes to, the table it was seated at and when things happened to it.
/// </summary>
public sealed class Party
{
    /// <summary>
    /// The platoon's tag.
    /// </summary>
    public required string Tag { get; init; }

    /// <summary>
    /// Its kind's key (<see cref="GuestKinds"/>).
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// The Welcome stand's site id.
    /// </summary>
    public required string Stand { get; init; }

    /// <summary>
    /// The game hour it was sent.
    /// </summary>
    public required double SentAt { get; init; }

    /// <summary>
    /// The faction whose restaurant the group eats at, which it pays (<see cref="Restaurant.Unclaimed"/> in an old save, until the first step).
    /// </summary>
    public int Owner { get; set; } = Restaurant.Unclaimed;

    /// <summary>
    /// Whether its members are guests yet (they are once its platoon loads).
    /// </summary>
    public bool Enlisted { get; set; }

    /// <summary>
    /// The game hour its first member reached the Welcome stand; NaN before.
    /// </summary>
    public double ArrivedAt { get; set; } = double.NaN;

    /// <summary>
    /// The dining table's site id once seated; null before.
    /// </summary>
    public string? Table { get; set; }

    /// <summary>
    /// The game hour it was seated; NaN before.
    /// </summary>
    public double SeatedAt { get; set; } = double.NaN;

    /// <summary>
    /// Whether it waited longer than <see cref="Dining.SeatWait"/> at the stand before it was seated (lowers its tip).
    /// </summary>
    public bool WaitedLong => !double.IsNaN(SeatedAt) && SeatedAt - ArrivedAt > Dining.SeatWait;
}

/// <summary>
/// One guest: who, its group, its place in the group (where it waits at the stand and which seat it takes) and where its visit stands.
/// </summary>
public sealed class Guest
{
    /// <summary>
    /// The guest's lasting id.
    /// </summary>
    public required LastingId Who { get; init; }

    /// <summary>
    /// Its group's tag.
    /// </summary>
    public required string Party { get; init; }

    /// <summary>
    /// Its place in the group, from 0: its spot in the queue at the stand and its seat at the table.
    /// </summary>
    public required int Place { get; init; }

    /// <summary>
    /// The game chair it sits on at its table (<see cref="Chairs"/>); null for none: it sits on the floor at <see cref="Spot"/>.
    /// </summary>
    public string? Chair { get; set; }

    /// <summary>
    /// The table's floor seat it sits at without a chair; its <see cref="Place"/> until it is seated.
    /// </summary>
    public int Spot
    {
        get => _spot < 0 ? Place : _spot;
        set => _spot = value;
    }

    /// <summary>
    /// The floor seat it was given; -1 for none.
    /// </summary>
    int _spot = -1;

    /// <summary>
    /// Where its visit stands.
    /// </summary>
    public GuestPhase Phase { get; set; }

    /// <summary>
    /// Whether it sits at its table (not saved: a loaded guest sits down again).
    /// </summary>
    public bool Sitting { get; set; }

    /// <summary>
    /// How many sit orders its chair has had since it last sat on it (not saved; <see cref="Dining.ChairTries"/>).
    /// </summary>
    public int ChairMisses { get; set; }

    /// <summary>
    /// The tick it is ready to order, 10 to 30 seconds after it first sat down; -1 before it sat.
    /// </summary>
    public long ReadyAt { get; set; } = -1;

    /// <summary>
    /// The recipe key it ordered; null before.
    /// </summary>
    public string? Order { get; set; }

    /// <summary>
    /// The game hour it ordered; NaN before.
    /// </summary>
    public double OrderedAt { get; set; } = double.NaN;

    /// <summary>
    /// The game hour its dish came; NaN before.
    /// </summary>
    public double ServedAt { get; set; } = double.NaN;

    /// <summary>
    /// Whether its dish was cooked within <see cref="Bills.FreshHours"/> of coming to the table.
    /// </summary>
    public bool Fresh { get; set; }

    /// <summary>
    /// The tick it finishes eating; -1 before it started.
    /// </summary>
    public long EatenAt { get; set; } = -1;
}

/// <summary>
/// The order groups were sent in: by the serial their tag ends with (<c>house.of.pancakes.guests.9</c> before <c>.residents.10</c>), then by tag.
/// </summary>
public sealed class PartyOrder : IComparer<string>
{
    /// <summary>
    /// The one comparer.
    /// </summary>
    public static PartyOrder Instance { get; } = new();

    /// <inheritdoc />
    public int Compare(string? x, string? y)
    {
        int bySerial = SerialOf(x).CompareTo(SerialOf(y));
        return bySerial != 0 ? bySerial : StringComparer.Ordinal.Compare(x, y);
    }

    /// <summary>
    /// The serial a tag ends with; -1 for none.
    /// </summary>
    public static long SerialOf(string? tag)
    {
        if (tag is null) return -1;

        int dot = tag.LastIndexOf('.');
        return long.TryParse(tag.AsSpan(dot + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long serial)
            ? serial
            : -1;
    }
}
