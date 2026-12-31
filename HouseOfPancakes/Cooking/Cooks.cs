using HouseOfPancakes.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// A cook's errand under way: the job's index in the cook's list, the stops left, and when the current stop's work ends (NaN while walking).
/// </summary>
public sealed class Errand(int job, Queue<Leg> legs)
{
    /// <summary>
    /// The job's index in the cook's job list.
    /// </summary>
    public int Job { get; } = job;

    /// <summary>
    /// The stops left, the current first.
    /// </summary>
    public Queue<Leg> Legs { get; } = legs;

    /// <summary>
    /// The game hour the current stop's work ends; NaN while walking to it.
    /// </summary>
    public double WorkUntil { get; set; } = double.NaN;

    /// <summary>Last game hour accounted for, including time away from the stove.</summary>
    double _through;

    /// <summary>Start a fresh clock only on arrival, never when the chooser resumes the same stop.</summary>
    internal void Begin(double now)
    {
        _through = now;
        WorkUntil = now + Legs.Peek().Hours;
    }

    /// <summary>Credit each slice of stove work once, up to the end of the dish.</summary>
    internal void Train(double now, CharacterCold? cook, XpService xp)
    {
        if (double.IsNaN(WorkUntil) || !Legs.Peek().IsCooking) return;

        double end = Math.Min(now, WorkUntil);
        if (end <= _through) return;
        float seconds = (float)((end - _through) * World.SecondsPerGameHour);
        _through = end;
        if (cook is not { Stats: { } stats, Race: { } race }) return;

        // ProductionSystem.OperateXp uses 0.5 for Cooking. Continuous applies race and game XP settings.
        xp.Continuous(stats, race, StatsEnumerated.Cooking, seconds, 0.5f, ExperienceSource.Work);
    }
}

/// <summary>
/// The Cook job (docs/house-of-pancakes.md "Cook"): offered on the Restaurant Stove; the chooser asks it whether the cook has an errand
/// (<see cref="CookPlan"/>), starts it, and the system's slow step walks it stop by stop.
/// </summary>
public sealed class Cooks(CookPlan plans, XpService xp) : IJobSource
{
    /// <summary>
    /// The job's task type (README "Numbers").
    /// </summary>
    public const int Job = 5301;

    /// <summary>
    /// The job's name in the job list.
    /// </summary>
    public const string Name = "Cook";

    /// <summary>
    /// How near a stop counts as arrived, in world units.
    /// </summary>
    public const float Reach = 25;

    /// <summary>
    /// The errands under way, by cook.
    /// </summary>
    readonly Dictionary<CharacterId, Errand> _errands = [];

    /// <summary>
    /// The job's task type.
    /// </summary>
    public static TaskType Type => (TaskType)Job;

    /// <summary>
    /// The job offer: the stove's right-click menu shows "Work as: Cook".
    /// </summary>
    public static ModJobOffer Offer => new(Type, [Ids.Stove], "Work as: " + Name, ModJobTakers.People);

    /// <summary>
    /// How many errands are under way.
    /// </summary>
    public int Busy => _errands.Count;

    #region Chooser

    /// <inheritdoc />
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (StoveOf(world, slot, k) is not { } stove) return DecisionCheck.No(null);
        if (_errands.TryGetValue(world.Characters.IdOf(slot), out var errand) && errand.Job == k) return DecisionCheck.Runs;

        return plans.Plan(world, slot, stove) is not null ? DecisionCheck.Run : DecisionCheck.No(null);
    }

    /// <inheritdoc />
    public void Start(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (_errands.TryGetValue(who, out var current) && current.Job == k)
        {
            Resume(world, slot, current);
            return;
        }

        if (StoveOf(world, slot, k) is not { } stove || plans.Plan(world, slot, stove) is not { Count: > 0 } legs) return;

        var errand = new Errand(k, legs);
        _errands[who] = errand;
        Walk(world, slot, errand);
    }

    /// <inheritdoc />
    public void Stop(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (!_errands.TryGetValue(who, out var errand) || errand.Job != k) return;

        _errands.Remove(who);
        TaskStart.Stand(world.Characters, slot);
    }

    #endregion

    #region Stepping

    /// <summary>
    /// Walks every errand on: arriving starts a stop's work, finished work runs its step and moves to the next stop.
    /// </summary>
    public void Step(World world)
    {
        foreach (var (who, errand) in _errands.ToList())
        {
            if (!world.Characters.TryResolveNext(who, out int slot)) _errands.Remove(who);
            else if (!OnRow(world, slot)) _errands.Remove(who);
            else StepOne(world, slot, who, errand);
        }
    }

    /// <summary>
    /// The work bars of the cooks working at a stop that shows one.
    /// </summary>
    public IEnumerable<(CharacterId Who, TaskBar Bar)> Bars(World world)
    {
        foreach (var (who, errand) in _errands)
        {
            if (double.IsNaN(errand.WorkUntil) || errand.Legs.Peek() is not { Bar: { } caption, Hours: > 0 } leg) continue;

            double done = 1 - (errand.WorkUntil - world.GameHours) / leg.Hours;
            yield return (who, new TaskBar(caption, (float)Math.Clamp(done, 0, 1)));
        }
    }

    /// <summary>
    /// One errand's step.
    /// </summary>
    void StepOne(World world, int slot, CharacterId who, Errand errand)
    {
        var leg = errand.Legs.Peek();
        if (double.IsNaN(errand.WorkUntil))
        {
            if (!Arrived(world, slot, leg)) return;

            errand.Begin(world.GameHours);
            Work(world, slot, errand);
        }
        else if (leg.IsCooking)
        {
            var cook = Arrived(world, slot, leg) && StoveOf(world, slot, errand.Job) is not null ? world.Characters.Cold(slot) : null;
            errand.Train(world.GameHours, cook, xp);
        }

        if (world.GameHours < errand.WorkUntil) return;

        errand.Legs.Dequeue();
        errand.WorkUntil = double.NaN;
        if (!leg.Done(world, slot) || errand.Legs.Count == 0) Finish(world, slot, who);
        else Walk(world, slot, errand);
    }

    /// <summary>
    /// Goes on with an errand the chooser restarted: walking, or working where it stopped.
    /// </summary>
    static void Resume(World world, int slot, Errand errand)
    {
        if (double.IsNaN(errand.WorkUntil)) Walk(world, slot, errand);
        else Work(world, slot, errand);
    }

    /// <summary>
    /// Walks to the current stop on the job's row.
    /// </summary>
    static void Walk(World world, int slot, Errand errand)
    {
        var request = new TaskRequest(CharacterTask.GoTo, Type, TaskSource.Job) { Point = errand.Legs.Peek().Point, Job = errand.Job };
        TaskStart.Start(world, slot, request);
    }

    /// <summary>
    /// Stands working at the current stop on the job's row.
    /// </summary>
    static void Work(World world, int slot, Errand errand) =>
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, Type, TaskSource.Job) { Job = errand.Job });

    /// <summary>
    /// Ends the errand and lets the chooser pick the cook's next task.
    /// </summary>
    void Finish(World world, int slot, CharacterId who)
    {
        _errands.Remove(who);
        TaskStart.Stand(world.Characters, slot);
        if (world.Characters.Cold(slot) is { } cold) DecisionSystem.Request(cold);
    }

    #endregion

    #region Reading

    /// <summary>
    /// What the stove's cook does, or why it does nothing, for the stove's panel: the first cook working it, else the first given the job there.
    /// </summary>
    public string Status(World world, BuildSite stove)
    {
        var cooks = CooksAt(world, stove.Id).ToList();
        if (cooks.Count == 0) return "No cook. Pick Work as: Cook on the stove";

        foreach (int slot in cooks)
        {
            if (_errands.ContainsKey(world.Characters.IdOf(slot))) return plans.Decide(world, slot, stove).Why;
        }

        var (legs, why) = plans.Decide(world, cooks[0], stove);
        return legs is null ? why : why + ". The cook has not started yet";
    }

    /// <summary>
    /// The slots of the characters given the Cook job at the stove.
    /// </summary>
    static IEnumerable<int> CooksAt(World world, string stove)
    {
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
        {
            if (world.Characters.Cold(slot)?.Jobs is not { } jobs) continue;
            if (jobs.Any(job => job is { Site: { } site } && job.Type == Type && site == stove)) yield return slot;
        }
    }

    /// <summary>
    /// The stove of the cook's job <paramref name="k"/>, built and standing; null for another job.
    /// </summary>
    static BuildSite? StoveOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;
        if (jobs[k] is not { Site: { } site } job || job.Type != Type) return null;

        return world.Buildings.Find(site) is { Complete: true, Destroyed: false, Record: Ids.Stove } stove ? stove : null;
    }

    /// <summary>
    /// Whether the cook still runs the job's row (another task, an order or a fight ends the errand).
    /// </summary>
    static bool OnRow(World world, int slot) =>
        world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job } run && run.Row == Type;

    /// <summary>
    /// Whether the cook stands at the stop and has stopped walking.
    /// </summary>
    static bool Arrived(World world, int slot, Leg leg)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        return Base.Flat(hot.Position, leg.Point) <= Reach && hot.Task != (byte)CharacterTask.GoTo;
    }

    #endregion
}
