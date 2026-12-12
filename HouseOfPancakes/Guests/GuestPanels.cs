using System.Collections.Immutable;
using HouseOfPancakes.Records;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace HouseOfPancakes.Guests;

/// <summary>
/// What the panels show of the guests (docs/house-of-pancakes.md "Guests"): a guest's status box says what it waits for and how long before its group
/// leaves; a Welcome stand's bars how many wait to be seated; a dining table's who sits there. An owned dining table's Eat here button sits the
/// selected characters down to a squad meal (docs/house-of-pancakes.md "Squad meals").
/// </summary>
public sealed class GuestPanels(Func<PancakesSystem?> system) : IUiExtension
{
    /// <inheritdoc />
    public string Id => HouseOfPancakesMod.Id + ".guests";

    /// <inheritdoc />
    public void Register(UiRegistration registration)
    {
        registration.AddCharacterStatus(Status);
        registration.AddBuildingRows(Rows);
        registration.AddBuildingActions(Actions);
    }

    /// <summary>
    /// An owned dining table's Eat here button; none for any other building.
    /// </summary>
    public static IEnumerable<UiBuildingAction> Actions(UiBuildingContext building)
    {
        var selected = building.Building;
        if (!selected.Owned || selected.SiteId is not { } site || Seating.SeatsOf(selected.Record) == 0) return [];

        return [new UiBuildingAction("Eat here", Tooltip, () => EatHere(building, site))];
    }

    /// <summary>
    /// The Eat here button's tooltip.
    /// </summary>
    const string Tooltip = "Your selected people sit down here and each eat a dish. They eat their own first, else one waiting on the serving " +
        "tables that no guest ordered. An order of yours ends the meal.";

    /// <summary>
    /// Queues the meal for the selected characters of the player's.
    /// </summary>
    static void EatHere(UiBuildingContext building, string site)
    {
        var diners = building.Snapshot.Characters.Where(c => c.Selected && c.IsPlayer).Select(c => c.Id).ToImmutableArray();
        building.Enqueue(new SquadMealCommand(site, diners) { Tick = building.Tick });
    }

    /// <summary>
    /// A waiting guest's status; null for anyone else.
    /// </summary>
    public UiCharacterStatus? Status(UiCharacterContext character) =>
        system()?.View.Waits.TryGetValue(character.Id, out var wait) == true ? new UiCharacterStatus(wait.Label, wait.Value, wait.Tooltip) : null;

    /// <summary>
    /// A stand's or dining table's bars; none for any other building.
    /// </summary>
    public IEnumerable<UiBuildingRow> Rows(UiBuildingContext building)
    {
        if (building.Building.SiteId is not { } site || system()?.View.Rows.GetValueOrDefault(site) is not { IsDefault: false } rows) return [];

        return rows.Select(r => new UiBuildingRow(r.Name, 0, r.Value, r.Tooltip));
    }
}
