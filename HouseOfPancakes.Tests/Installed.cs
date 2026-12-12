using HouseOfPancakes.Records;
using Meitou.Content;
using Meitou.Data;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The installed base game with the mod's records applied as its .mod file, loaded once for every test that needs it; a skip without an install
/// (KENSHI_PATH).
/// </summary>
static class Installed
{
    /// <summary>
    /// The loaded game, or null without an install.
    /// </summary>
    static readonly Lazy<GameDatabase?> Loaded = new(Load);

    /// <summary>
    /// The loaded game, or a skip without an install.
    /// </summary>
    public static GameDatabase Game()
    {
        Assert.SkipWhen(Loaded.Value is null, "No game install (KENSHI_PATH).");
        return Loaded.Value!;
    }

    /// <summary>
    /// Loads the base game and applies the mod's records as its .mod file; null without an install.
    /// </summary>
    static GameDatabase? Load()
    {
        if (GameInstall.Locate() is not { } install) return null;

        return GameDatabase.Load(LoadOrder.BaseGame(install), game => game.Apply(PancakesData.File(game), Ids.FileName));
    }
}
