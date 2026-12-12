using Meitou.Game.Ui;
using Meitou.Modding;

namespace HouseOfPancakes.Guests;

/// <summary>
/// What the panels show of the guests (docs/house-of-pancakes.md "Guests"): a guest's status box says what it waits for and how long before its group
/// leaves; a Welcome stand's bars how many wait to be seated; a dining table's who sits there.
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
