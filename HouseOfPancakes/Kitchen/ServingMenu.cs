using System.Collections.Immutable;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// The Serving Menu the Welcome stand sets (docs/house-of-pancakes.md "Welcome stand"): the ingredients approved for cooking, the dishes guests
/// order from (at most <see cref="MaxDishes"/>), the opening hours and the largest guest group let in. Saved with the recipe book.
/// </summary>
public sealed class ServingMenu
{
    /// <summary>
    /// The most dishes the menu holds.
    /// </summary>
    public const int MaxDishes = 6;

    /// <summary>
    /// The fewest dishes the menu needs before guests come.
    /// </summary>
    public const int MinDishes = 2;

    /// <summary>
    /// A day's hours.
    /// </summary>
    public const int DayHours = 24;

    /// <summary>
    /// The smallest and largest guest group (the tables seat 2 to 6).
    /// </summary>
    public const int FewestGuests = 2, MostGuests = 6;

    /// <summary>
    /// The groups a day a new save sends (a group every 6 hours when open all day), and the most the stand can be set to.
    /// </summary>
    public const int DefaultGroupsPerDay = 4, MostGroupsPerDay = 12;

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
    /// The largest group of guests the restaurant lets in (<see cref="FewestGuests"/> to <see cref="MostGuests"/>).
    /// </summary>
    public int LargestGroup { get; private set; } = MostGuests;

    /// <summary>
    /// The guest groups sent each day, spread evenly over the open hours (0 for none).
    /// </summary>
    public int GroupsPerDay { get; private set; } = DefaultGroupsPerDay;

    /// <summary>
    /// The hours a day the restaurant is open.
    /// </summary>
    public int OpenHours => OpensAt == ClosesAt % DayHours ? DayHours : (ClosesAt - OpensAt + DayHours) % DayHours;

    /// <summary>
    /// The game hours between two groups: the open hours shared evenly among the day's groups; infinite with none.
    /// </summary>
    public double HoursBetweenGroups => GroupsPerDay > 0 ? (double)OpenHours / GroupsPerDay : double.PositiveInfinity;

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
    /// The dish of <paramref name="dishes"/> (other than <paramref name="key"/>) of the same shape as <paramref name="key"/>; null for none. The menu
    /// holds one dish of each shape.
    /// </summary>
    public static string? SameShape(IEnumerable<string> dishes, string key, IngredientCatalogue catalogue)
    {
        var grid = RecipeGrid.FromKey(key);
        var shape = DishShapes.Of(grid, catalogue);
        return dishes.FirstOrDefault(d => d != grid.Key && DishShapes.Of(RecipeGrid.FromKey(d), catalogue) == shape);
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
    /// Sets the largest group let in, kept within <see cref="FewestGuests"/> to <see cref="MostGuests"/>.
    /// </summary>
    public void SetLargestGroup(int guests) => LargestGroup = Math.Clamp(guests, FewestGuests, MostGuests);

    /// <summary>
    /// Sets the groups sent each day, kept within 0 to <see cref="MostGroupsPerDay"/>.
    /// </summary>
    public void SetGroupsPerDay(int groups) => GroupsPerDay = Math.Clamp(groups, 0, MostGroupsPerDay);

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
    public MenuView View() =>
        new(ImmutableSortedSet.CreateRange(StringComparer.Ordinal, _approved), [.. _dishes], OpensAt, ClosesAt)
        {
            LargestGroup = LargestGroup,
            GroupsPerDay = GroupsPerDay,
        };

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
        writer.Write((byte)LargestGroup);
        writer.Write((byte)GroupsPerDay);
    }

    /// <summary>
    /// Reads a menu written by <see cref="Write"/>; one from before the group limit (<paramref name="group"/> false) lets in the largest groups,
    /// and one from before groups a day (<paramref name="perDay"/> false) sends <see cref="DefaultGroupsPerDay"/>.
    /// </summary>
    public void Read(BinaryReader reader, bool group = true, bool perDay = true)
    {
        _approved.Clear();
        int approved = reader.ReadInt32();
        for (int i = 0; i < approved; i++) _approved.Add(reader.ReadString());

        _dishes.Clear();
        int dishes = reader.ReadInt32();
        for (int i = 0; i < dishes; i++) _dishes.Add(reader.ReadString());

        SetHours(reader.ReadByte(), reader.ReadByte());
        SetLargestGroup(group ? reader.ReadByte() : MostGuests);
        SetGroupsPerDay(perDay ? reader.ReadByte() : DefaultGroupsPerDay);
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
        hasher.Add(LargestGroup);
        hasher.Add(GroupsPerDay);
    }

    #endregion
}

/// <summary>
/// The Serving Menu as the windows read it.
/// </summary>
public sealed record MenuView(ImmutableSortedSet<string> Approved, ImmutableArray<string> Dishes, int OpensAt, int ClosesAt)
{
    /// <summary>
    /// The largest group of guests let in.
    /// </summary>
    public int LargestGroup { get; init; } = ServingMenu.MostGuests;

    /// <summary>
    /// The guest groups sent each day.
    /// </summary>
    public int GroupsPerDay { get; init; } = ServingMenu.DefaultGroupsPerDay;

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

/// <summary>
/// Sets the largest group of guests the restaurant lets in.
/// </summary>
public sealed record LargestGroupCommand(int Guests) : SimCommand;

/// <summary>
/// Sets the guest groups sent each day.
/// </summary>
public sealed record GroupsPerDayCommand(int Groups) : SimCommand;
