using HouseOfPancakes.Cooking;
using HouseOfPancakes.Records;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The steward's post goal (docs/house-of-pancakes.md "Steward"): a player's character given Seat Guests, with its jobs switch on, that has
/// nothing else to do stands at its stand's post, facing the way the stand does. A fluff goal, so the chooser weighs it only after every job and
/// every more pressing goal; the Seat Guests job takes the character from it when a group waits.
/// </summary>
public sealed class StewardPosts : IModGoal
{
    /// <summary>
    /// The goal's task type, also the row its walk and standing run on (README "Numbers").
    /// </summary>
    public static readonly TaskType Row = (TaskType)Ids.PostGoalType;

    /// <summary>
    /// How much a steward wants its post: any amount above 0 (the goal's tier, not its desire, puts it after everything else).
    /// </summary>
    public const float Want = 0.5f;

    /// <summary>
    /// The stewards, each with its stand, worked out on each check.
    /// </summary>
    Dictionary<CharacterId, string> _posts = [];

    /// <summary>
    /// How many stewards may keep a post.
    /// </summary>
    public int Count => _posts.Count;

    /// <summary>
    /// Whether <paramref name="who"/> would keep a post with nothing else to do.
    /// </summary>
    public bool Keeps(CharacterId who) => _posts.ContainsKey(who);

    /// <summary>
    /// Notes each steward and its stand, and stands one that reached its post.
    /// </summary>
    public void Step(World world)
    {
        Find(world);
        foreach (var (who, standId) in _posts)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || !ModGoals.Holds(world, slot, Row)) continue;
            if (world.Buildings.Find(standId) is { } stand) Keep(world, slot, stand);
        }
    }

    #region Goal

    /// <inheritdoc />
    float IModGoal.Desire(in ModGoalAsk ask) => _posts.ContainsKey(ask.Id) ? Want : 0;

    /// <summary>
    /// Walks the steward to its post, or stands it there when it is close.
    /// </summary>
    bool IModGoal.Start(World world, in ModGoalStart ask)
    {
        if (!_posts.TryGetValue(ask.Id, out var standId) || world.Buildings.Find(standId) is not { } stand) return false;

        var post = Stewards.Post(stand);
        if (Base.Flat(world.Characters.Next[ask.Slot].Position, post) > Stewards.Reach)
            return TaskStart.Walk(world, ask.Slot, post, SpeedMode.Walk, Row, TaskSource.Goal) == StartResult.Started;

        return Stand(world, ask.Slot, stand);
    }

    /// <summary>
    /// Nothing is held: a job, an order or anything else simply takes the steward.
    /// </summary>
    void IModGoal.End(World world, int slot, CharacterId id, TaskType type, ModGoalEnd why) { }

    #endregion

    #region Steps

    /// <summary>
    /// The characters with a Seat Guests job at a standing Welcome stand of their own played faction and their jobs switch on, each with the first
    /// such stand.
    /// </summary>
    void Find(World world)
    {
        var posts = new Dictionary<CharacterId, string>();
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
        {
            if (world.Characters.Cold(slot) is not { } cold || !Played.Faction(world, cold.Faction) || !world.Characters.Next[slot].Alive) continue;
            if ((cold.Orders & CharacterOrders.Jobs) == 0) continue;

            var stand = cold.Jobs.Where(job => job.Type == Stewards.Type && job.Site is not null)
                .Select(job => world.Buildings.Find(job.Site!))
                .FirstOrDefault(site => site is { Complete: true, Destroyed: false, Record: Ids.WelcomeStand } && site.Owner == cold.Faction);
            if (stand is not null) posts[world.Characters.IdOf(slot)] = stand.Id;
        }

        _posts = posts;
    }

    /// <summary>
    /// A steward on its walk that has stopped at its post stands there; one that stopped short walks on.
    /// </summary>
    static void Keep(World world, int slot, BuildSite stand)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        if (hot.Task == (byte)CharacterTask.GoTo) return;

        var post = Stewards.Post(stand);
        if (Base.Flat(hot.Position, post) > Stewards.Reach) TaskStart.Walk(world, slot, post, SpeedMode.Walk, Row, TaskSource.Goal);
        else if (hot.Task != (byte)CharacterTask.Idle) Stand(world, slot, stand);
    }

    /// <summary>
    /// Stands the steward still on the goal's row, facing the way the stand does.
    /// </summary>
    static bool Stand(World world, int slot, BuildSite stand)
    {
        world.Characters.Next[slot].Yaw = TownBuildings.YawOf(stand.Rotation);
        return TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, Row, TaskSource.Goal)) == StartResult.Started;
    }

    #endregion
}
