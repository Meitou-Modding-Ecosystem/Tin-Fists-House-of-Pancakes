using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Guests and the steward (docs/house-of-pancakes.md "Guests", "Steward", "Dining tables"): which table a group gets, where seats and waiting
/// spots are, a group noted as arrived, seated only by a free steward, sent away after four hours with the three day pause, and saved.
/// </summary>
public sealed class GuestTests
{
    [Fact]
    public void A_group_gets_the_smallest_free_table_that_seats_it()
    {
        var rig = new DiningRig();
        rig.Site("six", Ids.Table6, new Vector3(100, 0, 0));
        rig.Site("four", Ids.Table4, new Vector3(300, 0, 0));
        rig.Site("two", Ids.Table2, new Vector3(50, 0, 0));

        Assert.Equal("two", Seating.FreeTable(rig.World, rig.Stand, 2, new HashSet<string>())?.Id);
        Assert.Equal("four", Seating.FreeTable(rig.World, rig.Stand, 3, new HashSet<string>())?.Id);
        Assert.Equal("six", Seating.FreeTable(rig.World, rig.Stand, 3, new HashSet<string> { "four" })?.Id);
        Assert.Null(Seating.FreeTable(rig.World, rig.Stand, 6, new HashSet<string> { "six" }));
    }

    [Fact]
    public void A_table_past_100_metres_from_the_stand_takes_none_of_its_guests()
    {
        var rig = new DiningRig();
        rig.Site("far", Ids.Table6, new Vector3(Seating.Reach + 1, 0, 0));

        Assert.Null(Seating.FreeTable(rig.World, rig.Stand, 2, new HashSet<string>()));
        Assert.Equal(0, Seating.MostSeats(rig.World, rig.Stand));
    }

    [Fact]
    public void Seats_go_round_the_table_from_its_front_and_face_it()
    {
        var rig = new DiningRig();
        var table = rig.Site("four", Ids.Table4, new Vector3(100, 0, 100));
        var seating = new Seating();

        var seats = Enumerable.Range(0, 4).Select(s => seating.SeatAt(rig.World, table, s)).ToList();

        Assert.Equal(new Vector3(100, 0, 100 + Seating.Unmeasured), seats[0]);
        Assert.Equal(4, seats.Distinct().Count());
        Assert.All(seats, s => Assert.Equal(Seating.Unmeasured, Base.Flat(s, table.Position), 3));
        Assert.Equal(MathF.PI, MathF.Abs(Seating.FacingTable(table, seats[0])), 3);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(9)]
    public void A_group_is_two_to_the_cap(int cap)
    {
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        var sizes = Enumerable.Range(0, 200).Select(serial => Arrivals.Roll(world, serial, default, cap)).ToHashSet();

        Assert.All(sizes, size => Assert.InRange(size, GuestRecords.FewestMembers, Math.Min(cap, GuestRecords.MostMembers)));
        Assert.Contains(Math.Min(cap, GuestRecords.MostMembers), sizes);
    }

    [Fact]
    public void A_group_waits_side_by_side_in_front_of_the_stand()
    {
        var stand = new BuildSite { Id = "stand", Record = Ids.WelcomeStand, Materials = [], Position = Vector3.Zero };

        var spots = Enumerable.Range(0, 3).Select(place => Arrivals.WaitSpot(stand, place, 3)).ToList();

        Assert.Equal(new Vector3(0, 0, Arrivals.Queue), spots[1]);
        Assert.Equal(-spots[0].X, spots[2].X, 3);
    }

    [Fact]
    public void A_group_is_noted_as_arrived_when_it_reaches_the_stand()
    {
        var rig = new DiningRig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);

        rig.Step();

        Assert.Equal(rig.World.GameHours, party.ArrivedAt);
        Assert.Null(party.Table);
    }

    [Fact]
    public void Without_a_steward_a_group_waits_at_the_stand()
    {
        var rig = new DiningRig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);

        rig.Step();
        rig.Step();

        Assert.Null(party.Table);
        Assert.All(rig.Dining.Guests, g => Assert.Equal(GuestPhase.Arriving, g.Phase));
        Assert.Equal("Waiting for a table", rig.Dining.Waits(rig.World).Values.First().Label);
    }

    [Fact]
    public void The_steward_seats_a_waiting_group_and_walks_it_to_its_table()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);
        rig.Step();
        int steward = rig.Steward();

        rig.Step();

        Assert.Equal("two", party.Table);
        Assert.False(party.WaitedLong);
        Assert.All(rig.Dining.Guests, g => Assert.Equal(GuestPhase.Seated, g.Phase));
        Assert.Equal((byte)CharacterTask.GoTo, rig.World.Characters.Next[steward].Task);
        Assert.Equal("Waiting for a server", rig.Dining.Waits(rig.World).Values.First().Label);
        Assert.Contains(rig.Dining.Rows(rig.World)[table.Id], r => r.Name == "Seated");
    }

    [Fact]
    public void The_steward_keeps_its_post_beside_the_signs_painted_front_facing_out()
    {
        var rig = new DiningRig();
        int steward = rig.Steward();
        rig.World.Characters.Next[steward].Task = (byte)CharacterTask.Rest;
        rig.World.Characters.Next[steward].Yaw = 2;

        rig.Stewards.Step(rig.World);

        Assert.Equal(rig.Stand.Position + KitchenRecords.StandSpot, Stewards.Post(rig.Stand));
        Assert.Equal((byte)CharacterTask.Idle, rig.World.Characters.Next[steward].Task);
        Assert.Equal(0, rig.World.Characters.Next[steward].Yaw, 3);
    }

    [Fact]
    public void A_group_seated_after_more_than_an_hour_waited_long()
    {
        var rig = new DiningRig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);
        rig.Step();
        rig.World.GameHours += Dining.SeatWait + 0.5;
        rig.Steward();

        rig.Step();

        Assert.True(party.WaitedLong);
    }

    [Fact]
    public void A_group_unserved_for_four_hours_leaves_and_no_guests_come_for_three_days()
    {
        var rig = new DiningRig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);
        rig.Step();
        rig.World.GameHours += Dining.GiveUp + 0.1;

        rig.Step();

        Assert.All(rig.Dining.Guests, g => Assert.Equal(GuestPhase.Done, g.Phase));
        Assert.Equal(rig.World.GameHours + Dining.PauseHours, rig.Home.PausedUntil, 6);
        Assert.Contains(rig.Dining.Rows(rig.World)[rig.Stand.Id], r => r.Name == "No guests for");
    }

    [Fact]
    public void Groups_and_guests_are_saved()
    {
        var rig = new DiningRig();
        var party = rig.Party(3, atStand: false);
        party.ArrivedAt = 2;
        party.Table = "two";
        party.SeatedAt = 3.5;
        rig.Home.PausedUntil = 80;
        rig.Dining.Serial = 4;

        var copy = new Dining(null, default, new Stewards());
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) rig.Dining.Write(writer);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            copy.Read(reader);
        }

        var read = Assert.Single(copy.Parties);
        Assert.Equal((party.Tag, party.Kind, party.Stand, party.ArrivedAt, party.Table, party.SeatedAt),
            (read.Tag, read.Kind, read.Stand, read.ArrivedAt, read.Table, read.SeatedAt));
        Assert.Equal(3, copy.Guests.Count);
        Assert.Equal((80.0, 4), (copy.Restaurant(0).PausedUntil, copy.Serial));
    }

    [Fact]
    public void A_loaded_game_seats_the_group_sent_first_as_the_running_game_does()
    {
        var rig = new DiningRig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var ninth = Waiting(rig, "house.of.pancakes.guests.9");
        var tenth = Waiting(rig, "house.of.pancakes.guests.10");
        rig.Step();
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) rig.Dining.Write(writer);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            rig.Dining.Read(reader);
        }

        rig.Steward();
        rig.Step();

        Assert.Equal("two", rig.Dining.PartyOf(ninth.Tag)?.Table);
        Assert.Null(rig.Dining.PartyOf(tenth.Tag)?.Table);
    }

    [Fact]
    public void Groups_go_in_the_order_they_were_sent_whatever_order_they_are_kept_in()
    {
        var dining = new Dining(null, default, new Stewards());
        foreach (int serial in new[] { 10, 2, 11, 9, 1 })
            dining.Restore(new Party { Tag = $"house.of.pancakes.{(serial % 2 == 0 ? "residents" : "guests")}.{serial}", Kind = "k", Stand = "s", SentAt = 0 });

        Assert.Equal([1, 2, 9, 10, 11], dining.Parties.Select(p => int.Parse(p.Tag[(p.Tag.LastIndexOf('.') + 1)..])));
    }

    /// <summary>
    /// An enlisted group of two with a given tag and its platoon, standing at its spots at the stand.
    /// </summary>
    static Party Waiting(DiningRig rig, string tag)
    {
        var party = new Party { Tag = tag, Kind = "drifters", Stand = rig.Stand.Id, SentAt = rig.World.GameHours, Enlisted = true };
        int id = rig.World.Platoons.All.Count();
        rig.World.Platoons.Add(new Platoon { Id = id, Origin = 0, TemplateId = "t", Key = (ulong)id, ModTag = tag });
        rig.Dining.Restore(party);
        for (int place = 0; place < 2; place++)
        {
            var who = rig.Spawn(Arrivals.WaitSpot(rig.Stand, place, 2));
            rig.Dining.Restore(new Guest { Who = rig.World.LastingIds.GetOrGive(who), Party = tag, Place = place });
        }

        return party;
    }

    [Fact]
    public void The_largest_group_stays_between_two_and_six()
    {
        var menu = new ServingMenu();

        menu.SetLargestGroup(1);
        Assert.Equal(ServingMenu.FewestGuests, menu.LargestGroup);
        menu.SetLargestGroup(9);
        Assert.Equal(ServingMenu.MostGuests, menu.LargestGroup);
    }
}
