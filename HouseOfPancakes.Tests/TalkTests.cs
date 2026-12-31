using System.Numerics;
using System.Text;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Simulation.Carriers;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A server talks while it stands at a table (docs/house-of-pancakes.md "Server" and "Animations"): the talking clip, held as a mod clip, the
/// server facing the table, and its records and files.
/// </summary>
public sealed class TalkTests
{
    [Fact]
    public void A_server_taking_orders_at_the_table_talks_facing_it()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Seated(2, table);
        var server = rig.Server(table);

        rig.StepServers();

        Assert.Equal(ServerWork.Orders, rig.Servers.ErrandOf(server)?.Work);
        var clip = rig.World.Characters.Cold(server.Slot)!.ModClip;
        Assert.Equal(AnimationRecords.ServerTalkClip, clip?.Name);
        Assert.True(clip!.Value.Until >= rig.World.Tick + PancakesSystem.CheckEveryTicks - 1, "The clip must hold until the next step.");
        var hot = rig.World.Characters.Next[server.Slot];
        Assert.Equal(Seating.FacingTable(table, hot.Position), hot.Yaw, 3);
    }

    [Fact]
    public void A_server_walking_to_a_table_does_not_talk()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Seated(2, table);
        var server = rig.Server(table);
        rig.World.Characters.Next[server.Slot].Position = new Vector3(100, 0, 400);
        var cold = rig.World.Characters.Cold(server.Slot)!;
        cold.ModClip = new ModClip(AnimationRecords.ServerTalkClip, long.MaxValue);

        rig.StepServers();

        Assert.Equal(-1, rig.Servers.ErrandOf(server)?.Since);
        Assert.Null(cold.ModClip);
    }

    [Fact]
    public void A_server_keeps_talking_after_the_bill_then_goes()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var eaten = rig.Seated(2, table);
        foreach (var guest in rig.Members(eaten))
        {
            DiningRig.Order(guest, Kitchen.Grid([Kitchen.Bread, null, null], Kitchen.Empty, Kitchen.Empty).Key, rig.World.GameHours);
            guest.Phase = GuestPhase.Eaten;
        }

        var server = rig.Server(table);
        var cold = rig.World.Characters.Cold(server.Slot)!;

        rig.StepServers();

        var errand = rig.Servers.ErrandOf(server);
        Assert.Equal((ServerWork.Bill, true), (errand?.Work, errand?.Handed));
        Assert.Equal(AnimationRecords.ServerTalkClip, cold.ModClip?.Name);

        rig.World.RunTicks((int)Math.Ceiling(Servers.TalkSeconds / rig.World.TickSeconds) - 1);
        rig.StepServers();
        Assert.Same(errand, rig.Servers.ErrandOf(server));

        rig.World.RunTicks(1);
        rig.StepServers();

        Assert.Null(rig.Servers.ErrandOf(server));
        Assert.Null(cold.ModClip);
    }

    [Fact]
    public void A_server_calls_the_orders_at_the_stove_talking_facing_it()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var stove = rig.Site("stove", Ids.Stove, new Vector3(-100, 0, 0));
        var dish = Kitchen.Grid([Kitchen.Bread, null, null], Kitchen.Empty, Kitchen.Empty);
        rig.Menu.Offer(dish.Key, true);
        rig.Seated(2, table);
        var server = rig.Server(table);
        rig.StepServers();
        rig.World.RunTicks((int)Math.Ceiling(Dining.ServerPause / rig.World.TickSeconds));
        rig.StepServers();
        var call = rig.Servers.ErrandOf(server);
        Assert.Equal((ServerWork.Call, -1L), (call?.Work, call?.Since));
        var hot = rig.World.Characters.Next;
        hot[server.Slot].Position = call!.Point;
        hot[server.Slot].Task = (byte)Meitou.Simulation.Movement.CharacterTask.Idle;

        rig.StepServers();

        Assert.Same(call, rig.Servers.ErrandOf(server));
        Assert.True(call.Handed);
        Assert.Equal(AnimationRecords.ServerTalkClip, rig.World.Characters.Cold(server.Slot)!.ModClip?.Name);
        Assert.Equal(Seating.FacingTable(stove, hot[server.Slot].Position), hot[server.Slot].Yaw, 3);
    }

    [Fact]
    public void A_server_taken_off_the_job_stops_talking()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Seated(2, table);
        var server = rig.Server(table);
        rig.StepServers();
        var cold = rig.World.Characters.Cold(server.Slot)!;
        Assert.NotNull(cold.ModClip);

        cold.Running = null;
        rig.StepServers();

        Assert.Equal(0, rig.Servers.OnDuty);
        Assert.Null(cold.ModClip);
    }

    [Fact]
    public void Another_mods_clip_is_left_alone()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var server = rig.Server(table);
        var cold = rig.World.Characters.Cold(server.Slot)!;
        var other = new ModClip("someone_elses_clip", long.MaxValue);
        cold.ModClip = other;

        rig.StepServers();

        Assert.Equal(other, cold.ModClip);
    }

    [Theory]
    [InlineData(@".\data\character\meshes\human_male.mesh", true)]
    [InlineData("data/character/meshes/shek_male.mesh", true)]
    [InlineData(@".\data\character\meshes\hive_queen.mesh", false)]
    [InlineData(@".\data\character\meshes\beak_thing.mesh", true)]
    [InlineData(@".\mods\KenshiRacesLeoma\items\races\leoma_male.mesh", true)]
    [InlineData(@".\data\creatures\beakthing\beak_thing.mesh", false)]
    public void The_clips_go_to_races_on_the_human_skeletons(string maleMesh, bool linked) =>
        Assert.Equal(linked, AnimationRecords.OnHumanSkeleton(maleMesh));

    [Theory]
    [InlineData(AnimationRecords.MaleName)]
    [InlineData(AnimationRecords.FemaleName)]
    public void Each_clip_file_holds_the_talking_clip(string file)
    {
        byte[] data = File.ReadAllBytes(Animations(file));

        Assert.Equal(0x1000, BitConverter.ToUInt16(data, 0));
        Assert.Contains(AnimationRecords.ServerTalkClip + "\n", Encoding.UTF8.GetString(data), StringComparison.Ordinal);
    }

    [Fact]
    public void The_animation_file_names_both_clip_files()
    {
        var file = AnimationRecords.Build().Single(r => r.RecordType == FcsRecordType.AnimationFile);

        Assert.Equal(Ids.Animations, file.StringId);
        Assert.EndsWith(@"\HouseOfPancakes\items\animations\" + AnimationRecords.MaleName, file.Filenames["male animation"]);
        Assert.EndsWith(@"\HouseOfPancakes\items\animations\" + AnimationRecords.FemaleName, file.Filenames["female animation"]);
    }

    [Fact]
    public void The_game_can_hold_the_talking_clip_and_never_picks_it_as_an_idle()
    {
        var library = AnimationLibrary.FromDatabase(Installed.Game());

        int index = library.IndexOf(AnimationRecords.ServerTalkClip);

        Assert.True(index >= 0, "The talking clip has no ANIMATION record the game can hold.");
        var clip = library.Definitions[index];
        Assert.Equal(AnimationRecords.ServerTalkClip, clip.Clip);
        Assert.False(clip.Idle);
        Assert.Equal(0, clip.MoveSpeed);
        Assert.True(clip.Loop);
    }

    /// <summary>
    /// A file of the mod's items/animations folder, found walking up from the test's output folder.
    /// </summary>
    static string Animations(string file)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "HouseOfPancakes", "items", "animations", file);
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException(file);
    }
}
