using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace HouseOfPancakes.Records;

/// <summary>
/// The mod's animations (docs/house-of-pancakes.md "Animations"): an ANIMATION_FILE naming the clip files in items/animations (one per body
/// skeleton), linked to every race built on the game's human skeletons, and an ANIMATION record per clip, so a character can hold it as a mod clip
/// (<c>CharacterCold.ModClip</c>).
/// </summary>
public static class AnimationRecords
{
    /// <summary>
    /// The clip a server talks in while it stands at a table (Kenshi Animations' <c>kr_stand_and_chat</c>, copied under the mod's own name).
    /// </summary>
    public const string ServerTalkClip = "houseofpancakes_server_talk";

    /// <summary>
    /// The length of <see cref="ServerTalkClip"/>, in seconds.
    /// </summary>
    public const float ServerTalkSeconds = 5.1667f;

    /// <summary>
    /// The clip files' names, for the game's male and female skeletons.
    /// </summary>
    public const string MaleName = "houseofpancakes_male.skeleton", FemaleName = "houseofpancakes_female.skeleton";

    /// <summary>
    /// The clip files as the game links them.
    /// </summary>
    const string MaleFile = $@".\mods\{KitchenRecords.ModFolder}\items\animations\{MaleName}",
        FemaleFile = $@".\mods\{KitchenRecords.ModFolder}\items\animations\{FemaleName}";

    /// <summary>
    /// The folder of the game's human body meshes (humans, shek, hivers, skeletons, fishmen): every mesh in it uses male_skeleton or
    /// female_skeleton, except the Hive Queen's.
    /// </summary>
    const string HumanoidMeshes = "data/character/meshes/";

    /// <summary>
    /// The one mesh in <see cref="HumanoidMeshes"/> with a skeleton of its own.
    /// </summary>
    const string QueenMesh = "hive_queen.mesh";

    /// <summary>
    /// The folder fitted bodies sit in, in any mod: races fitted onto the game's human skeletons (Kenshi Races' convention, read from the data
    /// only).
    /// </summary>
    const string FittedBodies = "/items/races/";

    /// <summary>
    /// The clips' records and the animation file.
    /// </summary>
    public static IEnumerable<FcsRecord> Build()
    {
        yield return Clip(Ids.ServerTalkAnimation, ServerTalkClip);

        var file = RecordKit.New(Ids.Animations, FcsRecordType.AnimationFile, "House of Pancakes animations");
        file.Filenames["male animation"] = MaleFile;
        file.Filenames["female animation"] = FemaleFile;
        yield return file;
    }

    /// <summary>
    /// Adds the animation file to the <c>animation files</c> of every race on the human skeletons loaded before the mod
    /// (<see cref="OnHumanSkeleton"/>); returns how many. A race a mod below this one in the mod list adds does not get it.
    /// </summary>
    public static int LinkRaces(ModDataContext context)
    {
        var races = context.Data.OfType(FcsRecordType.Race).Where(r => OnHumanSkeleton(r.GetPath("male mesh"))).ToList();
        foreach (var race in races) context.Edit(race.StringId).References["animation files"] = [new FcsReference(Ids.Animations, 0, 0, 0)];
        return races.Count;
    }

    /// <summary>
    /// Whether a race whose <c>male mesh</c> is <paramref name="maleMesh"/> is on the game's human skeletons, so the clips' bones fit it: one of the
    /// game's human meshes (not the Hive Queen's), or a fitted body in some mod's <see cref="FittedBodies"/>.
    /// </summary>
    public static bool OnHumanSkeleton(string maleMesh)
    {
        string mesh = maleMesh.Replace('\\', '/').TrimStart('.', '/').ToLowerInvariant();
        bool human = mesh.StartsWith(HumanoidMeshes, StringComparison.Ordinal) && !mesh.EndsWith(QueenMesh, StringComparison.Ordinal);
        return human || mesh.Contains(FittedBodies, StringComparison.Ordinal);
    }

    /// <summary>
    /// A clip a character holds whole-body and looped, never picked as an idle or a movement (category 0, no idle flag or move speed).
    /// </summary>
    static FcsRecord Clip(string id, string clip)
    {
        var record = RecordKit.New(id, FcsRecordType.Animation, clip);
        record.Strings["anim name"] = clip;
        record.Strings["layer"] = "all";
        record.Bools["loop"] = true;
        record.Floats["play speed"] = 1;
        record.Ints["category"] = 0;
        return record;
    }
}
