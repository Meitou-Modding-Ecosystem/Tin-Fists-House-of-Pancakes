using HouseOfPancakes.Cooking;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The stove's cooking grid window (docs/house-of-pancakes.md "Cooking grid"): opened by the stove's panel button only, it fits a small
/// screen, lists the Serving Menu's dishes and favourites, a click on one or Add to bill puts it on the stove's bill, and a bill line's buttons
/// step how many to keep ready.
/// </summary>
public sealed class StoveWindowTests
{
    /// <summary>
    /// The screen the window is arranged on (a small one).
    /// </summary>
    const int ScreenWidth = 1280, ScreenHeight = 720;

    static readonly RecipeGrid Toast = Kitchen.Grid([Kitchen.Bread, Kitchen.Egg, null], Kitchen.Empty, Kitchen.Empty);

    [Fact]
    public void Only_an_owned_stove_gets_the_cooking_grid_button()
    {
        var (host, _, sent) = Host();

        Assert.Single(Actions(host, sent, Ids.Stove, owned: true));
        Assert.Empty(Actions(host, sent, Ids.Stove, owned: false));
        Assert.Empty(Actions(host, sent, Ids.ServingTable, owned: true));
    }

    [Fact]
    public void The_window_shows_once_opened_and_fits_a_small_screen()
    {
        var (host, _, sent) = Host();
        Assert.DoesNotContain(Arrange(host), c => c.Caption == "Clear grid");

        Actions(host, sent, Ids.Stove, owned: true).Single().Press();
        var controls = Arrange(host);

        var window = controls.First(c => c.Caption == "Clear grid");
        Assert.Equal(RecipeGrid.Cells, controls.Count(c => c.Argument is { Length: 1 } a && char.IsDigit(a[0])));
        Assert.All(controls, c => Assert.True(c.Bounds.Y + c.Bounds.Height <= ScreenHeight || c.Bounds.Height == 0, $"{c.Caption} at {c.Bounds}"));
        Assert.True(window.Bounds.X >= 0);
    }

    [Fact]
    public void A_listed_favourite_and_the_grids_dish_go_on_the_stoves_bill()
    {
        var (host, system, sent) = Host();
        system.Inputs(NewWorld(), [new FavouriteRecipeCommand(Toast.Key, true) { Tick = 1 }]);
        Actions(host, sent, Ids.Stove, owned: true).Single().Press();

        host.Dispatch(Arrange(host).Single(c => c.Argument == Toast.Key));
        Assert.Equal(new ToggleBillCommand("site-1", Toast.Key) { Tick = 7 }, sent[^1]);

        system.Inputs(NewWorld(), [sent[^1]]);
        host.Dispatch(Arrange(host).Single(c => c.Argument == Toast.Key && c.Caption.StartsWith("1. ", StringComparison.Ordinal)));
        Assert.Equal("Remove from bill", Arrange(host).Single(c => c.Caption.EndsWith(" bill", StringComparison.Ordinal)).Caption);
        host.Dispatch(Arrange(host).Single(c => c.Caption == "Remove from bill"));

        Assert.Equal(new ToggleBillCommand("site-1", Toast.Key) { Tick = 7 }, sent[^1]);
    }

    [Fact]
    public void A_dish_on_the_serving_menu_is_listed_before_anyone_orders_it()
    {
        var (host, system, sent) = Host();
        system.Inputs(NewWorld(), [new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 1 }, new OfferDishCommand(Toast.Key, true) { Tick = 1 }]);
        Actions(host, sent, Ids.Stove, owned: true).Single().Press();

        Assert.Contains(Arrange(host), c => c.Argument == Toast.Key);
    }

    [Fact]
    public void A_bill_lines_buttons_step_how_many_to_keep_ready()
    {
        var (host, system, sent) = Host();
        system.Inputs(NewWorld(), [new ToggleBillCommand("site-1", Toast.Key) { Tick = 1 }]);
        Actions(host, sent, Ids.Stove, owned: true).Single().Press();

        Assert.False(Arrange(host).Single(c => c.Caption == "-" && c.Argument == Toast.Key).Enabled);
        host.Dispatch(Arrange(host).Single(c => c.Caption == "+" && c.Argument == Toast.Key));
        Assert.Equal(new BillKeepCommand("site-1", Toast.Key, StoveBills.NewKeep + 1) { Tick = 7 }, sent[^1]);

        system.Inputs(NewWorld(), [sent[^1]]);
        host.Dispatch(Arrange(host).Single(c => c.Caption == "-" && c.Argument == Toast.Key));

        Assert.Equal(new BillKeepCommand("site-1", Toast.Key, StoveBills.NewKeep) { Tick = 7 }, sent[^1]);
    }

    /// <summary>
    /// A host with the window registered over a fresh kitchen, and the commands it queues.
    /// </summary>
    static (UiHost Host, PancakesSystem System, List<SimCommand> Sent) Host()
    {
        var system = new PancakesSystem(Kitchen.Catalogue);
        system.Inputs(NewWorld(), []);
        var sent = new List<SimCommand>();
        var host = new UiHost();
        host.Register(new StoveWindow(() => system, sent.Add, () => 7));
        return (host, system, sent);
    }

    /// <summary>
    /// The panel buttons the host gives a building of <paramref name="record"/> at site-1.
    /// </summary>
    static IReadOnlyList<UiBuildingAction> Actions(UiHost host, List<SimCommand> sent, string record, bool owned)
    {
        var building = new UiSelectedBuilding("instance-1", record, "site-1", "Stove", owned);
        return host.BuildingActions(new UiBuildingContext(building, WorldSnapshot.Empty, () => 7, sent.Add));
    }

    /// <summary>
    /// The host's controls on the small screen.
    /// </summary>
    static IReadOnlyList<UiControl> Arrange(UiHost host) =>
        host.Arrange(UiMode.Meitou, ScreenWidth, ScreenHeight, new UiBindings(),
            new Dictionary<string, UiRect> { [UiSlots.Overlay] = new(0, 0, ScreenWidth, ScreenHeight) });

    static World NewWorld() => new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
}
