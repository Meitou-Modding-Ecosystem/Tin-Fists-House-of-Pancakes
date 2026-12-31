using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The Seat Guests job (docs/house-of-pancakes.md "Steward"): offered on the Welcome stand, a permanent job. It runs while a group waits that a
/// table fits or a group is being walked to its table (<paramref name="dining"/>; none: never). The steward stands at its post beside the stand's
/// painted front, facing out; when a group is seated it walks them to their table and comes back. With nothing to do it gives way to its other
/// jobs; with none left, <see cref="StewardPosts"/> stands it at its post.
/// </summary>
public sealed class Stewards(Func<Dining?>? dining = null) : IJobSource
{
    /// <summary>
    /// The job's task type (README "Numbers").
    /// </summary>
    public const int Job = 5302;

    /// <summary>
    /// The job's name in the job list.
    /// </summary>
    public const string Name = "Seat Guests";

    /// <summary>
    /// How near its post or a table counts as arrived, in world units.
    /// </summary>
    public const float Reach = 25;

    /// <summary>
    /// A steward on duty: its job's index, its stand, and the table it is walking a group to (null at its post).
    /// </summary>
    sealed record Duty(int Job, string Stand)
    {
        /// <summary>
        /// The job's index, kept in step with the list as the player reorders or shortens it (<see cref="JobOf"/>).
        /// </summary>
        public int Job { get; set; } = Job;

        /// <summary>
        /// Where it walks a group to; null when it keeps its post.
        /// </summary>
        public Vector3? Escort { get; set; }
    }

    /// <summary>
    /// The stewards on duty.
    /// </summary>
    readonly Dictionary<CharacterId, Duty> _duty = [];

    /// <summary>
    /// The job's task type.
    /// </summary>
    public static TaskType Type => (TaskType)Job;

    /// <summary>
    /// The job offer: the stand's right-click menu shows "Work as: Seat Guests".
    /// </summary>
    public static ModJobOffer Offer => new(Type, [Ids.WelcomeStand], "Work as: " + Name, ModJobTakers.People);

    /// <summary>
    /// How many stewards are on duty.
    /// </summary>
    public int OnDuty => _duty.Count;

    /// <summary>
    /// Where a stand's steward keeps its post: the stand's use node, beside its painted front (<see cref="KitchenRecords.StandSpot"/>).
    /// </summary>
    public static Vector3 Post(BuildSite stand) => Base.At(stand, KitchenRecords.StandSpot);

    #region Chooser

    /// <inheritdoc />
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (StandOf(world, slot, k) is not { } stand) return DecisionCheck.No(null);

        var duty = DutyOf(world, slot, k);
        if (duty?.Escort is not null) return DecisionCheck.Runs;
        if (!Seatable(world, stand)) return DecisionCheck.No("no guests waiting to be seated");

        return duty is null ? DecisionCheck.Run : DecisionCheck.Runs;
    }

    /// <inheritdoc />
    public void Start(World world, int slot, int k)
    {
        if (StandOf(world, slot, k) is not { } stand) return;

        var who = world.Characters.IdOf(slot);
        if (!_duty.TryGetValue(who, out var duty) || JobOf(world, slot, duty) != k) _duty[who] = duty = new Duty(k, stand.Id);
        duty.Job = k;

        Walk(world, slot, duty, duty.Escort ?? Post(stand));
    }

    /// <inheritdoc />
    public void Stop(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (!_duty.TryGetValue(who, out var duty) || JobOf(world, slot, duty) != k) return;

        _duty.Remove(who);
        TaskStart.Stand(world.Characters, slot);
    }

    #endregion

    #region Stepping

    /// <summary>
    /// Each steward: one back at its table walks back to its post; one at its post stands there.
    /// </summary>
    public void Step(World world)
    {
        foreach (var (who, duty) in _duty.ToList())
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || !OnRow(world, slot) || JobOf(world, slot, duty) < 0
                || world.Buildings.Find(duty.Stand) is not { } stand)
            {
                _duty.Remove(who);
                continue;
            }

            duty.Job = JobOf(world, slot, duty);
            StepOne(world, slot, duty, stand);
        }
    }

    /// <summary>
    /// The steward of a stand free to seat a group: on duty, standing at its post; none when there is none.
    /// </summary>
    public CharacterId Free(World world, BuildSite stand)
    {
        foreach (var (who, duty) in _duty.OrderBy(d => d.Key.Slot))
        {
            if (duty.Stand != stand.Id || duty.Escort is not null || !world.Characters.TryResolveNext(who, out int slot)) continue;
            if (Arrived(world, slot, Post(stand))) return who;
        }

        return CharacterId.None;
    }

    /// <summary>
    /// Sends a steward to walk a group to a table.
    /// </summary>
    public void Escort(World world, CharacterId who, Vector3 table)
    {
        if (!_duty.TryGetValue(who, out var duty) || !world.Characters.TryResolveNext(who, out int slot)) return;

        duty.Escort = table;
        Walk(world, slot, duty, table);
    }

    /// <summary>
    /// One steward's step: walking a group to its table until it gets there, then back to its post, where it stands; one that stopped short walks
    /// on.
    /// </summary>
    static void StepOne(World world, int slot, Duty duty, BuildSite stand)
    {
        if (duty.Escort is { } table)
        {
            if (!Arrived(world, slot, table))
            {
                if (!Walking(world, slot)) Walk(world, slot, duty, table);
                return;
            }

            duty.Escort = null;
            Walk(world, slot, duty, Post(stand));
            return;
        }

        var post = Post(stand);
        if (!Arrived(world, slot, post))
        {
            if (!Walking(world, slot)) Walk(world, slot, duty, post);
            return;
        }

        if (world.Characters.Next[slot].Task != (byte)CharacterTask.Idle) Stay(world, slot, duty, stand);
    }

    /// <summary>
    /// Walks to a point on the job's row.
    /// </summary>
    static void Walk(World world, int slot, Duty duty, Vector3 to) =>
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.GoTo, Type, TaskSource.Job) { Point = to, Job = duty.Job });

    /// <summary>
    /// Stands at the post on the job's row, facing the way the stand does.
    /// </summary>
    static void Stay(World world, int slot, Duty duty, BuildSite stand)
    {
        world.Characters.Next[slot].Yaw = TownBuildings.YawOf(stand.Rotation);
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, Type, TaskSource.Job) { Job = duty.Job });
    }

    #endregion

    #region Reading

    /// <summary>
    /// The steward's duty at job <paramref name="k"/> while it still runs the job's row; null otherwise.
    /// </summary>
    Duty? DutyOf(World world, int slot, int k) =>
        _duty.TryGetValue(world.Characters.IdOf(slot), out var duty) && JobOf(world, slot, duty) == k && OnRow(world, slot) ? duty : null;

    /// <summary>
    /// Whether a group waits at the stand and a table fits it.
    /// </summary>
    bool Seatable(World world, BuildSite stand) => dining?.Invoke()?.Seatable(world, stand) == true;

    /// <summary>
    /// The Welcome stand of the steward's job <paramref name="k"/>, built and standing; null for another job.
    /// </summary>
    static BuildSite? StandOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;
        if (jobs[k] is not { Site: { } site } job || job.Type != Type) return null;

        return world.Buildings.Find(site) is { Complete: true, Destroyed: false, Record: Ids.WelcomeStand } stand ? stand : null;
    }

    /// <summary>
    /// The index of the steward's job now: the running job's while it is on the job's row, which the game keeps pointing at its job when the player
    /// moves or removes jobs in the list (-1 once its job left the list); else the index it went on duty with.
    /// </summary>
    static int JobOf(World world, int slot, Duty duty) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job, Implicit: false } run && run.Row == Type ? run.Job : duty.Job;

    /// <summary>
    /// Whether the steward still runs the job's row (another task, an order or a fight takes it off duty).
    /// </summary>
    static bool OnRow(World world, int slot) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job } run && run.Row == Type;

    /// <summary>
    /// Whether the steward stands near a point and has stopped walking.
    /// </summary>
    static bool Arrived(World world, int slot, Vector3 point) =>
        Base.Flat(world.Characters.Next[slot].Position, point) <= Reach && !Walking(world, slot);

    /// <summary>
    /// Whether the steward is walking.
    /// </summary>
    static bool Walking(World world, int slot) => world.Characters.Next[slot].Task == (byte)CharacterTask.GoTo;

    #endregion
}
