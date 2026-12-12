using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// Shared steps for making the mod's records from the merged game data: finding a stand-in record, copying it, and linking records.
/// </summary>
static class RecordKit
{
    /// <summary>
    /// The build menu category every restaurant building is listed under.
    /// </summary>
    public const string BuildCategory = "RESTAURANT";

    /// <summary>
    /// Lists the piece in the restaurant build menu with its text, building a player outpost where it stands.
    /// </summary>
    public static void Listed(FcsRecord record, string text)
    {
        record.Strings["building category"] = BuildCategory;
        record.Strings["Description"] = text;
        record.Bools["creates player town"] = true;
    }

    /// <summary>
    /// A new record, as a mod file adds one.
    /// </summary>
    public static FcsRecord New(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// The game's record of <paramref name="type"/> with string id <paramref name="id"/>, else the first by string id named
    /// <paramref name="name"/>. Throws when the game has neither, so a missing stand-in fails the generator instead of writing a broken file.
    /// </summary>
    public static GameRecord Model(GameDatabase game, FcsRecordType type, string id, string name) =>
        game.Find(id) is { } byId && byId.Type == type
            ? byId
            : game.OfType(type)
                .Where(r => r.Name == name)
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .FirstOrDefault()
            ?? throw new InvalidOperationException($"The game data has no {type} '{name}' ({id}).");

    /// <summary>
    /// A copy of <paramref name="model"/> under a new id and name: every field, and every link but those named in <paramref name="skip"/>.
    /// </summary>
    public static FcsRecord Copy(GameRecord model, string id, string name, params string[] skip)
    {
        var record = New(id, model.Type, name);
        CopyFields(model, record);
        foreach (string list in model.ReferenceLists)
        {
            if (skip.Contains(list)) continue;

            record.References[list] = [.. model.GetReferences(list).Select(Link)];
        }

        return record;
    }

    /// <summary>
    /// The game's use node (<c>n-use node</c>, node type 4): an instance of it on a building is a spot its workers and users stand at.
    /// </summary>
    public const string UseNode = "1183-gamedata.base";

    /// <summary>
    /// The way a use node's worker faces, in the building's frame: towards the building (from in front of it) or the way the building faces.
    /// </summary>
    public const float FacingIn = MathF.PI, FacingOut = 0;

    /// <summary>
    /// Gives a building use nodes in a row <paramref name="front"/> in front of its centre (local +Z) at each local X of <paramref name="across"/>,
    /// their workers facing <paramref name="yaw"/> (<see cref="FacingIn"/>, <see cref="FacingOut"/>). With two or more the engine walks its
    /// operators, haulers and users to the one nearest them instead of the nearest side of its footprint (engine docs/game/buildings-production.md
    /// "Work distance"); one is where the game's town workers stand.
    /// </summary>
    public static void UseNodes(FcsRecord record, float front, float yaw, params float[] across)
    {
        // The engine reads a node's facing as its instance's yaw less a quarter turn (FixtureRegistry.UnscaledUseNodes).
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw + MathF.PI / 2);
        for (int k = 0; k < across.Length; k++)
        {
            var node = new FcsInstance { Id = $"use-{k}", Target = UseNode, Position = new Vector3(across[k], 0, front), Rotation = rotation };
            record.Instances.Add(node);
        }
    }

    /// <summary>
    /// Sets <paramref name="list"/> of <paramref name="record"/> to a copy of <paramref name="from"/>'s links in that list.
    /// </summary>
    public static void CopyLinks(GameRecord from, FcsRecord record, string list) =>
        record.References[list] = [.. from.GetReferences(list).Select(Link)];

    /// <summary>
    /// Sets <paramref name="list"/> to links to <paramref name="targets"/>, each with the values (v0, v1).
    /// </summary>
    public static void Links(FcsRecord record, string list, params (string Target, int V0, int V1)[] targets) =>
        record.References[list] = [.. targets.Select(t => new FcsReference(t.Target, t.V0, t.V1, 0))];

    /// <summary>
    /// Copies every field of a merged record but its links.
    /// </summary>
    static void CopyFields(GameRecord from, FcsRecord to)
    {
        foreach (var (key, value) in from.Bools) to.Bools[key] = value;
        foreach (var (key, value) in from.Floats) to.Floats[key] = value;
        foreach (var (key, value) in from.Ints) to.Ints[key] = value;
        foreach (var (key, value) in from.Vector3S) to.Vector3S[key] = value;
        foreach (var (key, value) in from.Vector4S) to.Vector4S[key] = value;
        foreach (var (key, value) in from.Strings) to.Strings[key] = value;
        foreach (var (key, value) in from.Filenames) to.Filenames[key] = value;
    }

    /// <summary>
    /// A merged link as a file's.
    /// </summary>
    static FcsReference Link(GameReference link) => new(link.TargetStringId, link.Values.Value0, link.Values.Value1, link.Values.Value2);

    /// <summary>
    /// A piece copied from the building the structure import made from its own model (docs/structures.md, <paramref name="look"/>) when the data
    /// has it, keeping <paramref name="standIn"/>'s build cost; else copied from the stand-in (tests and tools that read the game without the
    /// deployed mod).
    /// </summary>
    public static FcsRecord OnOwnLook(GameDatabase game, string look, GameRecord standIn, string id, string name, params string[] skip)
    {
        var model = game.Find(look) is { Type: FcsRecordType.Building } own ? own : standIn;
        var record = Copy(model, id, name, skip);
        if (model != standIn) KeepCost(standIn, record);

        return record;
    }

    /// <summary>
    /// A piece on its own model keeps its stand-in's build cost (its <c>construction</c> goods and Building Materials) and build speed, so only
    /// its look changes.
    /// </summary>
    static void KeepCost(GameRecord standIn, FcsRecord record)
    {
        CopyLinks(standIn, record, "construction");
        record.Ints["build materials"] = standIn.Ints.GetValueOrDefault("build materials");
        record.Floats["build speed mult"] = standIn.Floats.GetValueOrDefault("build speed mult", 1);
    }
}
