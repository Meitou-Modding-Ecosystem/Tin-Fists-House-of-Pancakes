using System.Numerics;
using HarmonyLib;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A restaurant's Fiefdom visitor draw: two shop counters for a town with a built Welcome stand, patched onto Fiefdom's town draw.
/// </summary>
public sealed class FiefdomDrawTests
{
    [Fact]
    public void A_restaurant_draws_as_two_single_category_shop_counters()
    {
        Assert.Equal(2.5, FiefdomDraw.Bonus);
    }

    [Fact]
    public void A_built_stand_in_a_building_of_the_town_counts_once()
    {
        var rig = new DiningRig();
        rig.Site("hall", "hall record", Vector3.Zero).Town = 1;
        rig.Site("stand 2", Ids.WelcomeStand, new Vector3(50, 0, 0)).Parent = "hall";
        rig.Stand.Town = 1;

        Assert.Equal(FiefdomDraw.Bonus, FiefdomDraw.Of(rig.World, 1));
        Assert.Equal(0, FiefdomDraw.Of(rig.World, 2));
    }

    [Fact]
    public void A_stand_unfinished_destroyed_or_outside_every_town_adds_nothing()
    {
        var rig = new DiningRig();
        rig.Stand.Town = 0;
        var unfinished = rig.Site("unfinished", Ids.WelcomeStand, Vector3.Zero);
        unfinished.Complete = false;
        unfinished.Town = 1;
        var destroyed = rig.Site("destroyed", Ids.WelcomeStand, Vector3.Zero);
        destroyed.Destroyed = true;
        destroyed.Town = 1;

        Assert.Equal(0, FiefdomDraw.Of(rig.World, 1));
        Assert.Equal(0, FiefdomDraw.Of(rig.World, 0));
    }

    [Fact]
    public void The_patch_adds_the_bonus_to_Fiefdoms_town_draw_and_nothing_without_a_target()
    {
        var rig = new DiningRig();
        rig.Stand.Town = 1;
        var system = new Fiefdom.FiefdomSystem();
        var harmony = new Harmony("house.of.pancakes.tests.fiefdom-draw");

        Assert.Null(FiefdomDraw.Patch(harmony, null));
        Assert.Contains("adds", FiefdomDraw.Patch(harmony, typeof(Fiefdom.FiefdomSystem)));
        Assert.Null(FiefdomDraw.Patch(harmony, typeof(Fiefdom.FiefdomSystem)));

        try
        {
            Assert.Equal(1.0 + FiefdomDraw.Bonus, system.Draw(rig.World, new PlayerTown { Number = 1 }));
            Assert.Equal(1.0, system.Draw(rig.World, new PlayerTown { Number = 2 }));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void A_Fiefdom_without_the_draw_method_only_gets_a_log_line()
    {
        string? line = FiefdomDraw.Patch(new Harmony("house.of.pancakes.tests.fiefdom-none"), typeof(FiefdomDrawTests));

        Assert.Contains("no visitor draw", line);
    }
}
