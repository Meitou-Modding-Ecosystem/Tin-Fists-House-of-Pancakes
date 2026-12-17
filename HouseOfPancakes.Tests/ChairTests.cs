using System.Numerics;
using HarmonyLib;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Guests sit on the restaurant's seats round their table, and on the floor when there are too few.
/// </summary>
public sealed class ChairTests
{
    [Fact]
    public void Restaurant_seats_beside_a_table_are_its_chairs_but_not_the_games_own_or_one_nearer_another_table()
    {
        var rig = new Rig();
        var near = rig.Site("near", Rig.Front, rig.Stool);
        var bench = rig.Site("bench", Rig.Front + new Vector3(8, 0, 0), rig.Bench);
        rig.Site("vanilla", Rig.Front + new Vector3(-8, 0, 0), Rig.GameStool);
        var other = rig.Dining.Site("other", Ids.Table2, new Vector3(300, 0, 40));
        rig.Site("theirs", other.Position + new Vector3(0, 0, 12), rig.Stool);

        Assert.Equal(["bench", "near"], Chairs.Round(rig.Dining.World, rig.Table).Select(c => c.Id).Order(StringComparer.Ordinal));
        Assert.Contains(bench, Chairs.Round(rig.Dining.World, rig.Table));
        Assert.Contains(near, Chairs.Round(rig.Dining.World, rig.Table));
    }

    [Fact]
    public void Restaurant_seats_are_closed_to_idle_sitters_inside_a_house_too_and_the_games_are_not()
    {
        var rig = new Rig();
        var stool = rig.Site("stool", Rig.Front, rig.Stool);
        var box = rig.Site("box", Rig.Front + new Vector3(8, 0, 0), Ids.SittingBox);
        var vanilla = rig.Site("vanilla", Rig.Front + new Vector3(-8, 0, 0), Rig.GameStool);
        var inside = rig.Site("inside", Rig.Front + new Vector3(0, 0, 8), rig.Stool);
        inside.Parent = "house";

        Chairs.KeepPrivate(rig.Dining.World);

        Assert.False(stool.Public);
        Assert.False(box.Public);
        Assert.False(inside.Public);
        Assert.True(vanilla.Public);
    }

    [Fact]
    public void Fiefdoms_visitors_are_offered_only_seats_open_to_the_public()
    {
        var rig = new DiningRig();
        var open = rig.Site("open", Rig.GameStool, Vector3.Zero);
        var closed = rig.Site("closed", Ids.Stool, new Vector3(10, 0, 0));
        closed.Public = false;
        var harmony = new Harmony("house.of.pancakes.tests.fiefdom-seats");

        Assert.Null(FiefdomSeats.Patch(harmony, null));
        Assert.Contains("leave", FiefdomSeats.Patch(harmony, typeof(Fiefdom.FiefdomSystem)));
        Assert.Null(FiefdomSeats.Patch(harmony, typeof(Fiefdom.FiefdomSystem)));

        try
        {
            var seats = Fiefdom.FiefdomSystem.Seats(rig.World, new PlayerTown { Number = 1 }).Select(s => s.Site.Id).ToList();
            Assert.Contains(open.Id, seats);
            Assert.DoesNotContain(closed.Id, seats);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void A_Fiefdom_without_the_seat_list_only_gets_a_log_line()
    {
        string? line = FiefdomSeats.Patch(new Harmony("house.of.pancakes.tests.fiefdom-no-seats"), typeof(ChairTests));

        Assert.Contains("may still sit", line);
    }

    [Fact]
    public void A_visitor_Fiefdom_sat_on_a_restaurant_seat_is_stood_up_and_others_are_left()
    {
        var rig = new Rig();
        var stool = rig.Site("stool", Rig.Front, rig.Stool);
        var vanilla = rig.Site("vanilla", Rig.Front + new Vector3(-8, 0, 0), Rig.GameStool);
        Chairs.KeepPrivate(rig.Dining.World);
        var visitor = rig.Dining.Spawn(stool.Position);
        var local = rig.Dining.Spawn(vanilla.Position);
        var guest = rig.Dining.Spawn(stool.Position + new Vector3(0, 0, 30));
        var production = rig.Production;
        var world = rig.Dining.World;
        Assert.Equal(SeatAnswer.Seated, production.SitOn(world, visitor.Slot, stool.Id, FiefdomSeats.SittingInTown, TaskSource.Goal));
        Assert.Equal(SeatAnswer.Seated, production.SitOn(world, local.Slot, vanilla.Id, FiefdomSeats.SittingInTown, TaskSource.Goal));

        Assert.Equal(1, FiefdomSeats.StandUpAll(world));

        Assert.NotEqual((byte)CharacterTask.Operate, world.Characters.Next[visitor.Slot].Task);
        Assert.Equal(vanilla.Id, world.Characters.Cold(local.Slot)!.OperateSite);
        Assert.Equal(SeatAnswer.Seated, production.SitOn(world, guest.Slot, stool.Id, Guests.Dining.Row, TaskSource.Goal));
        Assert.Equal(0, FiefdomSeats.StandUpAll(world));
    }

    [Fact]
    public void A_guest_sent_to_its_stool_again_and_again_without_sitting_sits_on_the_floor()
    {
        var rig = new Rig();
        var stool = rig.Site("stool", Rig.Front, rig.Stool);
        var guest = rig.SeatedOn(stool.Id);

        for (int k = 0; k < Guests.Dining.ChairTries; k++)
        {
            Assert.True(rig.Start(guest));
            Assert.Equal(stool.Id, guest.Chair);
        }

        Assert.True(rig.Start(guest));

        Assert.Null(guest.Chair);
        Assert.Equal((byte)CharacterTask.GoTo, rig.Dining.World.Characters.Next[rig.SlotOf(guest)].Task);
    }

    [Fact]
    public void A_stool_far_from_the_table_is_not_its_chair()
    {
        var rig = new Rig();
        rig.Site("far", rig.Table.Position + new Vector3(0, 0, Seating.Unmeasured + Chairs.Near + 5), rig.Stool);

        Assert.Empty(Chairs.Round(rig.Dining.World, rig.Table));
    }

    [Fact]
    public void The_steward_gives_the_group_the_tables_stools_and_the_rest_floor_seats_clear_of_them()
    {
        var rig = new Rig();
        rig.Site("stool", Rig.Front, rig.Stool);
        var party = rig.Dining.Party(2, atStand: true);
        rig.Dining.Step();
        rig.Dining.Steward();

        rig.Dining.Step();

        var guests = rig.Dining.Members(party);
        Assert.Equal("stool", guests[0].Chair);
        Assert.Null(guests[1].Chair);
        Assert.Equal(1, guests[1].Spot);
    }

    [Fact]
    public void A_guest_with_a_stool_is_walked_there_by_the_game_and_sits_once_on_it()
    {
        var rig = new Rig();
        var stool = rig.Site("stool", Rig.Front, rig.Stool);
        var guest = rig.SeatedOn(stool.Id);
        int slot = rig.SlotOf(guest);

        Assert.True(rig.Start(guest));

        var cold = rig.Dining.World.Characters.Cold(slot)!;
        Assert.Equal((byte)CharacterTask.Operate, rig.Dining.World.Characters.Next[slot].Task);
        Assert.Equal(stool.Id, cold.OperateSite);
        rig.Dining.Step();
        Assert.False(guest.Sitting);

        rig.Dining.World.Characters.Next[slot].Position = stool.Position;
        rig.Dining.Step();

        Assert.True(guest.Sitting);
        Assert.True(guest.ReadyAt >= 0);
    }

    [Fact]
    public void A_guest_whose_stool_is_taken_walks_to_its_floor_seat()
    {
        var rig = new Rig();
        var stool = rig.Site("stool", Rig.Front, rig.Stool);
        var guest = rig.SeatedOn(stool.Id);
        var other = rig.Dining.Spawn(new Vector3(1000, 0, 1000));
        Assert.Equal(SeatAnswer.Seated, rig.Production.SitOn(rig.Dining.World, other.Slot, stool.Id, Guests.Dining.Row, TaskSource.Goal));

        Assert.True(rig.Start(guest));

        Assert.Null(guest.Chair);
        Assert.Equal((byte)CharacterTask.GoTo, rig.Dining.World.Characters.Next[rig.SlotOf(guest)].Task);
    }

    [Fact]
    public void Chairs_and_floor_seats_are_saved()
    {
        var rig = new DiningRig();
        var party = rig.Party(2, atStand: false);
        var guests = rig.Members(party);
        guests[0].Chair = "stool";
        guests[1].Spot = 3;

        var copy = new Dining(null, default, new Stewards());
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) rig.Dining.Write(writer);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            copy.Read(reader);
        }

        var read = copy.Guests.OrderBy(g => g.Place).ToList();
        Assert.Equal(("stool", 0), (read[0].Chair, read[0].Spot));
        Assert.Equal((null, 3), (read[1].Chair, read[1].Spot));
    }

    /// <summary>
    /// A dining rig on the installed game with its production system and a 4 seat table at (300, 0, 0) facing +Z.
    /// </summary>
    sealed class Rig
    {
        /// <summary>
        /// A spot 1.2 m in front of the table's centre.
        /// </summary>
        public static readonly Vector3 Front = new(300, 0, 12);

        public readonly ProductionSystem Production;
        public readonly DiningRig Dining;
        public readonly BuildSite Table;
        public readonly string Stool, Bench;

        /// <summary>
        /// The game's own Stool, which guests leave to idle sitters.
        /// </summary>
        public const string GameStool = "3468-otto.mod";

        public Rig()
        {
            var game = Installed.Game();
            var constants = GameConstants.FromDatabase(game);
            Production = new ProductionSystem(game, constants, BodyOptions.Default, new ItemFactory(game, constants), null);
            Dining = new DiningRig(Production);
            Table = Dining.Site("table", Ids.Table4, new Vector3(300, 0, 0));
            Stool = Ids.Stool;
            Bench = Ids.Bench;
        }

        /// <summary>
        /// A finished piece of the player's with its machine.
        /// </summary>
        public BuildSite Site(string id, Vector3 at, string record)
        {
            var site = Dining.Site(id, record, at);
            Assert.NotNull(Production.Ensure(Dining.World, site));
            return site;
        }

        /// <summary>
        /// One guest seated at the table and given a chair, standing far off.
        /// </summary>
        public Guest SeatedOn(string chair)
        {
            var party = Dining.Seated(1, Table);
            var guest = Dining.Members(party)[0];
            guest.Sitting = false;
            guest.ReadyAt = -1;
            guest.Chair = chair;
            Dining.Step();
            return guest;
        }

        /// <summary>
        /// A guest's slot.
        /// </summary>
        public int SlotOf(Guest guest) => Dining.World.LastingIds.Find(guest.Who).Slot;

        /// <summary>
        /// Starts a guest's goal, as the AI does when the goal wins.
        /// </summary>
        public bool Start(Guest guest)
        {
            int slot = SlotOf(guest);
            var id = Dining.World.Characters.IdOf(slot);
            return ((IModGoal)Dining.Dining).Start(Dining.World, new ModGoalStart(slot, id, null!, Guests.Dining.Row, default));
        }

    }
}
