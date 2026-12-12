using System.Numerics;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The Serve Tables job (docs/house-of-pancakes.md "Server"): which errand a free server picks, and the 100 m it serves.
/// </summary>
public sealed class ServerTests
{
    [Fact]
    public void A_free_server_goes_to_take_a_seated_groups_orders()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Seated(2, table);
        var server = rig.Server(table);

        rig.StepServers();

        var errand = rig.Servers.ErrandOf(server);
        Assert.Equal((ServerWork.Orders, party.Tag), (errand?.Work, errand?.Party));
        Assert.Equal(1, rig.Servers.OnDuty);
    }

    [Fact]
    public void A_server_brings_a_bill_before_taking_new_orders()
    {
        var rig = new DiningRig();
        var first = rig.Site("first", Ids.Table2, new Vector3(100, 0, 0));
        var second = rig.Site("second", Ids.Table2, new Vector3(-100, 0, 0));
        rig.Seated(2, first);
        var eaten = rig.Seated(2, second);
        foreach (var guest in rig.Members(eaten))
        {
            DiningRig.Order(guest, "bread", rig.World.GameHours);
            guest.Phase = GuestPhase.Eaten;
        }

        var server = rig.Server(first);

        rig.StepServers();

        var errand = rig.Servers.ErrandOf(server);
        Assert.Equal((ServerWork.Bill, eaten.Tag), (errand?.Work, errand?.Party));
    }

    [Fact]
    public void A_server_leaves_tables_past_100_metres_to_others()
    {
        var rig = new DiningRig();
        var near = rig.Site("near", Ids.Table2, new Vector3(100, 0, 0));
        rig.Seated(2, rig.Site("far", Ids.Table2, new Vector3(100 + Seating.Reach + 1, 0, 0)));
        var server = rig.Server(near);

        rig.StepServers();

        Assert.Null(rig.Servers.ErrandOf(server));
    }

    [Fact]
    public void Two_servers_never_take_the_same_groups_orders()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Seated(2, table);
        var first = rig.Server(table);
        var second = rig.Server(table);

        rig.StepServers();

        Assert.NotNull(rig.Servers.ErrandOf(first));
        Assert.Null(rig.Servers.ErrandOf(second));
    }
}
