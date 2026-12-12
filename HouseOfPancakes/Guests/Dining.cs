using System.Collections.Immutable;
using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The restaurant's guests (docs/house-of-pancakes.md "Guests"): groups sent for while the restaurant is open, walked to the Welcome stand, seated by
/// the steward at a table that fits them, and sent away after <see cref="GiveUp"/> hours unserved, after which no group comes for
/// <see cref="PauseHours"/>. The guest goal walks and sits them. <paramref name="data"/> is null in tests that never send for guests.
/// </summary>
public sealed class Dining(PopulationData? data, RngPurpose purpose, Stewards stewards) : IModGoal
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
    /// The groups sent, by tag.
    /// </summary>
    readonly Dictionary<string, Party> _parties = new(StringComparer.Ordinal);

    /// <summary>
    /// The guests, by lasting id.
    /// </summary>
    readonly Dictionary<ulong, Guest> _guests = [];

    /// <summary>
    /// The guests found in the world at the last step, by character (replaced whole, so the goal's parallel asks read a stable copy).
    /// </summary>
    Dictionary<CharacterId, Guest> _present = [];

    /// <summary>
    /// The seats of the tables.
    /// </summary>
    public Seating Seats { get; } = new();

    /// <summary>
    /// The game hour the next group may set out.
    /// </summary>
    public double NextGroupAt { get; set; }

    /// <summary>
    /// The game hour guests come again after a group left unserved; 0 while none did.
    /// </summary>
    public double PausedUntil { get; set; }

    /// <summary>
    /// Counts the groups sent; tags and rolls draw on it.
    /// </summary>
    public int Serial { get; set; }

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
    /// The serial step: a group sent for when one is due, the groups kept on course, seated or sent away, and each guest walked or sat.
    /// </summary>
    public void Step(World world, ServingMenu menu, PancakesSettings settings)
    {
        Schedule(world, menu, settings);
        StepParties(world);
        Find(world);
        foreach (var party in _parties.Values.Where(p => p.Enlisted).ToList()) Attend(world, party);
        foreach (var (who, guest) in _present)
        {
            if (guest.Phase == GuestPhase.Seated && world.Characters.TryResolveNext(who, out int slot)) KeepSeated(world, slot, guest);
        }
    }

    /// <summary>
    /// Sends for a group of a kind now, whatever the hours and pacing say (the debug row); false when it could not.
    /// </summary>
    public bool SendNow(World world, ServingMenu menu, GuestKind kind) =>
        OpenStand(world) is { } stand && Send(world, menu, stand, kind);

    /// <summary>
    /// Sends for a group when one is due: open hours, a dish on the menu, a stand with a table near it, room for another group and no pause.
    /// </summary>
    void Schedule(World world, ServingMenu menu, PancakesSettings settings)
    {
        if (settings.HoursBetweenGroups <= 0 || _parties.Count >= settings.MostGroups) return;
        if (world.GameHours < NextGroupAt || world.GameHours < PausedUntil) return;
        if (menu.Dishes.Count == 0 || !menu.IsOpen(world.GameHours % ServingMenu.DayHours) || OpenStand(world) is not { } stand) return;
        if (data is null || Arrivals.Pick(world, data, Serial, purpose) is not { } kind) return;

        NextGroupAt = world.GameHours + settings.HoursBetweenGroups;
        Send(world, menu, stand, kind);
    }

    /// <summary>
    /// Spawns a group of a kind for a stand, as large as <see cref="Arrivals.Roll"/> gives up to the menu's largest group and the stand's largest
    /// table; false when no table fits two or the game refused the spawn.
    /// </summary>
    bool Send(World world, ServingMenu menu, BuildSite stand, GuestKind kind)
    {
        int cap = Math.Min(menu.LargestGroup, Seating.MostSeats(world, stand));
        if (data is null || cap < GuestRecords.FewestMembers) return false;

        string tag = $"house.of.pancakes.guests.{Serial}";
        int size = Arrivals.Roll(world, Serial, purpose, cap);
        if (!Arrivals.Spawn(world, data, kind, size, stand, tag)) return false;

        Serial++;
        _parties[tag] = new Party { Tag = tag, Kind = kind.Key, Stand = stand.Id, SentAt = world.GameHours };
        world.Post($"{kind.Name} are on their way to the restaurant.");
        return true;
    }

    /// <summary>
    /// The first of the player's finished Welcome stands with a dining table near it; null for none.
    /// </summary>
    static BuildSite? OpenStand(World world) =>
        world.Buildings.All
            .Where(s => IsStand(world, s) && Seating.MostSeats(world, s) >= GuestRecords.FewestMembers)
            .OrderBy(s => s.Id, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>
    /// Whether a site is a finished Welcome stand of the player's.
    /// </summary>
    static bool IsStand(World world, BuildSite site) =>
        site.Record == Ids.WelcomeStand && site.Complete && !site.Destroyed && site.Owner == world.Player.Faction;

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
            var platoon = world.Platoons.All.FirstOrDefault(p => p.ModTag == party.Tag);
            if (platoon is null) Lost(world, party);
            else if (Finished(world, party)) Release(world, party, platoon);
            else Steer(world, party, platoon);
        }
    }

    /// <summary>
    /// Whether a group is done: its stand gone, on the road too long, or every guest done.
    /// </summary>
    bool Finished(World world, Party party)
    {
        if (world.Buildings.Find(party.Stand) is not { } stand || !IsStand(world, stand)) return true;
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
        string name = GuestKinds.All.FirstOrDefault(k => k.Key == party.Kind)?.Name ?? party.Kind;
        string what = party.Enlisted ? "left the world" : "never made it, likely attacked on the road";
        world.Post($"{name} on their way to the restaurant {what}.");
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

        if (world.GameHours - party.ArrivedAt > GiveUp)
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

        var taken = _parties.Values.Select(p => p.Table).OfType<string>().ToHashSet(StringComparer.Ordinal);
        int size = Members(party).Count(g => g.Phase != GuestPhase.Done);
        if (Seating.FreeTable(world, stand, size, taken) is not { } table) return;

        party.Table = table.Id;
        party.SeatedAt = world.GameHours;
        foreach (var guest in Members(party).Where(g => g.Phase == GuestPhase.Arriving)) ToSeat(world, guest);
        stewards.Escort(world, steward, Base.FrontOf(table));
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
    /// A group leaves unserved: told to the player, and no group comes for <see cref="PauseHours"/>.
    /// </summary>
    void WalkOut(World world, Party party)
    {
        foreach (var guest in Members(party)) Done(world, guest);

        PausedUntil = world.GameHours + PauseHours;
        string name = GuestKinds.All.FirstOrDefault(k => k.Key == party.Kind)?.Name ?? party.Kind;
        world.Post($"{name} left the restaurant hungry after {GiveUp:0} hours. No guests will come for {PauseHours / 24:0} days.");
    }

    /// <summary>
    /// A seated guest: sits down once it stands at its seat; one that got up sits again.
    /// </summary>
    void KeepSeated(World world, int slot, Guest guest)
    {
        if (TableOf(world, guest) is not { } table || !ModGoals.Holds(world, slot, Row)) return;

        ref readonly var hot = ref world.Characters.Next[slot];
        if (hot.Task == (byte)CharacterTask.GoTo) return;
        if (guest.Sitting && hot.Task == (byte)CharacterTask.Rest) return;
        if (Base.Flat(hot.Position, Seats.SeatAt(world, table, guest.Place)) <= Reach) Sit(world, slot, guest, table);
    }

    /// <summary>
    /// Sits the guest on its seat, facing the table, resting on the goal's row; true when it sits.
    /// </summary>
    bool Sit(World world, int slot, Guest guest, BuildSite table)
    {
        var seat = Seats.SeatAt(world, table, guest.Place);
        ref var hot = ref world.Characters.Next[slot];
        hot.Position = seat;
        hot.Yaw = Seating.FacingTable(table, seat);

        guest.Sitting = TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Rest, Row, TaskSource.Goal)) == StartResult.Started;
        return guest.Sitting;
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
    BuildSite? TableOf(World world, Guest guest) =>
        _parties.GetValueOrDefault(guest.Party)?.Table is { } id && world.Buildings.Find(id) is { } table && Seating.IsTable(world, table)
            ? table
            : null;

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
        if (guest.Phase == GuestPhase.Seated) return ToTable(world, ask.Slot, guest);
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
    bool ToTable(World world, int slot, Guest guest)
    {
        if (TableOf(world, guest) is not { } table) return false;

        var seat = Seats.SeatAt(world, table, guest.Place);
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
            if (_parties.GetValueOrDefault(guest.Party) is not { } party || double.IsNaN(party.ArrivedAt) || guest.Phase == GuestPhase.Done) continue;

            string what = guest.Phase == GuestPhase.Seated ? "a server" : "a table";
            waits[who] = new GuestWait(what, GiveUp - (world.GameHours - party.ArrivedAt));
        }

        return waits.ToImmutable();
    }

    /// <summary>
    /// The bars of each stand and table, by site id: how many wait at a stand and when guests come next; who sits at a table.
    /// </summary>
    public ImmutableDictionary<string, ImmutableArray<DiningRow>> Rows(World world)
    {
        var rows = ImmutableDictionary.CreateBuilder<string, ImmutableArray<DiningRow>>(StringComparer.Ordinal);
        foreach (var stand in world.Buildings.All.Where(s => IsStand(world, s))) rows[stand.Id] = StandRows(world, stand);
        foreach (var party in _parties.Values.Where(p => p.Table is not null))
        {
            int seated = Members(party).Count(g => g.Phase == GuestPhase.Seated);
            rows[party.Table!] = [new DiningRow("Seated", $"{KindName(party)} ({seated})", "The group the steward seated here.")];
        }

        return rows.ToImmutable();
    }

    /// <summary>
    /// A stand's bars: the guests waiting to be seated, and when the next group may come.
    /// </summary>
    ImmutableArray<DiningRow> StandRows(World world, BuildSite stand)
    {
        int waiting = _parties.Values
            .Where(p => p.Stand == stand.Id && p.Table is null && !double.IsNaN(p.ArrivedAt))
            .Sum(p => Members(p).Count(g => g.Phase == GuestPhase.Arriving));
        var waitRow = new DiningRow("Waiting to be seated", $"{waiting}", "Guests at the stand. Someone on the Seat Guests job seats them.");
        if (world.GameHours < PausedUntil)
            return [waitRow, new DiningRow("No guests for", $"{PausedUntil - world.GameHours:0} h", "A group left hungry, so word went round.")];

        return [waitRow];
    }

    /// <summary>
    /// A group's kind's name.
    /// </summary>
    static string KindName(Party party) => GuestKinds.All.FirstOrDefault(k => k.Key == party.Kind)?.Name ?? party.Kind;

    #endregion

    #region Save

    /// <summary>
    /// Writes the groups, the guests and the pacing.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(NextGroupAt);
        writer.Write(PausedUntil);
        writer.Write(Serial);
        writer.Write(_parties.Count);
        foreach (var party in _parties.Values.OrderBy(p => p.Tag, StringComparer.Ordinal)) WriteParty(writer, party);

        writer.Write(_guests.Count);
        foreach (var guest in _guests.Values.OrderBy(g => g.Who.Value)) WriteGuest(writer, guest);
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote.
    /// </summary>
    public void Read(BinaryReader reader)
    {
        _parties.Clear();
        _guests.Clear();
        _present = [];
        NextGroupAt = reader.ReadDouble();
        PausedUntil = reader.ReadDouble();
        Serial = reader.ReadInt32();
        int parties = reader.ReadInt32();
        for (int i = 0; i < parties; i++) Restore(ReadParty(reader));

        int guests = reader.ReadInt32();
        for (int i = 0; i < guests; i++) Restore(ReadGuest(reader));
    }

    /// <summary>
    /// Adds the guests to the state hash.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Serial);
        hasher.Add(_parties.Count);
        hasher.Add(_guests.Count);
        hasher.Add(_guests.Values.Count(g => g.Phase == GuestPhase.Seated));
    }

    /// <summary>
    /// Writes one group.
    /// </summary>
    static void WriteParty(BinaryWriter writer, Party party)
    {
        writer.Write(party.Tag);
        writer.Write(party.Kind);
        writer.Write(party.Stand);
        writer.Write(party.SentAt);
        writer.Write(party.Enlisted);
        writer.Write(party.ArrivedAt);
        writer.Write(party.Table ?? "");
        writer.Write(party.SeatedAt);
    }

    /// <summary>
    /// Reads one group.
    /// </summary>
    static Party ReadParty(BinaryReader reader)
    {
        var party = new Party { Tag = reader.ReadString(), Kind = reader.ReadString(), Stand = reader.ReadString(), SentAt = reader.ReadDouble() };
        party.Enlisted = reader.ReadBoolean();
        party.ArrivedAt = reader.ReadDouble();
        string table = reader.ReadString();
        party.Table = table.Length > 0 ? table : null;
        party.SeatedAt = reader.ReadDouble();
        return party;
    }

    /// <summary>
    /// Writes one guest.
    /// </summary>
    static void WriteGuest(BinaryWriter writer, Guest guest)
    {
        writer.Write(guest.Who.Value);
        writer.Write(guest.Party);
        writer.Write(guest.Place);
        writer.Write((byte)guest.Phase);
    }

    /// <summary>
    /// Reads one guest.
    /// </summary>
    static Guest ReadGuest(BinaryReader reader)
    {
        var who = new LastingId(reader.ReadUInt64());
        return new Guest { Who = who, Party = reader.ReadString(), Place = reader.ReadInt32(), Phase = (GuestPhase)reader.ReadByte() };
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
