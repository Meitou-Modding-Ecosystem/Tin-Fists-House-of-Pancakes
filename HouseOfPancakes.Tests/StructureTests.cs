using System.Text.Json;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The imported models' specs (HouseOfPancakes/Structures, docs/structures.md): the serving table and its heat lamp upgrade stay the same
/// table when scaled.
/// </summary>
public sealed class StructureTests
{
    [Fact]
    public void The_heat_lamp_serving_table_is_scaled_like_the_plain_one()
    {
        float plain = Height("serving-table.json"), lamp = Height("serving-table-heat-lamp.json");

        Assert.Equal(1.066f, plain);
        Assert.Equal(0.915f / 0.74f, lamp / plain, 0.002f);
    }

    /// <summary>
    /// The finished height a spec sets, in metres.
    /// </summary>
    static float Height(string file)
    {
        using var spec = JsonDocument.Parse(File.ReadAllText(Structures(file)));
        return spec.RootElement.GetProperty("height").GetSingle();
    }

    /// <summary>
    /// A file of the mod's Structures folder, found walking up from the test's output folder.
    /// </summary>
    static string Structures(string file)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "HouseOfPancakes", "Structures", file);
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException(file);
    }
}
