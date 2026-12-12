using System.Collections.Immutable;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The Serving Menu the Welcome stand sets (docs/house-of-pancakes.md "Welcome stand"): the ingredients approved for cooking, the dishes guests
/// order from (at most <see cref="MaxDishes"/>) and the opening hours. Saved with the recipe book.
/// </summary>
public sealed class ServingMenu
{
    /// <summary>
    /// The most dishes the menu holds.
    /// </summary>
    public const int MaxDishes = 6;

    /// <summary>
    /// A day's hours.
    /// </summary>
    public const int DayHours = 24;

    /// <summary>
    /// The approved ingredients' ids.
    /// </summary>
    readonly SortedSet<string> _approved = new(StringComparer.Ordinal);

    /// <summary>
    /// The menu's recipe keys, in the order they were added.
    /// </summary>
    readonly List<string> _dishes = [];

    /// <summary>
    /// The hour of the day the restaurant opens (0 to 23).
    /// </summary>
    public int OpensAt { get; private set; }

    /// <summary>
    /// The hour of the day it closes (1 to 24); opening and closing at the same hour, or 0 to 24, is open all day.
    /// </summary>
    public int ClosesAt { get; private set; } = DayHours;

    /// <summary>
    /// The approved ingredients' ids.
    /// </summary>
    public IReadOnlySet<string> Approved => _approved;

    /// <summary>
    /// The menu's recipe keys.
    /// </summary>
    public IReadOnlyList<string> Dishes => _dishes;

    /// <summary>
    /// Approves an ingredient, or takes it off.
    /// </summary>
    public void Approve(string ingredient, bool on)
    {
        if (on) _approved.Add(ingredient);
        else _approved.Remove(ingredient);
    }

    /// <summary>
    /// Puts a recipe on the menu, or takes it off; false when the menu is already full.
    /// </summary>
    public bool Offer(string key, bool on)
    {
        if (!on) return _dishes.Remove(key);
        if (_dishes.Contains(key)) return true;
        if (_dishes.Count >= MaxDishes) return false;

        _dishes.Add(key);
        return true;
    }

    /// <summary>
    /// Sets the opening hours, each kept within the day.
    /// </summary>
    public void SetHours(int opens, int closes)
    {
        OpensAt = Math.Clamp(opens, 0, DayHours - 1);
        ClosesAt = Math.Clamp(closes, 1, DayHours);
    }

    /// <summary>
    /// Whether the restaurant is open at a time of day (hours from midnight); hours that pass midnight wrap round.
    /// </summary>
    public bool IsOpen(double hourOfDay)
    {
        if (OpensAt == ClosesAt % DayHours) return true;

        double hour = hourOfDay % DayHours;
        return OpensAt < ClosesAt ? hour >= OpensAt && hour < ClosesAt : hour >= OpensAt || hour < ClosesAt;
    }

    /// <summary>
    /// The menu as the windows read it.
    /// </summary>
    public MenuView View() => new(ImmutableSortedSet.CreateRange(StringComparer.Ordinal, _approved), [.. _dishes], OpensAt, ClosesAt);

    #region Save

    /// <summary>
    /// Writes the menu.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(_approved.Count);
        foreach (string id in _approved) writer.Write(id);

        writer.Write(_dishes.Count);
        foreach (string key in _dishes) writer.Write(key);

        writer.Write((byte)OpensAt);
        writer.Write((byte)ClosesAt);
    }

    /// <summary>
    /// Reads a menu written by <see cref="Write"/>.
    /// </summary>
    public void Read(BinaryReader reader)
    {
        _approved.Clear();
        int approved = reader.ReadInt32();
        for (int i = 0; i < approved; i++) _approved.Add(reader.ReadString());

        _dishes.Clear();
        int dishes = reader.ReadInt32();
        for (int i = 0; i < dishes; i++) _dishes.Add(reader.ReadString());

        SetHours(reader.ReadByte(), reader.ReadByte());
    }

    /// <summary>
    /// Adds the menu to the state hash.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_approved.Count);
        hasher.Add(_dishes.Count);
        hasher.Add(OpensAt);
        hasher.Add(ClosesAt);
    }

    #endregion
}

/// <summary>
/// The Serving Menu as the windows read it.
/// </summary>
public sealed record MenuView(ImmutableSortedSet<string> Approved, ImmutableArray<string> Dishes, int OpensAt, int ClosesAt)
{
    /// <summary>
    /// The menu of a new save: nothing approved, no dishes, open all day.
    /// </summary>
    public static MenuView Empty { get; } = new(ImmutableSortedSet.Create<string>(StringComparer.Ordinal), [], 0, ServingMenu.DayHours);
}

/// <summary>
/// Approves an ingredient for the Serving Menu, or takes it off.
/// </summary>
public sealed record ApproveIngredientCommand(string Ingredient, bool On) : SimCommand;

/// <summary>
/// Puts a recipe on the Serving Menu, or takes it off.
/// </summary>
public sealed record OfferDishCommand(string Key, bool On) : SimCommand;

/// <summary>
/// Sets the restaurant's opening hours.
/// </summary>
public sealed record OpeningHoursCommand(int OpensAt, int ClosesAt) : SimCommand;
