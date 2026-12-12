using Meitou.Simulation;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// The work bars over working characters (the engine's <c>CharacterCold.ModTaskBar</c>): sets this step's bars and clears the ones it set before
/// that no longer show, leaving other mods' bars alone.
/// </summary>
public sealed class WorkBars
{
    /// <summary>
    /// The bars set last step, by character.
    /// </summary>
    Dictionary<CharacterId, TaskBar> _shown = [];

    /// <summary>
    /// Shows this step's bars.
    /// </summary>
    public void Show(World world, IEnumerable<(CharacterId Who, TaskBar Bar)> bars)
    {
        var next = new Dictionary<CharacterId, TaskBar>();
        foreach (var (who, bar) in bars) next[who] = bar;

        foreach (var (who, bar) in _shown)
        {
            if (!next.ContainsKey(who) && Cold(world, who) is { } cold && cold.ModTaskBar == bar) cold.ModTaskBar = null;
        }

        foreach (var (who, bar) in next)
        {
            if (Cold(world, who) is { } cold) cold.ModTaskBar = bar;
        }

        _shown = next;
    }

    /// <summary>
    /// A character's cold state, or null when gone.
    /// </summary>
    static CharacterCold? Cold(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot) : null;
}
