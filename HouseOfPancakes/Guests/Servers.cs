using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Guests;

/// <summary>
/// What a server is doing: taking a table's orders, calling them at the stove, fetching a dish, bringing it, or bringing the bill.
/// </summary>
public enum ServerWork : byte
{
    /// <summary>
    /// Standing at a table while its guests order.
    /// </summary>
    Orders,

    /// <summary>
    /// Calling the orders at the stove.
    /// </summary>
    Call,

    /// <summary>
    /// Fetching a dish from a serving table or stove.
    /// </summary>
    Fetch,

    /// <summary>
    /// Bringing a dish to the guest who ordered it.
    /// </summary>
    Deliver,

    /// <summary>
    /// Bringing a group its bill.
    /// </summary>
    Bill,
}

/// <summary>
/// The Serve Tables job (docs/house-of-pancakes.md "Server"): offered on the dining tables, a permanent job serving every table within 100 m of the
/// table it was given at. A free server, in this order: brings a dish it carries to the guest who ordered it, brings a group that has eaten its
/// bill, takes a seated group's orders and calls them at the stove, fetches an ordered dish from the base's serving tables or stoves, else stands
/// at its table. The job runs only while there is such work, or it keeps its post when it has no other job (<see cref="Posts"/>).
/// </summary>
public sealed class Servers(Func<Dining> dining) : IJobSource
{
    /// <summary>
    /// The job's task type (README "Numbers").
    /// </summary>
    public const int Job = 5304;

    /// <summary>
    /// The job's name in the job list.
    /// </summary>
    public const string Name = "Serve Tables";

    /// <summary>
    /// How near a stop counts as arrived, in world units.
    /// </summary>
    public const float Reach = 25;

    /// <summary>
    /// How long a server stays talking after calling orders at the stove or handing over a dish or the bill, in seconds: one play of its talking
    /// clip.
    /// </summary>
    public const float TalkSeconds = AnimationRecords.ServerTalkSeconds;

    /// <summary>
    /// One piece of work: what, where to stand, and its target (a group's tag, a guest's lasting id, the site holding a dish or the stove the
    /// orders are called at).
    /// </summary>
    public sealed record Errand(ServerWork Work, Vector3 Point, string? Party = null, ulong Guest = 0, string? Site = null)
    {
        /// <summary>
        /// The tick the server reached the stop; -1 while walking.
        /// </summary>
        public long Since { get; set; } = -1;

        /// <summary>
        /// Whether the orders have been called, or the dish or the bill handed over, the server still talking there (<see cref="TalkSeconds"/>).
        /// </summary>
        public bool Handed { get; set; }

        /// <summary>
        /// Whether the server talks on this errand: once there, taking orders, calling them at the stove, or bringing a dish or the bill.
        /// </summary>
        public bool Talking => Since >= 0 && Work is not ServerWork.Fetch;
    }

    /// <summary>
    /// A server on duty: its job's index, the table it was given the job at, and its errand (null while it stands at its table).
    /// </summary>
    sealed record Duty(int Job, string Table)
    {
        /// <summary>
        /// The job's index, kept in step with the list as the player reorders or shortens it (<see cref="JobOf"/>).
        /// </summary>
        public int Job { get; set; } = Job;

        /// <summary>
        /// The errand under way; null when free.
        /// </summary>
        public Errand? Errand { get; set; }
    }

    /// <summary>
    /// The servers on duty.
    /// </summary>
    readonly Dictionary<CharacterId, Duty> _duty = [];

    /// <summary>
    /// The job's task type.
    /// </summary>
    public static TaskType Type => (TaskType)Job;

    /// <summary>
    /// The job offer: every dining table's right-click menu shows "Work as: Serve Tables".
    /// </summary>
    public static ModJobOffer Offer => new(Type, [Ids.Table2, Ids.Table4, Ids.Table6], "Work as: " + Name, ModJobTakers.People);

    /// <summary>
    /// How many servers are on duty.
    /// </summary>
    public int OnDuty => _duty.Count;

    /// <summary>
    /// A server's errand; null when free or not on duty.
    /// </summary>
    public Errand? ErrandOf(CharacterId who) => _duty.GetValueOrDefault(who)?.Errand;

    #region Chooser

    /// <inheritdoc />
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (TableOf(world, slot, k) is not { } table) return DecisionCheck.No(null);

        var duty = DutyOf(world, slot, k);
        if (duty?.Errand is not null) return DecisionCheck.Runs;
        if (Next(world, slot, table) is null && !Posts.Keeps(world, slot, Type)) return DecisionCheck.No("no table needs serving");

        return duty is null ? DecisionCheck.Run : DecisionCheck.Runs;
    }

    /// <inheritdoc />
    public void Start(World world, int slot, int k)
    {
        if (TableOf(world, slot, k) is not { } table) return;

        var who = world.Characters.IdOf(slot);
        if (!_duty.TryGetValue(who, out var duty) || JobOf(world, slot, duty) != k) _duty[who] = duty = new Duty(k, table.Id);
        duty.Job = k;

        Walk(world, slot, duty, duty.Errand?.Point ?? Base.FrontOf(table));
    }

    /// <inheritdoc />
    public void Stop(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (!_duty.TryGetValue(who, out var duty) || JobOf(world, slot, duty) != k) return;

        _duty.Remove(who);
        Talk(world, slot, null);
        TaskStart.Stand(world.Characters, slot);
    }

    #endregion

    #region Stepping

    /// <summary>
    /// Each server: a free one picks its next errand; one under way walks on, or does the errand's work once there.
    /// </summary>
    public void Step(World world, ServingMenu menu, PancakesSettings settings)
    {
        foreach (var (who, duty) in _duty.OrderBy(d => d.Key.Slot).ToList())
        {
            if (!world.Characters.TryResolveNext(who, out int slot)) _duty.Remove(who);
            else if (!OnRow(world, slot) || JobOf(world, slot, duty) < 0 || world.Buildings.Find(duty.Table) is not { } table) Leave(world, slot, who);
            else
            {
                duty.Job = JobOf(world, slot, duty);
                StepOne(world, slot, who, duty, table, menu, settings);
            }
        }
    }

    /// <summary>
    /// One server on duty: a free one picks its next errand; one under way walks on, or does the errand's work once there. It talks at a table
    /// or the stove (<see cref="Talk"/>).
    /// </summary>
    void StepOne(World world, int slot, CharacterId who, Duty duty, BuildSite table, ServingMenu menu, PancakesSettings settings)
    {
        duty.Errand ??= Next(world, slot, table);
        if (duty.Errand is { } errand) Run(world, slot, who, duty, errand, menu, settings);
        else Keep(world, slot, duty, Base.FrontOf(table));

        Talk(world, slot, duty.Errand);
    }

    /// <summary>
    /// Takes a server off duty (another task, an order or a fight took it off the job's row, or its table is gone), its talking stopped.
    /// </summary>
    void Leave(World world, int slot, CharacterId who)
    {
        _duty.Remove(who);
        Talk(world, slot, null);
    }

    /// <summary>
    /// Plays the talking clip while the server talks at a table or the stove (<see cref="Errand.Talking"/>), until the next step; stops it
    /// otherwise, so it never walks off still talking.
    /// </summary>
    static void Talk(World world, int slot, Errand? errand)
    {
        if (world.Characters.Cold(slot) is not { } cold) return;

        if (errand?.Talking == true) cold.ModClip = new ModClip(AnimationRecords.ServerTalkClip, world.Tick + PancakesSystem.CheckEveryTicks);
        else if (cold.ModClip?.Name == AnimationRecords.ServerTalkClip) cold.ModClip = null;
    }

    /// <summary>
    /// Turns a server arrived to talk to face what it talks at: the stove it calls orders at, else its group's table.
    /// </summary>
    void Face(World world, int slot, Errand errand)
    {
        if (!errand.Talking) return;

        string? facing = errand.Work == ServerWork.Call ? errand.Site : dining().PartyOf(errand.Party ?? "")?.Table;
        if (world.Buildings.Find(facing ?? "") is not { } piece) return;

        world.Characters.Next[slot].Yaw = Seating.FacingTable(piece, world.Characters.Next[slot].Position);
    }

    /// <summary>
    /// Walks an errand on, and does its work once there; a finished errand frees the server.
    /// </summary>
    void Run(World world, int slot, CharacterId who, Duty duty, Errand errand, ServingMenu menu, PancakesSettings settings)
    {
        if (errand.Since < 0)
        {
            if (!Arrived(world, slot, errand.Point))
            {
                if (!Walking(world, slot)) Walk(world, slot, duty, errand.Point);
                return;
            }

            errand.Since = world.Tick;
            Stay(world, slot, duty);
            Face(world, slot, errand);
        }

        if (Work(world, slot, who, errand, menu, settings) is var next && next != errand) duty.Errand = next;
    }

    /// <summary>
    /// Does an errand's work at its stop: the errand again while it is not done, the next errand it leads to, or null when done.
    /// </summary>
    Errand? Work(World world, int slot, CharacterId who, Errand errand, ServingMenu menu, PancakesSettings settings)
    {
        var guests = dining();
        switch (errand.Work)
        {
            case ServerWork.Orders:
                if (guests.PartyOf(errand.Party!) is not { } party) return null;
                if (!guests.TakeOrders(world, party, errand.Since, menu, settings)) return errand;

                return StoveCall(world, party);
            case ServerWork.Call:
                if (!errand.Handed && guests.PartyOf(errand.Party!) is { } called) world.Bark(who, guests.Call(called));
                return Talked(world, errand);
            case ServerWork.Fetch:
                return Fetched(world, slot, errand);
            case ServerWork.Deliver:
                if (!errand.Handed) Deliver(world, slot, errand);
                return Talked(world, errand);
            default:
                if (!errand.Handed && guests.PartyOf(errand.Party!) is { } billed) guests.Settle(world, billed);
                return Talked(world, errand);
        }
    }

    /// <summary>
    /// After the orders are called, or a dish or the bill handed over: the errand again while the server is still talking, null once it has talked
    /// <see cref="TalkSeconds"/> since it arrived.
    /// </summary>
    static Errand? Talked(World world, Errand errand)
    {
        errand.Handed = true;
        return world.Tick - errand.Since >= (long)Math.Ceiling(TalkSeconds / world.TickSeconds) ? null : errand;
    }

    /// <summary>
    /// The server's next errand from its table: a carried dish to its guest, a bill, a group's orders, then an ordered dish to fetch; null for none.
    /// </summary>
    Errand? Next(World world, int slot, BuildSite table)
    {
        var guests = dining();
        var claimed = Claimed();
        if (CarriedDelivery(world, slot, table, claimed) is { } delivery) return delivery;

        var attended = Attended();
        if (guests.BillDue(world, table, attended).FirstOrDefault() is ({ } due, { } dueTable))
            return new Errand(ServerWork.Bill, Base.FrontOf(dueTable), due.Tag);
        if (guests.ToOrder(world, table, attended).FirstOrDefault() is ({ } seated, { } seatedTable))
            return new Errand(ServerWork.Orders, Base.FrontOf(seatedTable), seated.Tag);

        return Fetch(world, table, claimed);
    }

    /// <summary>
    /// After a group's orders, the walk to the base's nearest Restaurant Stove to call them; null with no stove.
    /// </summary>
    static Errand? StoveCall(World world, Party party)
    {
        if (world.Buildings.Find(party.Table ?? "") is not { } table) return null;

        var stove = Base.PiecesOf(world, table).Where(p => p.Record == Ids.Stove).MinBy(p => Base.Flat(p.Position, table.Position));
        return stove is null ? null : new Errand(ServerWork.Call, Base.FrontOf(stove), party.Tag, Site: stove.Id);
    }

    /// <summary>
    /// A dish the server carries brought to a waiting guest who ordered it; null when it carries none such.
    /// </summary>
    Errand? CarriedDelivery(World world, int slot, BuildSite table, IReadOnlySet<ulong> claimed)
    {
        if (Goods.Carried(world, slot) is not { } carried) return null;

        foreach (var (guest, at) in dining().Hungry(world, table, claimed))
        {
            if (carried.Items.Any(i => Dishes.KeyOf(i) == guest.Order))
                return new Errand(ServerWork.Deliver, Base.FrontOf(at), guest.Party, guest.Who.Value);
        }

        return null;
    }

    /// <summary>
    /// An ordered dish waiting in the base's serving tables or stoves (serving tables first, the oldest dish first), to fetch for the guest who
    /// ordered it; null for none.
    /// </summary>
    Errand? Fetch(World world, BuildSite table, IReadOnlySet<ulong> claimed)
    {
        foreach (var (guest, _) in dining().Hungry(world, table, claimed))
        {
            if (Base.DishesOf(world, table, guest.Order!).FirstOrDefault() is ({ } site, _))
                return new Errand(ServerWork.Fetch, Base.FrontOf(site), guest.Party, guest.Who.Value, site.Id);
        }

        return null;
    }

    /// <summary>
    /// Takes the guest's dish from the serving table or stove into the server's hands and sets off to bring it; null when it is gone.
    /// </summary>
    Errand? Fetched(World world, int slot, Errand errand)
    {
        var guest = dining().Find(errand.Guest);
        if (guest?.Order is not { } key || world.Buildings.Find(errand.Site ?? "") is not { } site) return null;
        if (Goods.StoreOf(world, site) is not { } store || Goods.Carried(world, slot) is not { } carried) return null;
        if (Base.OldestOf(world, site, key) is not { } dish || dining().PartyOf(guest.Party) is not { Table: { } tableId }) return null;
        if (world.Buildings.Find(tableId) is not { } table) return null;

        store.Remove(dish);
        if (!carried.Add(dish))
        {
            store.Add(dish);
            return null;
        }

        world.Machines.Touch();
        return new Errand(ServerWork.Deliver, Base.FrontOf(table), guest.Party, guest.Who.Value);
    }

    /// <summary>
    /// Gives the guest its dish from the server's hands.
    /// </summary>
    void Deliver(World world, int slot, Errand errand)
    {
        var guest = dining().Find(errand.Guest);
        if (guest?.Order is not { } key || Goods.Carried(world, slot) is not { } carried) return;
        if (carried.Items.Find(i => Dishes.KeyOf(i) == key) is not { } dish || !dining().Serve(world, errand.Guest, dish)) return;

        carried.Remove(dish);
    }

    /// <summary>
    /// The guests some server is fetching or bringing a dish for.
    /// </summary>
    HashSet<ulong> Claimed() =>
        [.. _duty.Values.Select(d => d.Errand).Where(e => e?.Work is ServerWork.Fetch or ServerWork.Deliver).Select(e => e!.Guest)];

    /// <summary>
    /// The groups some server is taking orders from or bringing the bill.
    /// </summary>
    HashSet<string> Attended() =>
        new(_duty.Values.Select(d => d.Errand).Where(e => e?.Work is ServerWork.Orders or ServerWork.Bill).Select(e => e!.Party!),
            StringComparer.Ordinal);

    /// <summary>
    /// A free server keeps to its table: walks back there, then stands.
    /// </summary>
    static void Keep(World world, int slot, Duty duty, Vector3 post)
    {
        if (!Arrived(world, slot, post))
        {
            if (!Walking(world, slot)) Walk(world, slot, duty, post);
            return;
        }

        if (world.Characters.Next[slot].Task != (byte)CharacterTask.Idle) Stay(world, slot, duty);
    }

    /// <summary>
    /// Walks to a point on the job's row.
    /// </summary>
    static void Walk(World world, int slot, Duty duty, Vector3 to) =>
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.GoTo, Type, TaskSource.Job) { Point = to, Job = duty.Job });

    /// <summary>
    /// Stands where it is on the job's row.
    /// </summary>
    static void Stay(World world, int slot, Duty duty) =>
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, Type, TaskSource.Job) { Job = duty.Job });

    #endregion

    #region Reading

    /// <summary>
    /// The server's duty at job <paramref name="k"/> while it still runs the job's row; null otherwise.
    /// </summary>
    Duty? DutyOf(World world, int slot, int k) =>
        _duty.TryGetValue(world.Characters.IdOf(slot), out var duty) && JobOf(world, slot, duty) == k && OnRow(world, slot) ? duty : null;

    /// <summary>
    /// The dining table of the server's job <paramref name="k"/>, built and standing; null for another job.
    /// </summary>
    static BuildSite? TableOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;
        if (jobs[k] is not { Site: { } site } job || job.Type != Type) return null;

        return world.Buildings.Find(site) is { } table && Seating.IsTable(world, table) ? table : null;
    }

    /// <summary>
    /// The index of the server's job now: the running job's while it is on the job's row, which the game keeps pointing at its job when the player
    /// moves or removes jobs in the list (-1 once its job left the list); else the index it went on duty with.
    /// </summary>
    static int JobOf(World world, int slot, Duty duty) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job, Implicit: false } run && run.Row == Type ? run.Job : duty.Job;

    /// <summary>
    /// Whether the server still runs the job's row (another task, an order or a fight takes it off duty).
    /// </summary>
    static bool OnRow(World world, int slot) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job } run && run.Row == Type;

    /// <summary>
    /// Whether the server stands near a point and has stopped walking.
    /// </summary>
    static bool Arrived(World world, int slot, Vector3 point) =>
        Base.Flat(world.Characters.Next[slot].Position, point) <= Reach && !Walking(world, slot);

    /// <summary>
    /// Whether the server is walking.
    /// </summary>
    static bool Walking(World world, int slot) => world.Characters.Next[slot].Task == (byte)CharacterTask.GoTo;

    #endregion
}
