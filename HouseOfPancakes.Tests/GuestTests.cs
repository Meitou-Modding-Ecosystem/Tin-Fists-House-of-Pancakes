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
        var rig = new Rig();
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
        var rig = new Rig();
        rig.Site("far", Ids.Table6, new Vector3(Seating.Reach + 1, 0, 0));

        Assert.Null(Seating.FreeTable(rig.World, rig.Stand, 2, new HashSet<string>()));
        Assert.Equal(0, Seating.MostSeats(rig.World, rig.Stand));
    }

    [Fact]
    public void Seats_go_round_the_table_from_its_front_and_face_it()
    {
        var rig = new Rig();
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
        var rig = new Rig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);

        rig.Step();

        Assert.Equal(rig.World.GameHours, party.ArrivedAt);
        Assert.Null(party.Table);
    }

    [Fact]
    public void Without_a_steward_a_group_waits_at_the_stand()
    {
        var rig = new Rig();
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
        var rig = new Rig();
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
    public void A_group_seated_after_more_than_an_hour_waited_long()
    {
        var rig = new Rig();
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
        var rig = new Rig();
        rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Party(2, atStand: true);
        rig.Step();
        rig.World.GameHours += Dining.GiveUp + 0.1;

        rig.Step();

        Assert.All(rig.Dining.Guests, g => Assert.Equal(GuestPhase.Done, g.Phase));
        Assert.Equal(rig.World.GameHours + Dining.PauseHours, rig.Dining.PausedUntil, 6);
        Assert.Contains(rig.Dining.Rows(rig.World)[rig.Stand.Id], r => r.Name == "No guests for");
    }

    [Fact]
    public void Groups_and_guests_are_saved()
    {
        var rig = new Rig();
        var party = rig.Party(3, atStand: false);
        party.ArrivedAt = 2;
        party.Table = "two";
        party.SeatedAt = 3.5;
        rig.Dining.PausedUntil = 80;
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
        Assert.Equal((80.0, 4), (copy.PausedUntil, copy.Serial));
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

    /// <summary>
    /// A world with a Welcome stand at the origin facing +Z, the player's faction 0, and the guests and stewards.
    /// </summary>
    sealed class Rig
    {
        public readonly World World;
        public readonly Stewards Stewards = new();
        public readonly Dining Dining;
        public readonly BuildSite Stand;

        public Rig()
        {
            World = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0)) { GameHours = 10 };
            World.Player.Faction = 0;
            Dining = new Dining(null, default, Stewards);
            Stand = Site("stand", Ids.WelcomeStand, Vector3.Zero);
        }

        /// <summary>
        /// A finished piece of the player's.
        /// </summary>
        public BuildSite Site(string id, string record, Vector3 at)
        {
            var site = new BuildSite { Id = id, Record = record, Materials = [], Position = at, Complete = true, Owner = 0 };
            World.Buildings.Add(site);
            return site;
        }

        /// <summary>
        /// An enlisted group of drifters of <paramref name="size"/> for the stand, standing at their spots there or far off.
        /// </summary>
        public Party Party(int size, bool atStand)
        {
            int id = Dining.Parties.Count;
            var party = new Party { Tag = $"test.{id}", Kind = "drifters", Stand = Stand.Id, SentAt = World.GameHours, Enlisted = true };
            World.Platoons.Add(new Platoon { Id = id, Origin = 0, TemplateId = "t", Key = (ulong)id, ModTag = party.Tag });
            Dining.Restore(party);
            for (int place = 0; place < size; place++)
            {
                var at = atStand ? Arrivals.WaitSpot(Stand, place, size) : new Vector3(5000, 0, 5000);
                var who = Spawn(at);
                Dining.Restore(new Guest { Who = World.LastingIds.GetOrGive(who), Party = party.Tag, Place = place });
            }

            return party;
        }

        /// <summary>
        /// A steward on duty at its post at the stand, standing still; its slot.
        /// </summary>
        public int Steward()
        {
            var who = Spawn(Stewards.Post(Stand));
            var cold = World.Characters.Cold(who.Slot)!;
            cold.Jobs.Add(new PermaJob(Stewards.Type, Stand.Id));
            cold.Running = new RunningTask(CharacterTask.Idle, Stewards.Type, TaskSource.Job, 0, CharacterId.None, null, 0);
            Stewards.Start(World, who.Slot, 0);
            World.Characters.Next[who.Slot].Task = (byte)CharacterTask.Idle;
            return who.Slot;
        }

        /// <summary>
        /// The guests' step, with no groups sent for.
        /// </summary>
        public void Step() => Dining.Step(World, new ServingMenu(), new PancakesSettings { HoursBetweenGroups = 0 });

        /// <summary>
        /// A person standing at a point.
        /// </summary>
        CharacterId Spawn(Vector3 at) => World.Characters.Spawn(new CharacterHot { Position = at, Health = 100 }, new CharacterCold { Name = "G" }, 0);
    }
}
