using System.Collections.Immutable;
using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using Meitou.Simulation.Network;

namespace HouseOfPancakes.Network;

/// <summary>
/// How <see cref="KitchenView"/> crosses from a server to a joined player's game (docs/house-of-pancakes.md "Multiplayer"). The system publishes a
/// new view after each change and each slow step, so a view handed over again is written from the bytes of the last time.
/// </summary>
public sealed class KitchenViewCodec : ISnapshotExtraCodec<KitchenView>
{
    /// <summary>
    /// The view written last and its bytes.
    /// </summary>
    (KitchenView View, byte[] Bytes)? _last;

    public void Write(BinaryWriter writer, KitchenView view)
    {
        if (_last is not { } last || !ReferenceEquals(last.View, view)) _last = last = (view, Bytes(view));
        writer.Write(last.Bytes);
    }

    public KitchenView Read(BinaryReader r)
    {
        ulong seed = r.ReadUInt64();
        var recipes = r.ReadList(ReadRecipe).ToImmutableArray();
        var bills = r.ReadMap(static r => r.ReadString(), static r => r.ReadList(ReadLine).ToImmutableArray(), StringComparer.Ordinal);
        var menus = r.ReadMap(static r => r.ReadInt32(), ReadMenu);
        return new KitchenView(seed, recipes, bills.ToImmutableDictionary(StringComparer.Ordinal))
        {
            Menus = menus.ToImmutableSortedDictionary(),
            Host = r.ReadInt32(),
            Menu = ReadMenu(r),
            Stock = r.ReadMap(static r => r.ReadString(), ReadStock, StringComparer.Ordinal).ToImmutableDictionary(StringComparer.Ordinal),
            Waits = r.ReadMap(static r => r.ReadId(), static r => new GuestWait(r.ReadString(), r.ReadDouble())).ToImmutableDictionary(),
            Rows = r.ReadMap(static r => r.ReadString(), static r => r.ReadList(ReadRow).ToImmutableArray(), StringComparer.Ordinal)
                .ToImmutableDictionary(StringComparer.Ordinal),
            CookLines = r.ReadMap(static r => r.ReadString(), static r => r.ReadString(), StringComparer.Ordinal)
                .ToImmutableDictionary(StringComparer.Ordinal),
            Plates = [.. r.ReadList(ReadPlate)],
            TableBills = [.. r.ReadList(ReadTableBill)],
            Histories = r.ReadMap(static r => r.ReadInt32(), ReadHistory).ToImmutableSortedDictionary(),
            History = ReadHistory(r),
            Tick = r.ReadInt64(),
        };
    }

    /// <summary>
    /// The bytes of <paramref name="view"/>.
    /// </summary>
    static byte[] Bytes(KitchenView view)
    {
        using var buffer = new MemoryStream();
        using (var w = new BinaryWriter(buffer)) WriteView(w, view);
        return buffer.ToArray();
    }

    /// <summary>
    /// Writes the view, each map in key order so the same view always gives the same bytes.
    /// </summary>
    static void WriteView(BinaryWriter w, KitchenView view)
    {
        w.Write(view.Seed);
        w.WriteList(view.Recipes, WriteRecipe);
        w.WriteMap(Sorted(view.Bills), static (w, k) => w.Write(k), static (w, lines) => w.WriteList(lines, WriteLine));
        w.WriteMap(view.Menus, static (w, f) => w.Write(f), WriteMenu);
        w.Write(view.Host);
        WriteMenu(w, view.Menu);
        w.WriteMap(Sorted(view.Stock), static (w, k) => w.Write(k), static (w, stock) => w.WriteMap(Sorted(stock), static (w, k) => w.Write(k),
            static (w, n) => w.Write(n)));
        var waits = view.Waits.OrderBy(p => p.Key.Slot).ThenBy(p => p.Key.Generation).ToDictionary();
        w.WriteMap(waits, static (w, id) => w.Write(id), static (w, wait) =>
        {
            w.Write(wait.What);
            w.Write(wait.HoursLeft);
        });
        w.WriteMap(Sorted(view.Rows), static (w, k) => w.Write(k), static (w, rows) => w.WriteList(rows, WriteRow));
        w.WriteMap(Sorted(view.CookLines), static (w, k) => w.Write(k), static (w, line) => w.Write(line));
        w.WriteList(view.Plates, WritePlate);
        w.WriteList(view.TableBills, WriteTableBill);
        w.WriteMap(view.Histories, static (w, f) => w.Write(f), WriteHistory);
        WriteHistory(w, view.History);
        w.Write(view.Tick);
    }

    /// <summary>
    /// A map's pairs in ordinal key order.
    /// </summary>
    static ImmutableSortedDictionary<string, T> Sorted<T>(IReadOnlyDictionary<string, T> map) =>
        map.ToImmutableSortedDictionary(StringComparer.Ordinal);

    #region Kitchen

    static void WriteRecipe(BinaryWriter w, RecipeView recipe)
    {
        w.Write(recipe.Key);
        w.Write(recipe.Name);
        w.Write(recipe.Favourite);
        w.Write(recipe.LastOrdered);
    }

    static RecipeView ReadRecipe(BinaryReader r) => new(r.ReadString(), r.ReadString(), r.ReadBoolean(), r.ReadInt64());

    static void WriteLine(BinaryWriter w, BillLine line)
    {
        w.Write(line.Key);
        w.Write(line.Keep);
    }

    static BillLine ReadLine(BinaryReader r) => new(r.ReadString(), r.ReadInt32());

    static void WriteMenu(BinaryWriter w, MenuView menu)
    {
        w.WriteList(menu.Approved, static (w, id) => w.Write(id));
        w.WriteList(menu.Dishes, static (w, key) => w.Write(key));
        int[] numbers = [menu.OpensAt, menu.ClosesAt, menu.LargestGroup, menu.GroupsPerDay];
        foreach (int number in numbers) w.Write(number);
    }

    static MenuView ReadMenu(BinaryReader r)
    {
        var approved = ImmutableSortedSet.CreateRange(StringComparer.Ordinal, r.ReadList(static r => r.ReadString()));
        var dishes = r.ReadList(static r => r.ReadString()).ToImmutableArray();
        return new MenuView(approved, dishes, r.ReadInt32(), r.ReadInt32()) { LargestGroup = r.ReadInt32(), GroupsPerDay = r.ReadInt32() };
    }

    static ImmutableDictionary<string, int> ReadStock(BinaryReader r) =>
        r.ReadMap(static r => r.ReadString(), static r => r.ReadInt32(), StringComparer.Ordinal).ToImmutableDictionary(StringComparer.Ordinal);

    #endregion

    #region Dining

    static void WriteRow(BinaryWriter w, DiningRow row)
    {
        w.Write(row.Name);
        w.Write(row.Value);
        w.Write(row.Tooltip);
    }

    static DiningRow ReadRow(BinaryReader r) => new(r.ReadString(), r.ReadString(), r.ReadString());

    static void WritePlate(BinaryWriter w, Plate plate)
    {
        w.Write(plate.Key);
        w.Write(plate.Look);
        var m = plate.Transform;
        float[] cells = [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44];
        foreach (float cell in cells) w.Write(cell);
    }

    static Plate ReadPlate(BinaryReader r)
    {
        string key = r.ReadString(), look = r.ReadString();
        var m = new Matrix4x4(
            r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
            r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
            r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
            r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        return new Plate(key, look, m);
    }

    static void WriteTableBill(BinaryWriter w, TableBill bill)
    {
        w.Write(bill.At.X);
        w.Write(bill.At.Y);
        w.Write(bill.At.Z);
        w.Write(bill.Worth);
    }

    static TableBill ReadTableBill(BinaryReader r) => new(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadInt64());

    static void WriteHistory(BinaryWriter w, HistoryView history)
    {
        w.Write(history.Today);
        w.WriteList(history.Days, static (w, day) =>
        {
            w.Write(day.Day);
            w.Write(day.Groups);
            w.Write(day.Hungry);
            w.Write(day.Meals);
            w.Write(day.Income);
            w.Write(day.Satisfaction);
        });
    }

    static HistoryView ReadHistory(BinaryReader r)
    {
        int today = r.ReadInt32();
        var days = r.ReadList(static r => new HistoryDay(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt64(), r.ReadInt64()));
        return new HistoryView(today, [.. days]);
    }

    #endregion
}
