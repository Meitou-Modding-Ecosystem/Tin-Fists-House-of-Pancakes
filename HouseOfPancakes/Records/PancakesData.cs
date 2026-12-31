using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// The mod's records (docs/house-of-pancakes.md "Records"), made in the data phase from the merged game data, so the mod ships no game content.
/// </summary>
public static class PancakesData
{
    /// <summary>
    /// Every record. Throws when the game lacks a record one copies.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Records(GameDatabase game) =>
        [.. KitchenRecords.Build(game), .. DiningRecords.Build(game), .. GuestRecords.Build(game), .. ResearchRecords.Build(), .. AnimationRecords.Build()];

    /// <summary>
    /// The records as a data file, for tests that apply them as a .mod file would be.
    /// </summary>
    public static FcsFile File(GameDatabase game)
    {
        var file = new FcsFile { Author = "Tin-Fist's House of Pancakes", Description = "Records made in the data phase." };
        file.Records.AddRange(Records(game));
        for (int k = 0; k < file.Records.Count; k++) file.Records[k].Id = k + 1;

        file.NextId = file.Records.Count + 1;
        return file;
    }
}
