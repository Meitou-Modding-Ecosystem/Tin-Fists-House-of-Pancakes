using System.Collections.Immutable;
using Meitou.Simulation;

namespace HouseOfPancakes.Guests;

/// <summary>
/// A restaurant's day by day record of its guests (docs/house-of-pancakes.md "Performance"): for each of the last <see cref="Days"/> game days,
/// the groups that left, the meals paid for, the cats taken and the meals' satisfaction. Older days are dropped as new ones come.
/// </summary>
public sealed class History
{
    /// <summary>
    /// How many game days the record keeps, today included.
    /// </summary>
    public const int Days = 30;

    /// <summary>
    /// Each kept day, by game day (<see cref="Dining.Day"/>).
    /// </summary>
    readonly SortedDictionary<int, HistoryDay> _days = [];

    /// <summary>
    /// The kept days, oldest first.
    /// </summary>
    public IEnumerable<HistoryDay> All => _days.Values;

    /// <summary>
    /// How many days hold anything.
    /// </summary>
    public int Count => _days.Count;

    /// <summary>
    /// Notes a meal paid for on <paramref name="day"/>: <paramref name="paid"/> cats and a satisfaction of <paramref name="satisfaction"/> percent
    /// (its recipe's quality plus its service's, as its bill had them).
    /// </summary>
    public void Meal(int day, long paid, int satisfaction) =>
        Change(day, d => d with { Meals = d.Meals + 1, Income = d.Income + paid, Satisfaction = d.Satisfaction + satisfaction });

    /// <summary>
    /// Notes a group left on <paramref name="day"/>: paid in full, or <paramref name="hungry"/> with some of it unserved.
    /// </summary>
    public void Group(int day, bool hungry) =>
        Change(day, d => hungry ? d with { Hungry = d.Hungry + 1 } : d with { Groups = d.Groups + 1 });

    /// <summary>
    /// The kept days as the windows read them on <paramref name="today"/>: only those of the last <see cref="Days"/>.
    /// </summary>
    public HistoryView View(int today) => new(today, [.. _days.Values.Where(d => Kept(d.Day, today))]);

    /// <summary>
    /// Changes a day's record and drops the days older than the last <see cref="Days"/> up to it.
    /// </summary>
    void Change(int day, Func<HistoryDay, HistoryDay> change)
    {
        _days[day] = change(_days.GetValueOrDefault(day) ?? new HistoryDay(day));
        foreach (int old in _days.Keys.Where(d => d <= day - Days).ToList()) _days.Remove(old);
    }

    /// <summary>
    /// Whether <paramref name="day"/> is one of the <see cref="Days"/> up to <paramref name="today"/>.
    /// </summary>
    static bool Kept(int day, int today) => day > today - Days && day <= today;

    /// <summary>
    /// Writes the kept days.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(_days.Count);
        foreach (var day in _days.Values)
        {
            writer.Write(day.Day);
            writer.Write(day.Groups);
            writer.Write(day.Hungry);
            writer.Write(day.Meals);
            writer.Write(day.Income);
            writer.Write(day.Satisfaction);
        }
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote, in place of the kept days.
    /// </summary>
    public void Read(BinaryReader reader)
    {
        _days.Clear();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            int day = reader.ReadInt32();
            _days[day] = new HistoryDay(day, reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt64(), reader.ReadInt64());
        }
    }

    /// <summary>
    /// Adds the record to the state hash.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_days.Count);
        foreach (var day in _days.Values)
        {
            hasher.Add(day.Day);
            hasher.Add(day.Meals);
            hasher.Add(day.Income);
        }
    }
}

/// <summary>
/// One game day of a restaurant's <see cref="History"/>: <paramref name="Groups"/> that paid and left, <paramref name="Hungry"/> that left with some
/// of it unserved, the <paramref name="Meals"/> paid for, the cats they brought (<paramref name="Income"/>) and the sum of their satisfaction
/// percents (<paramref name="Satisfaction"/>).
/// </summary>
public sealed record HistoryDay(int Day, int Groups = 0, int Hungry = 0, int Meals = 0, long Income = 0, long Satisfaction = 0)
{
    /// <summary>
    /// The meals' average satisfaction, in percent; null on a day without meals.
    /// </summary>
    public double? AverageSatisfaction => Meals == 0 ? null : (double)Satisfaction / Meals;
}

/// <summary>
/// A restaurant's <see cref="History"/> as the windows read it: the game day it was made on and the kept days with anything in them, oldest first.
/// </summary>
public sealed record HistoryView(int Today, ImmutableArray<HistoryDay> Days)
{
    /// <summary>
    /// A record with nothing in it.
    /// </summary>
    public static HistoryView Empty { get; } = new(0, []);

    /// <summary>
    /// Every one of the last <see cref="History.Days"/> days up to <see cref="Today"/>, newest first, a day without guests as an empty one; none
    /// before the world's first day.
    /// </summary>
    public IEnumerable<HistoryDay> Recent()
    {
        var kept = Days.ToDictionary(d => d.Day);
        for (int day = Today; day > Today - History.Days && day >= 0; day--) yield return kept.GetValueOrDefault(day) ?? new HistoryDay(day);
    }

    /// <summary>
    /// The kept days added together (its <see cref="HistoryDay.Day"/> is <see cref="Today"/>).
    /// </summary>
    public HistoryDay Total() => new(Today, Days.Sum(d => d.Groups), Days.Sum(d => d.Hungry), Days.Sum(d => d.Meals), Days.Sum(d => d.Income),
        Days.Sum(d => d.Satisfaction));
}
