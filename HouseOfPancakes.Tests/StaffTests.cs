using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Stewards and servers on one character (docs/house-of-pancakes.md "Steward", "Server"): each job runs only while it has work, so the chooser
/// walks on down the job list to the other; a steward with nothing else to do keeps its post through its fallback goal, a server with only its own
/// job keeps to its table.
/// </summary>
public sealed class StaffTests
{
    [Fact]
    public void A_steward_with_nobody_waiting_leaves_the_job_and_keeps_its_post_as_a_last_resort_goal()
    {
        var rig = new DiningRig();
        var posts = new StewardPosts();
        int steward = rig.Staff(new Vector3(300, 0, 300), new PermaJob(Stewards.Type, rig.Stand.Id));
        var who = rig.World.Characters.IdOf(steward);

        Assert.False(rig.Stewards.CanRun(rig.World, steward, 0).Can);

        posts.Step(rig.World);
        Assert.True(posts.Keeps(who));
        Assert.True(((IModGoal)posts).Start(rig.World, new ModGoalStart(steward, who, null!, StewardPosts.Row, default)));
        Assert.Equal((byte)CharacterTask.GoTo, rig.World.Characters.Next[steward].Task);

        rig.World.Characters.Cold(steward)!.Orders &= ~CharacterOrders.Jobs;
        posts.Step(rig.World);
        Assert.False(posts.Keeps(who));
    }

    [Fact]
    public void A_steward_at_its_post_stands_there_facing_out()
    {
        var rig = new DiningRig();
        var posts = new StewardPosts();
        int steward = rig.Staff(Stewards.Post(rig.Stand), new PermaJob(Stewards.Type, rig.Stand.Id));
        var who = rig.World.Characters.IdOf(steward);
        rig.World.Characters.Next[steward].Yaw = 2;
        posts.Step(rig.World);

        Assert.True(((IModGoal)posts).Start(rig.World, new ModGoalStart(steward, who, null!, StewardPosts.Row, default)));
        Assert.Equal((byte)CharacterTask.Idle, rig.World.Characters.Next[steward].Task);
        Assert.Equal(0, rig.World.Characters.Next[steward].Yaw, 3);
    }

    [Fact]
    public void Only_a_player_character_with_a_Seat_Guests_job_keeps_a_post()
    {
        var rig = new DiningRig();
        var posts = new StewardPosts();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Staff(Vector3.Zero, new PermaJob(Servers.Type, table.Id));
        rig.Spawn(Vector3.Zero);

        posts.Step(rig.World);

        Assert.Equal(0, posts.Count);
    }

    [Fact]
    public void A_steward_with_other_jobs_gives_way_until_a_group_waits_that_a_table_fits()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        int staff = rig.Staff(Vector3.Zero, new PermaJob(Servers.Type, table.Id), new PermaJob(Stewards.Type, rig.Stand.Id));

        Assert.False(rig.Stewards.CanRun(rig.World, staff, 1).Can);

        rig.Party(4, atStand: true);
        rig.Step();
        Assert.False(rig.Stewards.CanRun(rig.World, staff, 1).Can);

        rig.Party(2, atStand: true);
        rig.Step();
        Assert.True(rig.Stewards.CanRun(rig.World, staff, 1).Can);
    }

    [Fact]
    public void A_server_with_other_jobs_gives_way_until_a_table_needs_serving()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        int staff = rig.Staff(Base.FrontOf(table), new PermaJob(Servers.Type, table.Id), new PermaJob(Stewards.Type, rig.Stand.Id));

        Assert.False(rig.Servers.CanRun(rig.World, staff, 0).Can);

        rig.Seated(2, table);
        Assert.True(rig.Servers.CanRun(rig.World, staff, 0).Can);
    }

    [Fact]
    public void A_server_with_no_other_job_keeps_to_its_table_with_nothing_to_do()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        int server = rig.Staff(Base.FrontOf(table), new PermaJob(Servers.Type, table.Id));

        Assert.True(rig.Servers.CanRun(rig.World, server, 0).Can);
    }

    [Fact]
    public void One_person_on_both_jobs_seats_a_waiting_group_when_no_table_needs_serving()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        int staff = rig.Staff(Stewards.Post(rig.Stand), new PermaJob(Servers.Type, table.Id), new PermaJob(Stewards.Type, rig.Stand.Id));
        var party = rig.Party(2, atStand: true);
        rig.Step();

        Assert.False(rig.Servers.CanRun(rig.World, staff, 0).Can);
        Assert.True(rig.Stewards.CanRun(rig.World, staff, 1).Can);

        rig.Stewards.Start(rig.World, staff, 1);
        rig.World.Characters.Next[staff].Task = (byte)CharacterTask.Idle;
        rig.Step();

        Assert.Equal(table.Id, party.Table);
        Assert.Equal(DecisionCheck.Runs, rig.Stewards.CanRun(rig.World, staff, 1));
    }

    [Fact]
    public void A_server_keeps_its_errand_when_an_earlier_job_is_removed()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Seated(2, table);
        int staff = rig.Staff(Base.FrontOf(table), new PermaJob(Stewards.Type, rig.Stand.Id), new PermaJob(Servers.Type, table.Id));
        rig.Servers.Start(rig.World, staff, 1);
        rig.StepServers();
        var who = rig.World.Characters.IdOf(staff);
        var errand = rig.Servers.ErrandOf(who);
        Assert.NotNull(errand);

        RemoveFirstJob(rig, staff);

        Assert.Equal(DecisionCheck.Runs, rig.Servers.CanRun(rig.World, staff, 0));
        rig.Servers.Start(rig.World, staff, 0);
        Assert.Same(errand, rig.Servers.ErrandOf(who));
    }

    [Fact]
    public void A_steward_walking_a_group_to_its_table_goes_on_when_an_earlier_job_is_removed()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        int staff = rig.Staff(Stewards.Post(rig.Stand), new PermaJob(Servers.Type, table.Id), new PermaJob(Stewards.Type, rig.Stand.Id));
        rig.Party(2, atStand: true);
        rig.Step();
        rig.Stewards.Start(rig.World, staff, 1);
        rig.World.Characters.Next[staff].Task = (byte)CharacterTask.Idle;
        rig.Step();

        RemoveFirstJob(rig, staff);

        Assert.Equal(DecisionCheck.Runs, rig.Stewards.CanRun(rig.World, staff, 0));
    }

    /// <summary>
    /// Takes the first job out of a character's list as the game's Remove job does: the running job's index follows its job.
    /// </summary>
    static void RemoveFirstJob(DiningRig rig, int slot)
    {
        var cold = rig.World.Characters.Cold(slot)!;
        cold.Jobs.RemoveAt(0);
        cold.Running = cold.Running! with { Job = cold.Running.Job - 1 };
    }
}
