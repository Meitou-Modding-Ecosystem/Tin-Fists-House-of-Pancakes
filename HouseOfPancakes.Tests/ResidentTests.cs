using System.Numerics;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Fiefdom's residents dining in (docs/house-of-pancakes.md "Fiefdom"): after the day's first outside group, every other group due goes to
/// residents off work near the stand whose household can pay, in place of an outside group; the player's own squads never come; residents pay
/// their bill from the household's purse; the turn is saved.
/// </summary>
public sealed class ResidentTests
{
    static readonly RecipeGrid Pancake = Grid([Bread, Egg, null], Empty, Empty);
    static readonly RecipeGrid Stew = Grid([Meat, Water, null], Empty, Empty);

    static int s_nextSquad = 100;

    [Fact]
    public void No_residents_come_before_an_outside_group_has_today()
    {
        var rig = Open();
        Put(rig, Household(1000), new Vector3(200, 0, 0));
        rig.Step();

        Assert.Empty(rig.Dining.Parties);

        rig.Home.OutsideDay = Dining.Day(rig.World.GameHours) - 1;
        rig.Home.ResidentsNext = true;
        rig.Step();

        Assert.Empty(rig.Dining.Parties);
    }

    [Fact]
    public void After_an_outside_group_the_next_group_due_is_residents_and_then_it_is_outside_again()
    {
        var rig = Open();
        var home = Household(1000);
        var first = Put(rig, home, new Vector3(200, 0, 0));
        var second = Put(rig, home, new Vector3(220, 0, 0));
        OutsideCame(rig);
        rig.Step();

        var party = Assert.Single(rig.Dining.Parties);
        Assert.Equal(Residents.Kind, party.Kind);
        Assert.True(party.Enlisted);
        Assert.False(rig.Home.ResidentsNext);
        var household = new HashSet<ulong> { rig.World.LastingIds.GetOrGive(first).Value, rig.World.LastingIds.GetOrGive(second).Value };
        Assert.Subset(household, rig.Members(party).Select(g => g.Who.Value).ToHashSet());
        Assert.True(rig.Home.NextGroupAt > rig.World.GameHours);
    }

    [Fact]
    public void Residents_dine_in_place_of_a_group_the_menu_allows_not_in_addition()
    {
        var rig = Open();
        Put(rig, Household(1000), new Vector3(200, 0, 0));
        OutsideCame(rig);
        rig.Home.NextGroupAt = rig.World.GameHours + 1;
        rig.Step();

        Assert.Empty(rig.Dining.Parties);
    }

    [Fact]
    public void Workers_the_players_own_squads_the_short_of_money_and_the_far_off_never_come()
    {
        var rig = Open();
        Put(rig, Household(1000), new Vector3(200, 0, 0), job: true);
        Put(rig, Household(1000, tag: null), new Vector3(200, 0, 0));
        Put(rig, Household(1000, purse: false), new Vector3(200, 0, 0));
        Put(rig, Household(1), new Vector3(200, 0, 0));
        Put(rig, Household(1000), new Vector3(Residents.InviteReach + 100, 0, 0));
        OutsideCame(rig);
        rig.Step();

        Assert.Empty(rig.Dining.Parties);
        Assert.True(rig.Home.ResidentsNext);
    }

    [Fact]
    public void Townsfolk_of_another_faction_never_come()
    {
        var rig = Open();
        var clans = Household(1000, faction: 5);
        Put(rig, clans, new Vector3(200, 0, 0), faction: 5);
        OutsideCame(rig);
        rig.Step();

        Assert.Empty(rig.Dining.Parties);
        Assert.Empty(Residents.Pick(rig.World, rig.Stand.Position, 10, 2, rig.Stand.Owner, _ => false));
    }

    [Fact]
    public void The_largest_household_comes_first()
    {
        var rig = Open();
        rig.Menu.SetLargestGroup(2);
        var single = Household(1000);
        var pair = Household(1000);
        Put(rig, single, new Vector3(200, 0, 0));
        var a = Put(rig, pair, new Vector3(210, 0, 0));
        var b = Put(rig, pair, new Vector3(220, 0, 0));

        var picked = Residents.Pick(rig.World, rig.Stand.Position, 10, 2, rig.Stand.Owner, _ => false);

        Assert.Equal([a, b], picked);
    }

    [Fact]
    public void A_resident_pays_the_bill_from_the_households_purse()
    {
        var rig = Open();
        var household = Household(1000);
        var who = Put(rig, household, new Vector3(100, 0, 0));
        var party = ResidentsParty(rig, who, rig.Site("four", Ids.Table4, new Vector3(100, 0, 100)));
        var guest = Assert.Single(rig.Members(party));
        DiningRig.Order(guest, Pancake.Key, rig.World.GameHours);
        Assert.True(rig.Dining.Serve(rig.World, guest.Who.Value, DiningRig.Dish(Pancake, rig.World.GameHours)));
        guest.EatenAt = rig.World.Tick;
        rig.Step();

        rig.Dining.Settle(rig.World, party);

        long paid = rig.World.Player.Money;
        Assert.True(paid > 0);
        Assert.Equal(1000 - paid, household.Money);
    }

    [Fact]
    public void A_purse_short_of_the_bill_pays_what_it_holds()
    {
        var household = Household(0);
        var rig = Open();
        var who = Put(rig, household, new Vector3(100, 0, 0));
        household.Money = 3;

        Assert.Equal(3, Residents.Take(rig.World, who.Slot, 50));
        Assert.Equal(0, household.Money);
    }

    [Fact]
    public void A_residents_group_with_none_left_in_the_world_is_forgotten()
    {
        var rig = Open();
        var who = Put(rig, Household(1000), new Vector3(200, 0, 0));
        OutsideCame(rig);
        rig.Step();
        Assert.Single(rig.Dining.Parties);

        rig.World.Characters.Remove(who);
        rig.Home.NextGroupAt = double.PositiveInfinity;
        rig.Step();

        Assert.Empty(rig.Dining.Parties);
    }

    [Fact]
    public void The_residents_turn_is_saved()
    {
        var rig = new DiningRig();
        rig.Home.OutsideDay = 7;
        rig.Home.ResidentsNext = true;

        var copy = new Dining(null, default, new Stewards());
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) rig.Dining.Write(writer);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            copy.Read(reader);
        }

        Assert.Equal((7, true), (copy.Restaurant(0).OutsideDay, copy.Restaurant(0).ResidentsNext));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(23.9, 0)]
    [InlineData(24, 1)]
    [InlineData(50, 2)]
    public void A_day_is_whole_days_since_the_start(double hours, int day)
    {
        Assert.Equal(day, Dining.Day(hours));
    }

    /// <summary>
    /// A rig open all day with two dishes on the menu and a 4-top near the stand.
    /// </summary>
    static DiningRig Open()
    {
        var rig = new DiningRig();
        rig.Site("table", Ids.Table4, new Vector3(100, 0, 100));
        rig.Menu.Offer(Pancake.Key, true);
        rig.Menu.Offer(Stew.Key, true);
        return rig;
    }

    /// <summary>
    /// An outside group set out today, so the next group due is residents.
    /// </summary>
    static void OutsideCame(DiningRig rig)
    {
        rig.Home.OutsideDay = Dining.Day(rig.World.GameHours);
        rig.Home.ResidentsNext = true;
    }

    /// <summary>
    /// A squad of the player's with <paramref name="money"/>: a Fiefdom household (tag "home:house-1", its own purse) unless told otherwise.
    /// </summary>
    static Squad Household(long money, string? tag = "home:house-1", bool purse = true, int faction = 0)
    {
        var squad = new Squad { Id = s_nextSquad++, TemplateId = "t", Faction = faction, OwnPurse = purse, Money = money };
        if (tag is not null) squad.ModTags[Residents.ModId] = tag;
        return squad;
    }

    /// <summary>
    /// A player character of <paramref name="faction"/> in <paramref name="squad"/> at <paramref name="at"/>, holding a job when
    /// <paramref name="job"/>.
    /// </summary>
    static CharacterId Put(DiningRig rig, Squad squad, Vector3 at, bool job = false, int faction = 0)
    {
        var cold = new CharacterCold { Name = "R", IsPlayer = true, Medical = new MedicalState([]), SquadId = squad.Id, Faction = faction };
        if (job) cold.Jobs.Add(new PermaJob(TaskType.JobMedic, "machine-1"));

        var id = rig.World.Characters.Spawn(new CharacterHot { Position = at, Health = 100 }, cold, 0);
        squad.Members.Add(id);
        if (rig.World.Squads.Find(squad.Id) is null) rig.World.Squads.Add(squad);
        return id;
    }

    /// <summary>
    /// A residents' group of one resident, seated at a table.
    /// </summary>
    static Party ResidentsParty(DiningRig rig, CharacterId who, BuildSite table)
    {
        var party = new Party
        {
            Tag = "house.of.pancakes.residents.0", Kind = Residents.Kind, Stand = rig.Stand.Id, SentAt = rig.World.GameHours, Enlisted = true,
            ArrivedAt = rig.World.GameHours, Table = table.Id, SeatedAt = rig.World.GameHours,
        };
        rig.Dining.Restore(party);
        rig.Dining.Restore(new Guest
        {
            Who = rig.World.LastingIds.GetOrGive(who), Party = party.Tag, Place = 0, Phase = GuestPhase.Seated, Sitting = true, ReadyAt = 0,
        });
        return party;
    }
}
