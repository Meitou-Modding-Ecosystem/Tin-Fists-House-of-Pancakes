namespace HouseOfPancakes.Guests;

/// <summary>
/// What guests and servers say over their heads (docs/house-of-pancakes.md "Service"). Written for the mod: plain speech, no dashes or semicolons.
/// English only: the engine has no translation catalog for mods yet.
/// </summary>
public static class GuestLines
{
    /// <summary>
    /// How a guest orders, {0} the dish.
    /// </summary>
    static readonly string[] Orders =
    [
        "I'll have the {0}.",
        "The {0} for me.",
        "Bring me the {0}, and don't take all day.",
        "I want the {0}.",
        "What's a {0}? Never mind, I'll take it.",
        "One {0}. I'm starving.",
    ];

    /// <summary>
    /// What a guest says paying the bill.
    /// </summary>
    public static readonly string Paying = "Good food. Here, keep the change.";

    /// <summary>
    /// What a guest says leaving hungry.
    /// </summary>
    public static readonly string Leaving = "We've waited long enough. We're going.";

    /// <summary>
    /// A guest's order line, picked by its lasting id.
    /// </summary>
    public static string Ordering(string dish, ulong who) => string.Format(Orders[(int)(who % (ulong)Orders.Length)], dish);

    /// <summary>
    /// The server calling a table's order at the stove, {0} the dishes.
    /// </summary>
    public static string Call(string dishes) => $"Order in! {dishes}.";
}
