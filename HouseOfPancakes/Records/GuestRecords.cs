using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// The guests' records (docs/house-of-pancakes.md "Guests"): the guest goal, and the squad meal and steward's post goals (the player's faction only), listed in the <c>AI Goals</c> of every race and of the player's faction
/// (the lists the chooser weighs for any character; its desire is the mod's, 0 for everyone but the guests it sends), and one squad template per
/// guest kind and group size, so a group comes exactly as large as rolled.
/// </summary>
public static class GuestRecords
{
    /// <summary>
    /// The player's faction, the only base faction with <c>AI Goals</c> (Nameless).
    /// </summary>
    const string PlayerFaction = "204-gamedata.base";

    /// <summary>
    /// The tier the chooser scores the goal in: urgent (3), so a guest goes before town routines; Self preservation is urgent too and outscores it
    /// in a fight.
    /// </summary>
    const int Urgent = 3;

    /// <summary>
    /// The lowest tier (TP_FLUFF): weighed after the job pass and the other tiers, just before idling.
    /// </summary>
    const int Fluff = 1;

    /// <summary>
    /// The goal's weight in a list, in hundredths.
    /// </summary>
    const int Weight = 100;

    /// <summary>
    /// The smallest and largest group a template exists for.
    /// </summary>
    public const int FewestMembers = 2, MostMembers = 6;

    /// <summary>
    /// The member lists a guest template drops: everyone but the leader and the sized squad.
    /// </summary>
    static readonly string[] Dropped = ["squad", "squad2", "animals", "animals2", "slaves", "prisoners", "choosefrom list"];

    /// <summary>
    /// The goal, the lists that hold it and every guest template.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase game) => [Goal(), MealGoal(), PostGoal(), .. Lists(game), .. Templates(game)];

    /// <summary>
    /// The template of a group of <paramref name="size"/> (clamped to <see cref="FewestMembers"/> .. <see cref="MostMembers"/>) of the guest kind
    /// at <paramref name="kind"/> in <see cref="Guests.GuestKinds.All"/>.
    /// </summary>
    public static string Template(int kind, int size) =>
        $"{1000 + 100 * kind + Math.Clamp(size, FewestMembers, MostMembers)}-{Ids.FileName}";

    /// <summary>
    /// The goal: an urgent task of the mod's own type, aimed at the character itself.
    /// </summary>
    static FcsRecord Goal()
    {
        var record = RecordKit.New(Ids.GuestGoal, FcsRecordType.AiTask, "Dining at the restaurant");
        record.Ints["enum"] = Ids.GuestGoalType;
        record.Ints["classification"] = Urgent;
        record.Ints["targeting"] = 1;
        record.Ints["ending"] = 0;
        return record;
    }

    /// <summary>
    /// The squad meal goal: an urgent task of the mod's own type for the player's characters a dining table's Eat here button sent.
    /// </summary>
    static FcsRecord MealGoal()
    {
        var record = RecordKit.New(Ids.MealGoal, FcsRecordType.AiTask, "A meal at the restaurant");
        record.Ints["enum"] = Ids.MealGoalType;
        record.Ints["classification"] = Urgent;
        record.Ints["targeting"] = 1;
        record.Ints["ending"] = 0;
        return record;
    }

    /// <summary>
    /// The steward's post goal: a fluff task of the mod's own type, weighed after every job and every more pressing goal.
    /// </summary>
    static FcsRecord PostGoal()
    {
        var record = RecordKit.New(Ids.PostGoal, FcsRecordType.AiTask, "Keeping the restaurant's post");
        record.Ints["enum"] = Ids.PostGoalType;
        record.Ints["classification"] = Fluff;
        record.Ints["targeting"] = 1;
        record.Ints["ending"] = 0;
        return record;
    }

    /// <summary>
    /// A change of every race and of the player's faction (when the data has it) that adds the goal to its <c>AI Goals</c> (a data file's change:
    /// the record's id with flag 1, as <c>ModDataContext.Edit</c> makes it).
    /// </summary>
    static IEnumerable<FcsRecord> Lists(GameDatabase game)
    {
        var owners = game.OfType(FcsRecordType.Race)
            .Concat(game.Find(PlayerFaction) is { } faction ? [faction] : [])
            .OrderBy(r => r.StringId, StringComparer.Ordinal);
        foreach (var owner in owners)
        {
            var change = new FcsRecord { StringId = owner.StringId, RecordType = owner.Type, Name = owner.Name, Flags = 1 };
            if (owner.StringId == PlayerFaction) RecordKit.Links(change, "AI Goals", (Ids.GuestGoal, 0, Weight), (Ids.MealGoal, 0, Weight), (Ids.PostGoal, 0, Weight));
            else RecordKit.Links(change, "AI Goals", (Ids.GuestGoal, 0, Weight));
            yield return change;
        }
    }

    /// <summary>
    /// Every guest template: each kind's game template at each group size.
    /// </summary>
    static IEnumerable<FcsRecord> Templates(GameDatabase game)
    {
        for (int kind = 0; kind < Guests.GuestKinds.All.Count; kind++)
        {
            for (int size = FewestMembers; size <= MostMembers; size++) yield return Squad(game, kind, size);
        }
    }

    /// <summary>
    /// One guest template: the game template's leader, AI packages, faction and dialogue, plus <paramref name="size"/> - 1 of its first squad
    /// member (its leader again when it has none), with <c>dont multiply</c> so the world's Squad size setting leaves the size alone.
    /// </summary>
    static FcsRecord Squad(GameDatabase game, int kind, int size)
    {
        string source = Guests.GuestKinds.All[kind].Template;
        var model = game.Find(source) is { Type: FcsRecordType.SquadTemplate } found
            ? found
            : throw new InvalidOperationException($"The game data has no squad template {source}.");
        var record = RecordKit.Copy(model, Template(kind, size), $"Restaurant guests: {model.Name} ({size})", Dropped);

        record.Bools["dont multiply"] = true;
        record.Ints["num random chars"] = 0;
        RecordKit.Links(record, "squad", (Member(model), size - 1, 0));
        return record;
    }

    /// <summary>
    /// The member a guest template repeats: the game template's first squad member, else its leader.
    /// </summary>
    static string Member(GameRecord model) =>
        model.GetReferences("squad") is [var first, ..] ? first.TargetStringId : model.GetReferences("leader")[0].TargetStringId;
}
