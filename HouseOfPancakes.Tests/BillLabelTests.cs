using System.Numerics;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The bill over a table (docs/house-of-pancakes.md "Bills"): what the orders are worth from the first order until the group pays, and the sum
/// floating up over the table when it does.
/// </summary>
public sealed class BillLabelTests
{
    static readonly RecipeGrid Pancake = Grid([Bread, Egg, null], Empty, Empty);
    static readonly RecipeGrid Stew = Grid([Meat, Water, null], Empty, Empty);

    [Fact]
    public void A_table_shows_no_bill_before_anyone_orders()
    {
        var rig = new DiningRig();
        rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));

        Assert.Empty(rig.Dining.OpenBills(rig.World));
    }

    [Fact]
    public void A_tables_bill_is_its_orders_full_worth_from_the_first_order()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Seated(2, table);
        var guests = rig.Members(party);
        DiningRig.Order(guests[0], Pancake.Key, rig.World.GameHours);

        var (onlyTable, worth) = Assert.Single(rig.Dining.OpenBills(rig.World));
        Assert.Same(table, onlyTable);
        Assert.Equal(DishValue.Worth(Pancake, Catalogue), worth);

        DiningRig.Order(guests[1], Stew.Key, rig.World.GameHours);

        Assert.Equal(DishValue.Worth(Pancake, Catalogue) + DishValue.Worth(Stew, Catalogue), Assert.Single(rig.Dining.OpenBills(rig.World)).Worth);
    }

    [Fact]
    public void Paying_floats_the_sum_over_the_table_and_ends_its_bill()
    {
        var rig = new DiningRig();
        rig.World.Floaters = new();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Seated(2, table);
        foreach (var guest in rig.Members(party))
        {
            DiningRig.Order(guest, Pancake.Key, rig.World.GameHours);
            Assert.True(rig.Dining.Serve(rig.World, guest.Who.Value, DiningRig.Dish(Pancake, rig.World.GameHours)));
            guest.EatenAt = rig.World.Tick;
        }

        rig.Step();

        rig.Dining.Settle(rig.World, party);

        Assert.True(rig.World.Player.Money > 0);
        Assert.True(rig.World.Floaters.TryDequeue(out var floater));
        Assert.Equal((FloaterKind.Price, CharacterId.None, table.Position), (floater.Kind, floater.Target, floater.Position));
        Assert.Equal(rig.World.Player.Money.ToString(System.Globalization.CultureInfo.InvariantCulture), floater.Part);
        Assert.Empty(rig.Dining.OpenBills(rig.World));
    }

    [Fact]
    public void A_label_sits_over_its_table_and_none_behind_the_camera()
    {
        TableBill shown = new(new Vector3(10, 0, 0), 1234), behind = new(new Vector3(-10, 0, 0), 50);

        var labels = BillLabels.Place([shown, behind], at => at.X > 0 ? new Vector2(at.X, at.Y) : null);

        var (text, point) = Assert.Single(labels);
        Assert.Equal("Bill c.1,234", text);
        Assert.Equal(new Vector2(10, BillLabels.Height), point);
    }
}
