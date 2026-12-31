using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A world with a Welcome stand at the origin facing +Z, the player's faction 0, the guests with a kitchen on the synthetic catalogue, the stewards
/// and the servers.
/// </summary>
sealed class DiningRig
{
    public readonly World World;
    public readonly Stewards Stewards;
    public readonly Dining Dining;
    public readonly Servers Servers;
    public readonly BuildSite Stand;

    /// <summary>
    /// The player's restaurant (faction 0).
    /// </summary>
    public Restaurant Home => Dining.Restaurant(0);

    /// <summary>
    /// The player's Serving Menu.
    /// </summary>
    public ServingMenu Menu => Home.Menu;

    /// <summary>
    /// The recipe keys the guests ordered, in order.
    /// </summary>
    public readonly List<string> Ordered = [];

    public DiningRig(ProductionSystem? production = null, Decorations? decorations = null)
    {
        ITickSystem[] systems = production is null ? [] : [production];
        World = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0), systems) { GameHours = 10 };
        World.Player.Faction = 0;
        var kitchen = new DiningKitchen(Kitchen.Catalogue, key => "Dish " + key, Ordered.Add);
        Stewards = new Stewards(() => Dining);
        Dining = new Dining(null, default, Stewards, kitchen, decorations);
        Servers = new Servers(() => Dining);
        Stand = Site("stand", Ids.WelcomeStand, Vector3.Zero);
    }

    /// <summary>
    /// A finished piece of the player's, or of <paramref name="owner"/>'s.
    /// </summary>
    public BuildSite Site(string id, string record, Vector3 at, int owner = 0)
    {
        var site = new BuildSite { Id = id, Record = record, Materials = [], Position = at, Complete = true, Owner = owner };
        World.Buildings.Add(site);
        return site;
    }

    /// <summary>
    /// An enlisted group of drifters of <paramref name="size"/> for the stand (or <paramref name="at"/>, owned by its owner), standing at their
    /// spots there or far off.
    /// </summary>
    public Party Party(int size, bool atStand, BuildSite? at = null)
    {
        int id = Dining.Parties.Count;
        var stand = at ?? Stand;
        var party = new Party { Tag = $"test.{id}", Kind = "drifters", Stand = stand.Id, SentAt = World.GameHours, Enlisted = true };
        party.Owner = stand.Owner;
        World.Platoons.Add(new Platoon { Id = id, Origin = 0, TemplateId = "t", Key = (ulong)id, ModTag = party.Tag });
        Dining.Restore(party);
        for (int place = 0; place < size; place++)
        {
            var spot = atStand ? Arrivals.WaitSpot(stand, place, size) : new Vector3(5000, 0, 5000);
            var who = Spawn(spot);
            Dining.Restore(new Guest { Who = World.LastingIds.GetOrGive(who), Party = party.Tag, Place = place });
        }

        return party;
    }

    /// <summary>
    /// A group of <paramref name="size"/> sitting at a table, each ready to order; sent to the stand, or to <paramref name="stand"/>.
    /// </summary>
    public Party Seated(int size, BuildSite table, BuildSite? stand = null)
    {
        var party = Party(size, atStand: false, stand);
        party.ArrivedAt = World.GameHours;
        party.Table = table.Id;
        party.SeatedAt = World.GameHours;
        foreach (var guest in Members(party))
        {
            guest.Phase = GuestPhase.Seated;
            guest.Sitting = true;
            guest.ReadyAt = 0;
        }

        return party;
    }

    /// <summary>
    /// A group's guests, in place order.
    /// </summary>
    public List<Guest> Members(Party party) => [.. Dining.Guests.Where(g => g.Party == party.Tag).OrderBy(g => g.Place)];

    /// <summary>
    /// A guest who ordered a recipe at <paramref name="hour"/>.
    /// </summary>
    public static void Order(Guest guest, string key, double hour)
    {
        guest.Phase = GuestPhase.Ordered;
        guest.Order = key;
        guest.OrderedAt = hour;
    }

    /// <summary>
    /// A guest who ordered a recipe now and was served it fresh; done eating unless <paramref name="eaten"/> is false.
    /// </summary>
    public void Eat(Guest guest, RecipeGrid grid, bool eaten = true)
    {
        Order(guest, grid.Key, World.GameHours);
        Assert.True(Dining.Serve(World, guest.Who.Value, Dish(grid, World.GameHours)));
        if (eaten) guest.EatenAt = World.Tick;
    }

    /// <summary>
    /// A dish of a recipe cooked at <paramref name="hour"/>.
    /// </summary>
    public static ItemInstance Dish(RecipeGrid grid, double hour)
    {
        var dish = new ItemInstance { Record = Ids.Dish };
        Dishes.Mark(dish, grid, Kitchen.Catalogue);
        Dishes.Stamp(dish, hour);
        return dish;
    }

    /// <summary>
    /// A steward on duty at its post at the stand, standing still; its slot.
    /// </summary>
    public int Steward()
    {
        int slot = OnJob(Stewards.Post(Stand), Stewards.Type, Stand.Id);
        Stewards.Start(World, slot, 0);
        World.Characters.Next[slot].Task = (byte)CharacterTask.Idle;
        return slot;
    }

    /// <summary>
    /// A server on duty at a table, standing still in front of it; its id.
    /// </summary>
    public CharacterId Server(BuildSite table)
    {
        int slot = OnJob(Base.FrontOf(table), Servers.Type, table.Id);
        Servers.Start(World, slot, 0);
        World.Characters.Next[slot].Task = (byte)CharacterTask.Idle;
        return World.Characters.IdOf(slot);
    }

    /// <summary>
    /// The guests' step, with no groups sent for.
    /// </summary>
    public void Step() => Dining.Step(World, new PancakesSettings());

    /// <summary>
    /// The servers' step.
    /// </summary>
    public void StepServers() => Servers.Step(World, new PancakesSettings());

    /// <summary>
    /// A person standing at a point with permanent jobs, in list order, running none; its slot.
    /// </summary>
    public int Staff(Vector3 at, params PermaJob[] jobs)
    {
        var who = Spawn(at);
        World.Characters.Cold(who.Slot)!.Jobs.AddRange(jobs);
        return who.Slot;
    }

    /// <summary>
    /// A person standing at a point, given a permanent job at a site and running its row; its slot.
    /// </summary>
    int OnJob(Vector3 at, TaskType type, string site)
    {
        var who = Spawn(at);
        var cold = World.Characters.Cold(who.Slot)!;
        cold.Jobs.Add(new PermaJob(type, site));
        cold.Running = new RunningTask(CharacterTask.Idle, type, TaskSource.Job, 0, CharacterId.None, null, 0);
        return who.Slot;
    }

    /// <summary>
    /// A person standing at a point.
    /// </summary>
    public CharacterId Spawn(Vector3 at) => World.Characters.Spawn(new CharacterHot { Position = at, Health = 100 }, new CharacterCold { Name = "G" }, 0);
}
