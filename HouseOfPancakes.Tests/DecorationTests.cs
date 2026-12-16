using System.Numerics;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Which pieces count as decorations: Bathhouse's, and what the houseplants research of the loaded data unlocks.
/// </summary>
public sealed class DecorationTests
{
    [Fact]
    public void The_houseplants_research_unlocks_count_as_decorations_whatever_mod_adds_it()
    {
        var data = Data(("770-Some Furniture.mod", " interior decorating items and HOUSEPLANTS ", ["630-Some Furniture.mod", "637-Some Furniture.mod"]),
            ("771-Some Furniture.mod", "Heavy Building Foundations", ["999-Some Furniture.mod"]));

        var decorations = Decorations.From(data);

        Assert.Contains("630-Some Furniture.mod", decorations.Ids);
        Assert.Contains("637-Some Furniture.mod", decorations.Ids);
        Assert.DoesNotContain("999-Some Furniture.mod", decorations.Ids);
        Assert.Superset(new HashSet<string>(Decorations.Bathhouse), new HashSet<string>(decorations.Ids));
    }

    [Fact]
    public void Without_the_research_only_Bathhouses_decorations_count()
    {
        var decorations = Decorations.From(Data());

        Assert.Equal(new HashSet<string>(Decorations.Bathhouse), new HashSet<string>(decorations.Ids));
    }

    [Fact]
    public void A_houseplant_near_the_table_raises_the_bill()
    {
        var plant = "630-Some Furniture.mod";
        var decorations = Decorations.From(Data(("770-Some Furniture.mod", Decorations.HouseplantsResearch, [plant])));
        var rig = new DiningRig(decorations: decorations);
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Site("plant", plant, new Vector3(150, 0, 0));
        rig.Site("far plant", plant, new Vector3(100 + Seating.Reach + 50, 0, 0));

        Assert.Equal(1, decorations.Near(rig.World, table));
    }

    /// <summary>
    /// Loaded data holding research projects, each with its id, name and the buildings it unlocks.
    /// </summary>
    static GameDatabase Data(params (string Id, string Name, string[] Unlocks)[] projects)
    {
        var file = new FcsFile();
        foreach (var (id, name, unlocks) in projects)
        {
            var record = RecordKit.New(id, FcsRecordType.Research, name);
            RecordKit.Links(record, "enable buildings", [.. unlocks.Select(u => (u, 0, 0))]);
            file.Records.Add(record);
        }

        for (int k = 0; k < file.Records.Count; k++) file.Records[k].Id = k + 1;
        file.NextId = file.Records.Count + 1;
        var data = new GameDatabase();
        data.Apply(file, "Some Furniture.mod");
        return data;
    }
}
