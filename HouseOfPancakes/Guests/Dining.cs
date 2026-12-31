using System.Collections.Immutable;
using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The restaurant's guests (docs/house-of-pancakes.md "Guests"): groups sent for while the restaurant is open, walked to the Welcome stand, seated by
/// the steward at a table that fits them, ordering from the menu once a server stands at the table, eating what the server brings and paying when
/// the server brings the bill. A group unserved <see cref="GiveUp"/> hours after it arrived leaves, after which no group comes for
/// <see cref="PauseHours"/>. The guest goal walks and sits them. <paramref name="data"/> is null in tests that never send for guests;
/// <paramref name="kitchen"/> names and prices the dishes (null: no names, nothing paid); <paramref name="decorations"/> are the pieces
/// that raise the bills (null: <see cref="Decorations.Default"/>).
/// </summary>
public sealed class Dining(
    PopulationData? data, RngPurpose purpose, Stewards stewards, DiningKitchen? kitchen = null, Decorations? decorations = null) : IModGoal
{
    #region State

    /// <summary>
    /// The guest goal's task type, also the row its walks and sitting run on.
    /// </summary>
    public static readonly TaskType Row = (TaskType)Ids.GuestGoalType;

    /// <summary>
    /// How much a guest wants its goal (Bathhouse's visit).
    /// </summary>
    public const float Want = 0.7f;

    /// <summary>
    /// How near its spot a guest counts as there, in world units.
    /// </summary>
    public const float Reach = 20;

    /// <summary>
    /// How near its chair's origin a guest on the chair's task counts as sitting on it, in world units (the game sets it on the origin).
    /// </summary>
    public const float OnChair = 1;

    /// <summary>
    /// How many sit orders in a row a guest gets for its chair without sitting on it before it gives the chair up and sits on the floor.
    /// </summary>
    public const int ChairTries = 3;

    /// <summary>
    /// Game hours waited at the stand past which the group's tip drops (the owner's number).
    /// </summary>
    public const double SeatWait = 1;

    /// <summary>
    /// Game hours after reaching the stand that an unserved group leaves (the owner's number).
    /// </summary>
    public const double GiveUp = 4;

    /// <summary>
    /// Game hours no group comes after one left unserved (3 days, the owner's number, until reputation replaces it).
    /// </summary>
    public const double PauseHours = 72;

    /// <summary>
    /// Game hours a group may spend on the road before it gives up (Bathhouse's).
    /// </summary>
    public const double RoadHours = 24;

    /// <summary>
    /// The groups sent, by tag, in the order they were sent (<see cref="PartyOrder"/>): a loaded game goes through them as the running game did.
    /// </summary>
    readonly SortedDictionary<string, Party> _parties = new(PartyOrder.Instance);

    /// <summary>
    /// The guests, by lasting id, kept in id order as the save writes them, so a loaded game goes through them as the running game did.
    /// </summary>
    readonly SortedDictionary<ulong, Guest> _guests = [];

    /// <summary>
    /// The guests found in the world at the last step, by character (replaced whole, so the goal's parallel asks read a stable copy).
    /// </summary>
    Dictionary<CharacterId, Guest> _present = [];

    /// <summary>
    /// The seats of the tables.
    /// </summary>
    public Seating Seats { get; } = new();

    /// <summary>
    /// Each faction's restaurant, by faction index (<see cref="Restaurant.Unclaimed"/>: an old save's one, until the first step).
    /// </summary>
    readonly SortedDictionary<int, Restaurant> _restaurants = [];

    /// <summary>
    /// The squad meals, whose tables and chairs guests are not given; null for none.
    /// </summary>
    public Meals? Meals { get; set; }

    /// <summary>
    /// Counts the groups sent; tags and rolls draw on it.
    /// </summary>
    public int Serial { get; set; }

    /// <summary>
    /// Each faction's restaurant, by faction index.
    /// </summary>
    public IReadOnlyDictionary<int, Restaurant> Restaurants => _restaurants;

    /// <summary>
    /// The restaurant of <paramref name="faction"/>, made on first use.
    /// </summary>
    public Restaurant Restaurant(int faction)
    {
        if (!_restaurants.TryGetValue(faction, out var restaurant)) _restaurants[faction] = restaurant = new Restaurant();
        return restaurant;
    }

    /// <summary>
    /// The restaurant a group eats at: its owner's.
    /// </summary>
    public Restaurant RestaurantOf(Party party) => Restaurant(party.Owner);

    /// <summary>
    /// Hands an old save's one restaurant to the host's faction, and its groups to their stand's owner (else the host's): a save from before
    /// restaurants were kept per faction was the host's alone.
    /// </summary>
    public void Claim(World world)
    {
        int host = world.Player.Faction;
        if (host < 0) return;

        if (_restaurants.Remove(HouseOfPancakes.Guests.Restaurant.Unclaimed, out var old)) _restaurants.TryAdd(host, old);
        foreach (var party in _parties.Values.Where(p => p.Owner < 0))
            party.Owner = world.Buildings.Find(party.Stand) is { } stand && Played.Faction(world, stand.Owner) ? stand.Owner : host;
    }

    /// <summary>
    /// The groups sent.
    /// </summary>
    public IReadOnlyCollection<Party> Parties => _parties.Values;

    /// <summary>
    /// The guests.
    /// </summary>
    public IReadOnlyCollection<Guest> Guests => _guests.Values;

    /// <summary>
    /// Puts a group back (a save's, or a test's).
    /// </summary>
    public void Restore(Party party) => _parties[party.Tag] = party;

    /// <summary>
    /// Puts a guest back (a save's, or a test's).
    /// </summary>
    public void Restore(Guest guest) => _guests[guest.Who.Value] = guest;

    /// <summary>
    /// The guest of a character as of the last step; null for none.
    /// </summary>
    public Guest? GuestOf(CharacterId id) => _present.GetValueOrDefault(id);

    #endregion

    #region Stepping

    /// <summary>
    /// The serial step: an old save's restaurant claimed, a group sent for at each restaurant where one is due, the groups kept on course, seated
    /// or sent away, and each guest walked or sat.
    /// </summary>
    public void Step(World world, PancakesSettings settings)
    {
        Claim(world);
        foreach (var (faction, restaurant) in _restaurants.ToList())
        {
            if (Played.Faction(world, faction)) Schedule(world, faction, restaurant, settings);
        }

        StepParties(world);
        Find(world);
        foreach (var party in _parties.Values.Where(p => p.Enlisted).ToList()) Attend(world, party);
        foreach (var (who, guest) in _present)
        {
            if (AtTable(guest.Phase) && world.Characters.TryResolveNext(who, out int slot)) KeepSeated(world, slot, guest);
            if (guest.Phase == GuestPhase.Eating && world.Tick >= guest.EatenAt) guest.Phase = GuestPhase.Eaten;
        }
    }

    /// <summary>
    /// Whether a guest in this phase is at its table.
    /// </summary>
    public static bool AtTable(GuestPhase phase) => phase is GuestPhase.Seated or GuestPhase.Ordered or GuestPhase.Eating or GuestPhase.Eaten;

    /// <summary>
    /// Sends for a group of a kind to <paramref name="faction"/>'s restaurant now, whatever the hours and pacing say (the debug row); false when it
    /// could not.
    /// </summary>
    public bool SendNow(World world, int faction, GuestKind kind) =>
        OpenStand(world, faction) is { } stand && Send(world, Restaurant(faction), stand, kind);

    /// <summary>
    /// Sends for a group to a faction's restaurant when one is due: open hours, <see cref="ServingMenu.MinDishes"/> on the menu, a stand of the
    /// faction's with a table near it, room for another group and no pause. Once an outside group set out today, every other group due goes to
    /// Fiefdom's residents while any are free to come (<see cref="Residents"/>), in place of an outside group.
    /// </summary>
    void Schedule(World world, int faction, Restaurant restaurant, PancakesSettings settings)
    {
        var menu = restaurant.Menu;
        if (menu.GroupsPerDay <= 0 || _parties.Values.Count(p => p.Owner == faction) >= settings.MostGroups) return;
        if (world.GameHours < restaurant.NextGroupAt || world.GameHours < restaurant.PausedUntil) return;
        if (menu.Dishes.Count < ServingMenu.MinDishes || !menu.IsOpen(world.GameHours % ServingMenu.DayHours)) return;
        if (OpenStand(world, faction) is not { } stand) return;

        if (ResidentsDue(world, restaurant) && SendResidents(world, restaurant, stand))
        {
            restaurant.NextGroupAt = world.GameHours + menu.HoursBetweenGroups;
            return;
        }

        if (data is null || Arrivals.Pick(world, data, Serial, purpose, faction) is not { } kind) return;

        restaurant.NextGroupAt = world.GameHours + menu.HoursBetweenGroups;
        Send(world, restaurant, stand, kind);
    }

    /// <summary>
    /// The game day of an hour (whole days since the start).
    /// </summary>
    public static int Day(double gameHours) => (int)Math.Floor(gameHours / ServingMenu.DayHours);

    /// <summary>
    /// Whether the next group due at a restaurant may be residents: an outside group came first today and the last group was one.
    /// </summary>
    static bool ResidentsDue(World world, Restaurant restaurant) =>
        restaurant.ResidentsNext && restaurant.OutsideDay == Day(world.GameHours);

    /// <summary>
    /// Spawns a group of a kind for a stand, as large as <see cref="Arrivals.Roll"/> gives up to the menu's largest group and the stand's largest
    /// table; false when no table fits two or the game refused the spawn.
    /// </summary>
    bool Send(World world, Restaurant restaurant, BuildSite stand, GuestKind kind)
    {
        int cap = Math.Min(restaurant.Menu.LargestGroup, Seating.MostSeats(world, stand));
        if (data is null || cap < GuestRecords.FewestMembers) return false;

        string tag = $"house.of.pancakes.guests.{Serial}";
        int size = Arrivals.Roll(world, Serial, purpose, cap);
        if (!Arrivals.Spawn(world, data, kind, size, stand, tag)) return false;

        Serial++;
        _parties[tag] = new Party { Tag = tag, Kind = kind.Key, Stand = stand.Id, SentAt = world.GameHours, Owner = stand.Owner };
        restaurant.OutsideDay = Day(world.GameHours);
        restaurant.ResidentsNext = true;
        Played.Post(world, stand.Owner, $"{kind.Name} are on their way to the restaurant.");
        return true;
    }

    /// <summary>
    /// Invites a group of Fiefdom's residents free to dine (<see cref="Residents.Pick"/>, as many as <see cref="Arrivals.Roll"/> gives up to the
    /// menu's largest group and the stand's largest table, the purse holding the dearest dish on the menu): they become guests at once and walk
    /// to the stand; false when none are free.
    /// </summary>
    bool SendResidents(World world, Restaurant restaurant, BuildSite stand)
    {
        var menu = restaurant.Menu;
        int cap = Math.Min(menu.LargestGroup, Seating.MostSeats(world, stand));
        if (cap < 1) return false;

        int size = Math.Min(cap, Arrivals.Roll(world, Serial, purpose, cap));
        var diners = Residents.Pick(world, stand.Position, DearestDish(menu), size, stand.Owner, id => Busy(world, id));
        if (diners.Count == 0) return false;

        string tag = $"house.of.pancakes.residents.{Serial}";
        Serial++;
        var party = new Party { Tag = tag, Kind = Residents.Kind, Stand = stand.Id, SentAt = world.GameHours, Owner = stand.Owner };
        _parties[tag] = party;
        Enlist(world, party, diners);
        restaurant.ResidentsNext = false;
        Played.Post(world, stand.Owner, $"{Residents.Name} are coming in to eat at the restaurant.");
        return true;
    }

    /// <summary>
    /// The full worth of the dearest dish on the menu; 0 without a kitchen.
    /// </summary>
    long DearestDish(ServingMenu menu) =>
        kitchen is null ? 0 : menu.Dishes.Select(d => (long)DishValue.Worth(RecipeGrid.FromKey(d), kitchen.Catalogue)).DefaultIfEmpty(0).Max();

    /// <summary>
    /// Whether a character already eats here: a guest, or a diner at a squad meal.
    /// </summary>
    bool Busy(World world, CharacterId id) =>
        _present.ContainsKey(id) || Meals?.Diners.Any(d => world.LastingIds.Find(d.Who) == id) == true;

    /// <summary>
    /// The first of a faction's finished Welcome stands with a dining table of its own near it; null for none.
    /// </summary>
    public static BuildSite? OpenStand(World world, int faction) =>
        world.Buildings.All
            .Where(s => s.Owner == faction && IsStand(world, s) && Seating.MostSeats(world, s) >= GuestRecords.FewestMembers)
            .OrderBy(s => s.Id, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>
    /// Whether a site is a finished Welcome stand of a faction a human plays.
    /// </summary>
    static bool IsStand(World world, BuildSite site) =>
        site.Record == Ids.WelcomeStand && site.Complete && !site.Destroyed && Played.Faction(world, site.Owner);

    #endregion

    #region Parties

    /// <summary>
    /// Each group: forgotten when its platoon is gone, let go when it is done, else kept held and on course until it loads, when its members
    /// become guests.
    /// </summary>
    void StepParties(World world)
    {
        foreach (var party in _parties.Values.ToList())
        {
            if (party.Kind == Residents.Kind)
            {
                StepResidents(world, party);
                continue;
            }

            var platoon = world.Platoons.All.FirstOrDefault(p => p.ModTag == party.Tag);
            if (platoon is null) Lost(world, party);
            else if (Finished(world, party)) Release(world, party, platoon);
            else Steer(world, party, platoon);
        }
    }

    /// <summary>
    /// A residents' group, which has no platoon: let go when it is done or none of its guests is left in the world.
    /// </summary>
    void StepResidents(World world, Party party)
    {
        bool gone = Members(party).All(g => world.LastingIds.Find(g.Who).IsNone);
        if (!gone && !Finished(world, party)) return;

        foreach (var guest in Members(party)) Done(world, guest);
        Forget(party);
    }

    /// <summary>
    /// Whether a group is done: its stand gone, on the road too long, or every guest done.
    /// </summary>
    bool Finished(World world, Party party)
    {
        if (world.Buildings.Find(party.Stand) is not { } stand || !IsStand(world, stand) || stand.Owner != party.Owner) return true;
        if (double.IsNaN(party.ArrivedAt) && world.GameHours - party.SentAt > RoadHours) return true;

        return party.Enlisted && _guests.Values.Where(g => g.Party == party.Tag).All(g => g.Phase == GuestPhase.Done);
    }

    /// <summary>
    /// Keeps a group held (a load lets go of holds) and, until its members are guests, its stand-in on its way; makes them guests once it loads.
    /// </summary>
    void Steer(World world, Party party, Platoon platoon)
    {
        if (!platoon.Held) PopulationSystem.HoldPlatoon(world, platoon.Id, true);
        if (party.Enlisted || world.Buildings.Find(party.Stand) is not { } stand) return;

        PopulationSystem.SendPlatoon(world, platoon.Id, Arrivals.Flat(Arrivals.WaitSpot(stand, 0, 1)));
        if (platoon.SquadId >= 0 && world.Squads.Find(platoon.SquadId) is { } squad) Enlist(world, party, squad.Members);
    }

    /// <summary>
    /// Makes each living person of a loaded group a guest, in squad order.
    /// </summary>
    void Enlist(World world, Party party, IEnumerable<CharacterId> members)
    {
        int place = 0;
        foreach (var who in members)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { Animal: null, DiedTick: < 0 }) continue;

            var lasting = world.LastingIds.GetOrGive(who);
            _guests[lasting.Value] = new Guest { Who = lasting, Party = party.Tag, Place = place++ };
        }

        party.Enlisted = true;
    }

    /// <summary>
    /// Lets a group go: the game's travel takes its platoon back and may despawn it, and its guests' goals end.
    /// </summary>
    void Release(World world, Party party, Platoon platoon)
    {
        PopulationSystem.HoldPlatoon(world, platoon.Id, false);
        platoon.ModSpawned = false;
        platoon.ModTag = "";
        foreach (var guest in Members(party)) Done(world, guest);
        Forget(party);
    }

    /// <summary>
    /// A group whose platoon the game removed: posted and forgotten. One lost before it arrived was most likely attacked on the road.
    /// </summary>
    void Lost(World world, Party party)
    {
        string name = KindName(party);
        string what = party.Enlisted ? "left the world" : "never made it, likely attacked on the road";
        Played.Post(world, party.Owner, $"{name} on their way to the restaurant {what}.");
        Forget(party);
    }

    /// <summary>
    /// Forgets a group and its guests.
    /// </summary>
    void Forget(Party party)
    {
        _parties.Remove(party.Tag);
        foreach (var guest in Members(party).ToList()) _guests.Remove(guest.Who.Value);
    }

    /// <summary>
    /// A group's guests, in place order.
    /// </summary>
    IEnumerable<Guest> Members(Party party) => _guests.Values.Where(g => g.Party == party.Tag).OrderBy(g => g.Place);

    /// <summary>
    /// Rebuilds <see cref="_present"/>: each guest found by lasting id.
    /// </summary>
    void Find(World world)
    {
        var present = new Dictionary<CharacterId, Guest>();
        foreach (var guest in _guests.Values)
        {
            var who = world.LastingIds.Find(guest.Who);
            if (!who.IsNone) present[who] = guest;
        }

        _present = present;
    }

    #endregion

    #region Seating

    /// <summary>
    /// A group that has come: noted as arrived when one of it reaches the stand; seated once the steward is free and a table fits it; sent away
    /// hungry after <see cref="GiveUp"/> hours.
    /// </summary>
    void Attend(World world, Party party)
    {
        if (world.Buildings.Find(party.Stand) is not { } stand || Members(party).All(g => g.Phase == GuestPhase.Done)) return;

        if (double.IsNaN(party.ArrivedAt))
        {
            if (Members(party).Any(g => AtWaitSpot(world, stand, party, g))) party.ArrivedAt = world.GameHours;
            return;
        }

        if (world.GameHours - party.ArrivedAt > GiveUp && Members(party).Any(Unserved))
        {
            WalkOut(world, party);
            return;
        }

        if (party.Table is null) TrySeat(world, party, stand);
    }

    /// <summary>
    /// Seats a waiting group when the stand's steward is free and a table fits it: the steward walks to the table and the guests follow to their
    /// seats.
    /// </summary>
    void TrySeat(World world, Party party, BuildSite stand)
    {
        var steward = stewards.Free(world, stand);
        if (steward.IsNone) return;
        if (TableFor(world, party, stand, Taken()) is not { } table) return;

        party.Table = table.Id;
        party.SeatedAt = world.GameHours;
        var seated = Members(party).Where(g => g.Phase == GuestPhase.Arriving).ToList();
        GiveChairs(world, table, seated);
        GiveSpots(world, table, seated);
        foreach (var guest in seated) ToSeat(world, guest);
        stewards.Escort(world, steward, Base.FrontOf(table));
    }

    /// <summary>
    /// Whether a group waits at the stand to be seated and a table fits it: work for the stand's steward.
    /// </summary>
    public bool Seatable(World world, BuildSite stand)
    {
        var taken = Taken();
        return _parties.Values.Any(p => p.Stand == stand.Id && Waiting(p) && TableFor(world, p, stand, taken) is not null);
    }

    /// <summary>
    /// Whether a group has reached the stand and waits there for a table.
    /// </summary>
    bool Waiting(Party party) =>
        party.Table is null && !double.IsNaN(party.ArrivedAt) && Members(party).Any(g => g.Phase == GuestPhase.Arriving);

    /// <summary>
    /// The tables groups or the player's meals hold.
    /// </summary>
    HashSet<string> Taken() =>
        _parties.Values.Select(p => p.Table).OfType<string>().Concat(Meals?.Tables ?? []).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// A free table of the stand's that fits the group's guests still there; null when none does.
    /// </summary>
    BuildSite? TableFor(World world, Party party, BuildSite stand, IReadOnlySet<string> taken) =>
        Seating.FreeTable(world, stand, Members(party).Count(g => g.Phase != GuestPhase.Done), taken);

    /// <summary>
    /// Gives each guest in place order a free chair of the table (<see cref="Chairs"/>): one no other guest holds and the game would seat it on.
    /// </summary>
    void GiveChairs(World world, BuildSite table, IReadOnlyList<Guest> guests)
    {
        var held = _guests.Values.Where(g => g.Phase != GuestPhase.Done).Select(g => g.Chair).OfType<string>().Concat(Meals?.Chairs ?? [])
            .ToHashSet(StringComparer.Ordinal);
        var free = new Queue<BuildSite>(Chairs.Round(world, table).Where(c => !held.Contains(c.Id)));
        foreach (var guest in guests)
        {
            guest.Chair = null;
            while (guest.Chair is null && free.TryDequeue(out var chair))
            {
                if (CanSit(world, guest, chair.Id)) guest.Chair = chair.Id;
            }
        }
    }

    /// <summary>
    /// Whether the game would seat a guest on a chair now; true for one not in the world yet (it is asked again when it sits down).
    /// </summary>
    static bool CanSit(World world, Guest guest, string chair)
    {
        var who = world.LastingIds.Find(guest.Who);
        if (Chairs.Production(world) is not { } production || !world.Characters.TryResolveNext(who, out int slot)) return true;

        return production.CanSit(world, slot, chair) == SeatAnswer.Seated;
    }

    /// <summary>
    /// Gives each guest without a chair a floor seat of the table, those clear of the group's chairs first.
    /// </summary>
    void GiveSpots(World world, BuildSite table, IReadOnlyList<Guest> guests)
    {
        var chairs = guests.Select(g => g.Chair is null ? null : world.Buildings.Find(g.Chair)).OfType<BuildSite>().Select(c => c.Position).ToList();
        var spots = new Queue<int>(Enumerable.Range(0, Math.Max(Seating.SeatsOf(table.Record), 1))
            .OrderBy(spot => chairs.Any(at => Base.Flat(Seats.SeatAt(world, table, spot), at) <= Chairs.Clear))
            .ThenBy(spot => spot));
        foreach (var guest in guests.Where(g => g.Chair is null)) guest.Spot = spots.TryDequeue(out int spot) ? spot : guest.Place;
    }

    /// <summary>
    /// A guest is seated: its goal starts again and walks it to its seat.
    /// </summary>
    void ToSeat(World world, Guest guest)
    {
        guest.Phase = GuestPhase.Seated;
        guest.Sitting = false;
        var who = world.LastingIds.Find(guest.Who);
        if (world.Characters.TryResolveNext(who, out int slot) && ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
    }

    /// <summary>
    /// A group leaves with some of it unserved: those who ate pay, the rest leave hungry, the player is told, and no group comes for
    /// <see cref="PauseHours"/>.
    /// </summary>
    void WalkOut(World world, Party party)
    {
        if (TableOf(world, party) is { } table) Charge(world, party, table);
        if (Members(party).FirstOrDefault(Unserved) is { } speaker) Say(world, speaker, GuestLines.Leaving);
        foreach (var guest in Members(party)) Done(world, guest);

        RestaurantOf(party).History.Group(Day(world.GameHours), hungry: true);
        RestaurantOf(party).PausedUntil = world.GameHours + PauseHours;
        string left = $"{KindName(party)} left the restaurant hungry after {GiveUp:0} hours. No guests will come for {PauseHours / 24:0} days.";
        Played.Post(world, party.Owner, left);
    }

    /// <summary>
    /// Whether a guest is still here and has had no dish.
    /// </summary>
    static bool Unserved(Guest guest) => guest.Phase is GuestPhase.Arriving or GuestPhase.Seated or GuestPhase.Ordered;

    /// <summary>
    /// A seated guest: sits down once it stands at its seat; one that got up sits again.
    /// </summary>
    void KeepSeated(World world, int slot, Guest guest)
    {
        if (TableOf(world, guest) is not { } table) return;
        if (guest.Chair is { } chair)
        {
            KeepOnChair(world, slot, guest, table, chair);
            return;
        }

        if (!ModGoals.Holds(world, slot, Row)) return;

        ref readonly var hot = ref world.Characters.Next[slot];
        if (hot.Task == (byte)CharacterTask.GoTo) return;
        if (guest.Sitting && hot.Task == (byte)CharacterTask.Rest) return;
        if (Base.Flat(hot.Position, Seats.SeatAt(world, table, guest.Spot)) <= Reach) Sit(world, slot, guest, table);
    }

    /// <summary>
    /// A guest with a chair: it sits once the game has put it on the chair; one that got up while its goal holds it is seated again, or sits on
    /// the floor when the chair is lost to it (<see cref="ToTable(World, int, Guest, BuildSite)"/>).
    /// </summary>
    void KeepOnChair(World world, int slot, Guest guest, BuildSite table, string chair)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        var cold = world.Characters.Cold(slot);
        bool onIt = hot.Task == (byte)CharacterTask.Operate && cold?.OperateSite == chair;
        if (onIt && world.Buildings.Find(chair) is { } site && Base.Flat(hot.Position, site.Position) <= OnChair)
        {
            guest.ChairMisses = 0;
            if (!guest.Sitting) Seated(world, guest);
            return;
        }

        guest.Sitting = false;
        if (!onIt && ModGoals.Holds(world, slot, Row)) ToTable(world, slot, guest, table);
    }

    /// <summary>
    /// Sits the guest on its floor seat, facing the table, resting on the goal's row; true when it sits.
    /// </summary>
    bool Sit(World world, int slot, Guest guest, BuildSite table)
    {
        var seat = Seats.SeatAt(world, table, guest.Spot);
        ref var hot = ref world.Characters.Next[slot];
        hot.Position = seat;
        hot.Yaw = Seating.FacingTable(table, seat);

        if (TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Rest, Row, TaskSource.Goal)) != StartResult.Started) return false;

        Seated(world, guest);
        return true;
    }

    /// <summary>
    /// The guest sits at its table: the first time, it is ready to order 10 to 30 seconds later.
    /// </summary>
    void Seated(World world, Guest guest)
    {
        guest.Sitting = true;
        if (guest.ReadyAt < 0) guest.ReadyAt = world.Tick + Delay(world, guest, OrderSalt);
    }

    /// <summary>
    /// The visit ends; the guest goes when its group does.
    /// </summary>
    void Done(World world, Guest guest)
    {
        guest.Phase = GuestPhase.Done;
        guest.Sitting = false;
        var who = world.LastingIds.Find(guest.Who);
        if (world.Characters.TryResolveNext(who, out int slot) && ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
    }

    /// <summary>
    /// Whether a guest stands at its spot in front of the stand.
    /// </summary>
    bool AtWaitSpot(World world, BuildSite stand, Party party, Guest guest)
    {
        var who = world.LastingIds.Find(guest.Who);
        if (!world.Characters.TryResolveNext(who, out int slot)) return false;

        return Base.Flat(world.Characters.Next[slot].Position, WaitSpot(stand, party, guest)) <= Reach;
    }

    /// <summary>
    /// A guest's spot in front of the stand, beside its group.
    /// </summary>
    Vector3 WaitSpot(BuildSite stand, Party party, Guest guest) => Arrivals.WaitSpot(stand, guest.Place, Members(party).Count());

    /// <summary>
    /// The table a guest's group was seated at; null before, or when it is gone.
    /// </summary>
    BuildSite? TableOf(World world, Guest guest) => _parties.GetValueOrDefault(guest.Party) is { } party ? TableOf(world, party) : null;

    /// <summary>
    /// The table a group was seated at; null before, or when it is gone.
    /// </summary>
    static BuildSite? TableOf(World world, Party party) =>
        party.Table is { } id && world.Buildings.Find(id) is { } table && Seating.IsTable(world, table) ? table : null;

    #endregion

    #region Service

    /// <summary>
    /// Seconds after first sitting down before a guest is ready to order, and seconds a guest eats: each rolled between these.
    /// </summary>
    public const float FewestSeconds = 10, MostSeconds = 30;

    /// <summary>
    /// Seconds a server stands at a table before the first order (the owner's "about 5 seconds").
    /// </summary>
    public const float ServerPause = 5;

    /// <summary>
    /// The order delay roll's counter salt.
    /// </summary>
    const ulong OrderSalt = 0x0DE2_5A17;

    /// <summary>
    /// The eating time roll's counter salt.
    /// </summary>
    const ulong EatSalt = 0xEA75_0D15;

    /// <summary>
    /// The dish choice roll's counter salt.
    /// </summary>
    const ulong DishSalt = 0xD15C_401C;

    /// <summary>
    /// The recipes guests of <paramref name="owner"/>'s restaurant are waiting for and how many of each, the oldest order first.
    /// </summary>
    public IEnumerable<(string Key, int Count)> Wanted(int owner) =>
        _guests.Values
            .Where(g => g.Phase == GuestPhase.Ordered && g.Order is not null && _parties.GetValueOrDefault(g.Party)?.Owner == owner)
            .GroupBy(g => g.Order!, StringComparer.Ordinal)
            .OrderBy(g => g.Min(x => x.OrderedAt))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.Count()));

    /// <summary>
    /// The seated groups at tables within <see cref="Seating.Reach"/> of <paramref name="anchor"/> with someone still to order, not in
    /// <paramref name="attended"/>, the longest seated first.
    /// </summary>
    public IEnumerable<(Party Party, BuildSite Table)> ToOrder(World world, BuildSite anchor, IReadOnlySet<string> attended) =>
        Served(world, anchor, attended).Where(p => Members(p.Party).Any(g => g.Phase == GuestPhase.Seated));

    /// <summary>
    /// The seated groups at tables within reach of <paramref name="anchor"/>, not in <paramref name="attended"/>, whose guests have all eaten.
    /// </summary>
    public IEnumerable<(Party Party, BuildSite Table)> BillDue(World world, BuildSite anchor, IReadOnlySet<string> attended) =>
        Served(world, anchor, attended).Where(p => Members(p.Party).Where(g => g.Phase != GuestPhase.Done).All(g => g.Phase == GuestPhase.Eaten)
            && Members(p.Party).Any(g => g.Phase == GuestPhase.Eaten));

    /// <summary>
    /// The guests at tables within reach of <paramref name="anchor"/> waiting for a dish, not in <paramref name="claimed"/>, the oldest order
    /// first.
    /// </summary>
    public IEnumerable<(Guest Guest, BuildSite Table)> Hungry(World world, BuildSite anchor, IReadOnlySet<ulong> claimed) =>
        Served(world, anchor, new HashSet<string>())
            .SelectMany(p => Members(p.Party).Where(g => g.Phase == GuestPhase.Ordered && !claimed.Contains(g.Who.Value)).Select(g => (g, p.Table)))
            .OrderBy(x => x.g.OrderedAt)
            .ThenBy(x => x.g.Who.Value);

    /// <summary>
    /// The guest with a lasting id; null for none.
    /// </summary>
    public Guest? Find(ulong who) => _guests.GetValueOrDefault(who);

    /// <summary>
    /// The group with a tag; null for none.
    /// </summary>
    public Party? PartyOf(string tag) => _parties.GetValueOrDefault(tag);

    /// <summary>
    /// A server stands at a group's table: each seated guest ready to order (sitting long enough, and the server there <see cref="ServerPause"/>
    /// seconds) orders from its restaurant's menu. True once nobody at the table is left to order.
    /// </summary>
    public bool TakeOrders(World world, Party party, long serverSince, PancakesSettings settings)
    {
        var menu = RestaurantOf(party).Menu;
        if (world.Tick - serverSince < Ticks(world, ServerPause)) return false;

        foreach (var guest in Members(party).Where(g => g.Phase == GuestPhase.Seated && g.Sitting && g.ReadyAt >= 0 && world.Tick >= g.ReadyAt))
            Order(world, guest, menu, settings);

        return Members(party).All(g => g.Phase != GuestPhase.Seated);
    }

    /// <summary>
    /// What a group at a table ordered, as the server calls it at the stove.
    /// </summary>
    public string Call(Party party)
    {
        var dishes = Members(party)
            .Where(g => g.Order is not null && g.Phase == GuestPhase.Ordered)
            .GroupBy(g => g.Order!, StringComparer.Ordinal)
            .Select(g => g.Count() == 1 ? NameOf(g.Key) : $"{g.Count()} {NameOf(g.Key)}");
        return GuestLines.Call(string.Join(" and ", dishes));
    }

    /// <summary>
    /// A server brings a guest its dish: the guest starts eating, the dish is fresh when cooked within <see cref="Bills.FreshHours"/>. False when
    /// the guest is not waiting for this dish.
    /// </summary>
    public bool Serve(World world, ulong who, ItemInstance dish)
    {
        if (Find(who) is not { Phase: GuestPhase.Ordered } guest || Dishes.KeyOf(dish) != guest.Order) return false;

        guest.Phase = GuestPhase.Eating;
        guest.ServedAt = world.GameHours;
        guest.Fresh = Dishes.IsFresh(dish, world.GameHours, Bills.FreshHours);
        guest.EatenAt = world.Tick + Delay(world, guest, EatSalt);
        return true;
    }

    /// <summary>
    /// The tables whose group has ordered and not yet paid, each with what the orders are worth at full worth (100%: before the recipes' quality
    /// and the service, <see cref="Bills"/>); none without a kitchen.
    /// </summary>
    public IEnumerable<(BuildSite Table, long Worth)> OpenBills(World world)
    {
        if (kitchen is null) yield break;

        foreach (var party in _parties.Values.OrderBy(p => p.Tag, StringComparer.Ordinal))
        {
            var orders = Members(party).Where(g => g.Order is not null && AtTable(g.Phase)).ToList();
            if (orders.Count == 0 || TableOf(world, party) is not { } table) continue;

            yield return (table, orders.Sum(g => (long)DishValue.Worth(RecipeGrid.FromKey(g.Order!), kitchen.Catalogue)));
        }
    }

    /// <summary>
    /// A server brings a group the bill: every guest who ate pays and the group leaves happy, the sum floating up over the table as a shop's sale
    /// does.
    /// </summary>
    public void Settle(World world, Party party)
    {
        if (TableOf(world, party) is not { } table) return;

        long paid = Charge(world, party, table);
        RestaurantOf(party).History.Group(Day(world.GameHours), hungry: false);
        world.Floaters?.Enqueue(Floater.Price(CharacterId.None, table.Position, paid));
        if (Members(party).FirstOrDefault(g => g.Phase == GuestPhase.Done) is { } speaker) Say(world, speaker, GuestLines.Paying);
        Played.Post(world, party.Owner, $"{KindName(party)} paid {paid} cats.");
    }

    /// <summary>
    /// Every guest of a group who ate pays its bill (<see cref="Bills"/>), noted in its restaurant's <see cref="History"/>, and is done; what they
    /// paid together.
    /// </summary>
    long Charge(World world, Party party, BuildSite table)
    {
        long paid = 0;
        int near = (decorations ?? Decorations.Default).Near(world, table);
        var history = RestaurantOf(party).History;
        int today = Day(world.GameHours);
        foreach (var guest in Members(party).Where(g => g.Phase is GuestPhase.Eating or GuestPhase.Eaten && g.Order is not null))
        {
            var (bill, satisfaction) = BillOf(guest, party, near);
            long pays = Pays(world, guest, party, bill);
            history.Meal(today, pays, satisfaction);
            paid += pays;
            Done(world, guest);
        }

        Played.Pay(world, party.Owner, paid);
        return paid;
    }

    /// <summary>
    /// What a guest pays of its bill: all of it, but a resident pays from its household's purse, as much as is in it.
    /// </summary>
    static long Pays(World world, Guest guest, Party party, long bill)
    {
        if (party.Kind != Residents.Kind) return bill;

        var who = world.LastingIds.Find(guest.Who);
        return !who.IsNone && world.Characters.TryResolveNext(who, out int slot) ? Residents.Take(world, slot, bill) : 0;
    }

    /// <summary>
    /// Whether a guest's order repeats one a guest before it in its group ordered.
    /// </summary>
    bool Repeats(Guest guest, Party party) => Members(party).Any(g => g.Place < guest.Place && g.Order == guest.Order);

    /// <summary>
    /// What a guest who ate pays, its dish's worth times one plus the recipe's quality and its service's, and its satisfaction: those two
    /// added, in percent.
    /// </summary>
    (long Bill, int Satisfaction) BillOf(Guest guest, Party party, int decorations)
    {
        if (kitchen is null) return (0, 0);

        var grid = RecipeGrid.FromKey(guest.Order!);
        var service = new Bills.Service(guest.ServedAt - guest.OrderedAt, guest.Fresh, decorations, party.WaitedLong, RestaurantOf(party).Menu.Dishes.Count, Repeats(guest, party));
        int quality = DishValue.Quality(grid, kitchen.Catalogue);
        return (Bills.Bill(DishValue.Worth(grid, kitchen.Catalogue), quality, service), quality + service.Percent);
    }

    /// <summary>
    /// A guest orders a dish picked at random from the menu (among those nobody in its group ordered yet, while there are any), says it, and the order flashes on screen when the setting is on; with nothing on the
    /// menu it orders nothing and leaves.
    /// </summary>
    void Order(World world, Guest guest, ServingMenu menu, PancakesSettings settings)
    {
        if (menu.Dishes.Count == 0)
        {
            Done(world, guest);
            return;
        }

        var taken = _guests.Values.Where(g => g.Party == guest.Party && g.Order is not null).Select(g => g.Order!).ToHashSet(StringComparer.Ordinal);
        var fresh = menu.Dishes.Where(d => !taken.Contains(d)).ToList();
        var choices = fresh.Count > 0 ? fresh : [.. menu.Dishes];
        float roll = Rng.Float(Rng.Hash(world.Seed, guest.Who.Value, purpose, DishSalt ^ (ulong)world.Tick));
        string key = choices[(int)(roll * choices.Count) % choices.Count];
        guest.Order = key;
        guest.OrderedAt = world.GameHours;
        guest.Phase = GuestPhase.Ordered;
        kitchen?.Ordered(key);

        string dish = NameOf(key);
        var who = world.LastingIds.Find(guest.Who);
        Say(world, guest, GuestLines.Ordering(dish, guest.Who.Value));
        if (settings.FlashOrders && _parties.GetValueOrDefault(guest.Party) is { } party)
            Played.Post(world, party.Owner, $"{world.Characters.NameOf(who)} ordered {dish}.");
    }

    /// <summary>
    /// The groups seated at tables of <paramref name="anchor"/>'s owner within reach of it, not in <paramref name="attended"/>, the longest
    /// seated first.
    /// </summary>
    IEnumerable<(Party Party, BuildSite Table)> Served(World world, BuildSite anchor, IReadOnlySet<string> attended)
    {
        foreach (var party in _parties.Values.OrderBy(p => p.SeatedAt).ThenBy(p => p.Tag, StringComparer.Ordinal))
        {
            if (attended.Contains(party.Tag) || TableOf(world, party) is not { } table || table.Owner != anchor.Owner) continue;
            if (Base.Flat(table.Position, anchor.Position) <= Seating.Reach) yield return (party, table);
        }
    }

    /// <summary>
    /// A recipe's name in the save's book; its key without a kitchen.
    /// </summary>
    string NameOf(string key) => kitchen?.Name(key) ?? key;

    /// <summary>
    /// A guest's line over its head.
    /// </summary>
    static void Say(World world, Guest guest, string line)
    {
        var who = world.LastingIds.Find(guest.Who);
        if (!who.IsNone) world.Bark(who, line);
    }

    /// <summary>
    /// A wait of <see cref="FewestSeconds"/> to <see cref="MostSeconds"/> in ticks, rolled for a guest.
    /// </summary>
    long Delay(World world, Guest guest, ulong salt)
    {
        float roll = Rng.Float(Rng.Hash(world.Seed, guest.Who.Value, purpose, salt ^ (ulong)world.Tick));
        return Ticks(world, FewestSeconds + roll * (MostSeconds - FewestSeconds));
    }

    /// <summary>
    /// Seconds as ticks.
    /// </summary>
    static long Ticks(World world, float seconds) => (long)Math.Ceiling(seconds / world.TickSeconds);

    #endregion

    #region Goal

    /// <inheritdoc />
    float IModGoal.Desire(in ModGoalAsk ask) => _present.TryGetValue(ask.Id, out var guest) && guest.Phase != GuestPhase.Done ? Want : 0;

    /// <summary>
    /// Walks the guest to its spot at the stand, or stands it there; a seated guest walks to its seat, or sits there.
    /// </summary>
    bool IModGoal.Start(World world, in ModGoalStart ask)
    {
        if (!_present.TryGetValue(ask.Id, out var guest) || _parties.GetValueOrDefault(guest.Party) is not { } party) return false;
        if (AtTable(guest.Phase)) return ToTable(world, ask.Slot, guest);
        if (world.Buildings.Find(party.Stand) is not { } stand) return false;

        var spot = WaitSpot(stand, party, guest);
        if (Base.Flat(world.Characters.Next[ask.Slot].Position, spot) <= Reach)
            return TaskStart.Become(world, ask.Slot, CharacterTask.Idle, Row, TaskSource.Goal) == StartResult.Started;

        return TaskStart.Walk(world, ask.Slot, spot, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;
    }

    /// <summary>
    /// Nothing to undo: the goal starts again while the guest is here.
    /// </summary>
    void IModGoal.End(World world, int slot, CharacterId id, TaskType type, ModGoalEnd why)
    {
    }

    /// <summary>
    /// Walks a seated guest to its seat, or sits it down there.
    /// </summary>
    bool ToTable(World world, int slot, Guest guest) => TableOf(world, guest) is { } table && ToTable(world, slot, guest, table);

    /// <summary>
    /// Has the game seat a guest on its chair (it walks there and sits); one the chair is lost to (taken, gone, or sent there
    /// <see cref="ChairTries"/> times without sitting: someone else keeps getting there first) walks to its floor seat, or sits down there,
    /// instead.
    /// </summary>
    bool ToTable(World world, int slot, Guest guest, BuildSite table)
    {
        if (guest.Chair is { } chair && ++guest.ChairMisses <= ChairTries
            && Chairs.Production(world)?.SitOn(world, slot, chair, Row, TaskSource.Goal) == SeatAnswer.Seated)
            return true;

        guest.Chair = null;
        var seat = Seats.SeatAt(world, table, guest.Spot);
        if (Base.Flat(world.Characters.Next[slot].Position, seat) <= Reach) return Sit(world, slot, guest, table);

        return TaskStart.Walk(world, slot, seat, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;
    }

    #endregion

    #region Views

    /// <summary>
    /// What each guest is waiting for and the game hours before its group leaves, by character, for the character panel.
    /// </summary>
    public ImmutableDictionary<CharacterId, GuestWait> Waits(World world)
    {
        var waits = ImmutableDictionary.CreateBuilder<CharacterId, GuestWait>();
        foreach (var (who, guest) in _present)
        {
            var party = _parties.GetValueOrDefault(guest.Party);
            if (party is null || double.IsNaN(party.ArrivedAt) || WaitingFor(guest) is not { } what) continue;

            waits[who] = new GuestWait(what, GiveUp - (world.GameHours - party.ArrivedAt));
        }

        return waits.ToImmutable();
    }

    /// <summary>
    /// What a guest is waiting for; null when it is not waiting (eating, or leaving).
    /// </summary>
    string? WaitingFor(Guest guest) => guest.Phase switch
    {
        GuestPhase.Arriving => "a table",
        GuestPhase.Seated => "a server",
        GuestPhase.Ordered => $"the {NameOf(guest.Order!)}",
        GuestPhase.Eaten => "the bill",
        _ => null,
    };

    /// <summary>
    /// The bars of each stand and table, by site id: how many wait at a stand and any pause; each guest's order at a table.
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<DiningRow>> Rows(World world)
    {
        var rows = ImmutableDictionary.CreateBuilder<string, ImmutableArray<DiningRow>>(StringComparer.Ordinal);
        foreach (var stand in world.Buildings.All.Where(s => IsStand(world, s))) rows[stand.Id] = StandRows(world, stand);
        foreach (var party in _parties.Values.Where(p => p.Table is not null)) rows[party.Table!] = TableRows(world, party);

        return rows.ToImmutable();
    }

    /// <summary>
    /// A table's bars: the group seated there, then each guest's order and how it stands.
    /// </summary>
    ImmutableArray<DiningRow> TableRows(World world, Party party)
    {
        var rows = ImmutableArray.CreateBuilder<DiningRow>();
        int seated = Members(party).Count(g => AtTable(g.Phase));
        rows.Add(new DiningRow("Seated", $"{KindName(party)} ({seated})", "The group the steward seated here."));
        foreach (var guest in Members(party).Where(g => g.Order is not null && AtTable(g.Phase)))
        {
            string state = guest.Phase == GuestPhase.Ordered ? $"{world.GameHours - guest.OrderedAt:0.0} h" : "served";
            rows.Add(new DiningRow(NameOf(guest.Order!), state, "An order. Past 2 hours the tip drops, past 3 hours more."));
        }

        return rows.ToImmutable();
    }

    /// <summary>
    /// A stand's bars: the guests waiting to be seated, and any pause.
    /// </summary>
    ImmutableArray<DiningRow> StandRows(World world, BuildSite stand)
    {
        int waiting = _parties.Values
            .Where(p => p.Stand == stand.Id && Waiting(p))
            .Sum(p => Members(p).Count(g => g.Phase == GuestPhase.Arriving));
        var waitRow = new DiningRow("Waiting to be seated", $"{waiting}", "Guests at the stand. Someone on the Seat Guests job seats them.");
        double pausedUntil = _restaurants.GetValueOrDefault(stand.Owner)?.PausedUntil ?? 0;
        if (world.GameHours < pausedUntil)
            return [waitRow, new DiningRow("No guests for", $"{pausedUntil - world.GameHours:0} h", "A group left hungry, so word went round.")];

        return [waitRow];
    }

    /// <summary>
    /// A group's kind's name.
    /// </summary>
    static string KindName(Party party) =>
        party.Kind == Residents.Kind ? Residents.Name : GuestKinds.All.FirstOrDefault(k => k.Key == party.Kind)?.Name ?? party.Kind;

    #endregion

    #region Save

    /// <summary>
    /// Writes the groups, the guests and the pacing (<see cref="DiningSave"/>).
    /// </summary>
    public void Write(BinaryWriter writer) => DiningSave.Write(writer, this);

    /// <summary>
    /// Reads what <see cref="Write"/> wrote, in save format <paramref name="version"/>.
    /// </summary>
    public void Read(BinaryReader reader, int version = DiningSave.Version)
    {
        Reset();
        DiningSave.Read(reader, this, version);
    }

    /// <summary>
    /// Forgets every restaurant, group and guest (a save from before the guests holds none).
    /// </summary>
    public void Reset()
    {
        _parties.Clear();
        _guests.Clear();
        _restaurants.Clear();
        _present = [];
    }

    /// <summary>
    /// Adds the guests to the state hash.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Serial);
        hasher.Add(_restaurants.Count);
        foreach (var (faction, restaurant) in _restaurants)
        {
            hasher.Add(faction);
            restaurant.Hash(ref hasher);
        }

        hasher.Add(_parties.Count);
        hasher.Add(_guests.Count);
        foreach (var phase in _guests.Values.OrderBy(g => g.Who.Value).Select(g => g.Phase)) hasher.Add((int)phase);
    }

    #endregion
}

/// <summary>
/// What a guest waits for and the game hours left before its group leaves.
/// </summary>
public readonly record struct GuestWait(string What, double HoursLeft)
{
    /// <summary>
    /// The status box's label.
    /// </summary>
    public string Label => $"Waiting for {What}";

    /// <summary>
    /// The status box's value.
    /// </summary>
    public string Value => $"{Math.Max(0, HoursLeft):0.0} h left";

    /// <summary>
    /// The status box's tooltip.
    /// </summary>
    public string Tooltip => $"This guest is waiting for {What}. The group leaves hungry in {Math.Max(0, HoursLeft):0.0} hours.";
}

/// <summary>
/// A bar on a stand's or table's panel: its name, value and tooltip.
/// </summary>
public sealed record DiningRow(string Name, string Value, string Tooltip);
