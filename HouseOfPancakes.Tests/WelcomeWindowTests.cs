using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The Welcome stand's Serving Menu window (docs/house-of-pancakes.md "Welcome stand"): opened from an owned stand only, it fits a small screen,
/// its switches queue the menu's commands, and Check Recipes finds recipes of the approved ingredients only.
/// </summary>
public sealed class WelcomeWindowTests
{
    /// <summary>
    /// The screen the window is arranged on (a small one).
    /// </summary>
    const int ScreenWidth = 1280, ScreenHeight = 720;

    [Fact]
    public void Only_an_owned_stand_gets_the_serving_menu_button()
    {
        var rig = new Rig();

        Assert.Single(rig.Actions(Ids.WelcomeStand, owned: true));
        Assert.Empty(rig.Actions(Ids.WelcomeStand, owned: false));
        Assert.Empty(rig.Actions(Ids.Stove, owned: true));
    }

    [Fact]
    public void The_window_fits_a_small_screen()
    {
        var rig = new Rig();
        rig.Open();

        var controls = rig.Arrange();

        Assert.Contains(controls, c => c.Caption.StartsWith("Check Recipes", StringComparison.Ordinal));
        Assert.All(controls, c => Assert.True(c.Bounds.X >= 0 && c.Bounds.X + c.Bounds.Width <= ScreenWidth, $"{c.Caption} at {c.Bounds}"));
        Assert.All(controls, c => Assert.True(c.Bounds.Y + c.Bounds.Height <= ScreenHeight, $"{c.Caption} at {c.Bounds}"));
    }

    [Fact]
    public void The_window_widens_on_a_large_screen_and_stays_centred()
    {
        var rig = new Rig();
        rig.Open();

        var close = rig.Arrange(1920, 1080).Single(c => c.Caption == "Close");

        Assert.Equal((1920 + 1560) / 2 - 14, close.Bounds.X + close.Bounds.Width, 1);
    }

    [Fact]
    public void Found_recipes_sit_at_their_bars_left_and_a_cut_name_keeps_its_whole_in_the_tooltip()
    {
        var rig = new Rig();
        rig.Kitchen.Inputs(NewWorld(), [new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 1 }]);
        rig.Open();
        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption.StartsWith("Check Recipes", StringComparison.Ordinal)));
        var keys = rig.Window.Found.Select(f => f.Grid.Key).ToHashSet();

        var bars = rig.Arrange().Where(c => keys.Contains(c.Argument) && c.Caption != "Take off").ToList();

        Assert.NotEmpty(bars);
        Assert.All(bars, bar =>
        {
            string whole = bar.Properties[UiTooltips.Text];
            Assert.Equal("Left VCenter", bar.Properties["TextAlign"]);
            Assert.EndsWith("%)", whole, StringComparison.Ordinal);
            Assert.True(bar.Caption == whole || whole.StartsWith(bar.Caption[..^3], StringComparison.Ordinal), $"{bar.Caption} / {whole}");
        });
    }

    [Fact]
    public void A_name_too_long_for_its_bar_is_cut_with_three_dots()
    {
        string name = "Honeyed Meat and Bread Tower of the Hub (+12%)";

        string shown = UiParts.Fit(null, name, 180);

        Assert.EndsWith("...", shown, StringComparison.Ordinal);
        Assert.StartsWith(shown[..^3], name, StringComparison.Ordinal);
        Assert.True(shown.Length * 9 <= 180, shown);
        Assert.Equal("Short (+1%)", UiParts.Fit(null, "Short (+1%)", 180));
    }

    [Fact]
    public void Dish_shapes_opens_a_card_for_every_shape_on_screen_and_closes()
    {
        var rig = new Rig();
        rig.Open();

        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption == "Dish shapes"));
        var open = rig.Arrange();

        foreach (var example in ShapeGuide.Examples) Assert.Contains(open, c => c.Caption == example.Title);
        Assert.All(open, c => Assert.True(c.Bounds.X >= 0 && c.Bounds.X + c.Bounds.Width <= ScreenWidth, $"{c.Caption} at {c.Bounds}"));
        Assert.All(open, c => Assert.True(c.Bounds.Y + c.Bounds.Height <= ScreenHeight, $"{c.Caption} at {c.Bounds}"));

        rig.Host.Dispatch(open.Last(c => c.Caption == "Close"));
        Assert.DoesNotContain(rig.Arrange(), c => c.Caption == ShapeGuide.Examples[0].Title);
    }

    [Fact]
    public void Tips_lists_the_menu_rules_and_every_bonus_on_screen_and_closes()
    {
        var rig = new Rig();
        rig.Open();

        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption == "Tips"));
        var open = rig.Arrange();

        Assert.Contains(open, c => c.Caption == "Each dish on the menu after the first");
        Assert.Contains(open, c => c.Caption == $"+{Guests.Bills.PerMenuDish}%");
        Assert.Contains(open, c => c.Caption == $"-{Guests.Bills.RepeatPenalty}%");
        Assert.Contains(open, c => c.Caption.Contains($"menu holds {ServingMenu.MinDishes} dishes", StringComparison.Ordinal));
        Assert.All(open, c => Assert.True(c.Bounds.X >= 0 && c.Bounds.X + c.Bounds.Width <= ScreenWidth, $"{c.Caption} at {c.Bounds}"));
        Assert.All(open, c => Assert.True(c.Bounds.Y + c.Bounds.Height <= ScreenHeight, $"{c.Caption} at {c.Bounds}"));

        rig.Host.Dispatch(open.Last(c => c.Caption == "Close"));
        Assert.DoesNotContain(rig.Arrange(), c => c.Caption == "Each dish on the menu after the first");
    }

    [Fact]
    public void An_ingredient_switch_queues_its_approval()
    {
        var rig = new Rig();
        rig.Open();

        rig.Host.Dispatch(rig.Arrange().First(c => c.Caption == "Off" && c.Argument == Kitchen.Bread));

        Assert.Contains(new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 7 }, rig.Sent);
    }

    [Fact]
    public void Check_recipes_uses_only_approved_ingredients_and_a_found_recipe_goes_on_the_menu()
    {
        var rig = new Rig();
        rig.Kitchen.Inputs(NewWorld(),
        [
            new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 1 },
            new ApproveIngredientCommand(Kitchen.Meat, true) { Tick = 1 },
        ]);
        rig.Open();

        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption.StartsWith("Check Recipes", StringComparison.Ordinal)));

        Assert.NotEmpty(rig.Window.Found);
        Assert.All(rig.Window.Found, f => Assert.All(Enumerable.Range(0, 9).Select(c => f.Grid[c]).Where(id => id is { Length: > 0 }),
            id => Assert.Contains(id, new[] { Kitchen.Bread, Kitchen.Meat })));

        string first = rig.Window.Found[0].Grid.Key;
        rig.Host.Dispatch(rig.Arrange().First(c => c.Argument == first));
        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption == "Add to menu"));
        Assert.Contains(new OfferDishCommand(first, true) { Tick = 7 }, rig.Sent);
    }

    [Fact]
    public void The_menu_button_sits_right_of_the_grid_and_the_found_list_has_no_switches()
    {
        var rig = new Rig();
        rig.Kitchen.Inputs(NewWorld(), [new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 1 }]);
        rig.Open();
        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption.StartsWith("Check Recipes", StringComparison.Ordinal)));

        var controls = rig.Arrange();
        var button = controls.Single(c => c.Caption == "Add to menu");
        var cells = controls.Where(c => c.Name.Contains(".cell", StringComparison.Ordinal)).ToList();

        Assert.False(button.Enabled);
        Assert.Equal(9, cells.Count);
        Assert.True(button.Bounds.X > cells.Max(c => c.Bounds.X + c.Bounds.Width), $"{button.Bounds}");
        Assert.True(button.Bounds.Y >= cells.Min(c => c.Bounds.Y) && button.Bounds.Y < cells.Max(c => c.Bounds.Y + c.Bounds.Height));
        Assert.DoesNotContain(controls, c => c.Caption is "Add" or "Menu");
    }

    [Fact]
    public void The_menu_button_removes_a_dish_on_the_menu_and_refuses_a_second_of_its_shape_or_an_unapproved_one()
    {
        var rig = new Rig();
        var toast = Kitchen.Grid([Kitchen.Meat, Kitchen.Meat, null], [Kitchen.Bread, Kitchen.Bread, null], Kitchen.Empty);
        var otherToast = Kitchen.Grid([Kitchen.Meat, Kitchen.Meat, Kitchen.Meat], [Kitchen.Bread, Kitchen.Bread, Kitchen.Bread], Kitchen.Empty);
        rig.Kitchen.Inputs(NewWorld(),
        [
            new ApproveIngredientCommand(Kitchen.Bread, true) { Tick = 1 },
            new ApproveIngredientCommand(Kitchen.Meat, true) { Tick = 1 },
            new OfferDishCommand(toast.Key, true) { Tick = 1 },
        ]);
        rig.Open();

        rig.Window.Editor.Load(toast.Key);
        var remove = rig.Arrange().Single(c => c.Caption == "Remove");
        rig.Host.Dispatch(remove);
        Assert.Contains(new OfferDishCommand(toast.Key, false) { Tick = 7 }, rig.Sent);

        rig.Window.Editor.ClearAll();
        rig.Window.Editor.Load(otherToast.Key);
        var clash = rig.Arrange().Single(c => c.Caption == "Add to menu");
        Assert.False(clash.Enabled);
        Assert.Contains("own shape", clash.Properties[UiTooltips.Text], StringComparison.Ordinal);
        Assert.Contains(rig.Arrange(), c => c.Caption == "Shape taken");

        rig.Kitchen.Inputs(NewWorld(), [new ApproveIngredientCommand(Kitchen.Bread, false) { Tick = 2 }]);
        var unapproved = rig.Arrange().Single(c => c.Caption == "Add to menu");
        Assert.False(unapproved.Enabled);
        Assert.Contains("Approve", unapproved.Properties[UiTooltips.Text], StringComparison.Ordinal);
        Assert.Contains(rig.Arrange(), c => c.Caption == "Not approved");
    }

    [Fact]
    public void Clear_grid_sits_right_of_the_bottom_row_and_empties_the_grid()
    {
        var rig = new Rig();
        rig.Open();
        Assert.False(rig.Arrange().Single(c => c.Caption == "Clear grid").Enabled);

        rig.Window.Editor.Load(Kitchen.Grid([Kitchen.Bread, Kitchen.Meat, null], Kitchen.Empty, Kitchen.Empty).Key);
        var controls = rig.Arrange();
        var clear = controls.Single(c => c.Caption == "Clear grid");
        var bottom = controls.Where(c => c.Name.Contains(".cell", StringComparison.Ordinal)).OrderBy(c => c.Bounds.Y).Last();

        Assert.True(clear.Enabled);
        Assert.Equal(bottom.Bounds.Y, clear.Bounds.Y, 1);
        Assert.True(clear.Bounds.X > bottom.Bounds.X + bottom.Bounds.Width);
        Assert.All(controls, c => Assert.True(c.Bounds.X + c.Bounds.Width <= ScreenWidth, $"{c.Caption} at {c.Bounds}"));

        rig.Host.Dispatch(clear);
        Assert.True(rig.Window.Editor.Grid.IsEmpty);
    }

    [Fact]
    public void The_hours_buttons_queue_new_hours()
    {
        var rig = new Rig();
        rig.Open();

        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption == "Opens +"));
        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption == "Closes -"));

        Assert.Contains(new OpeningHoursCommand(1, 24) { Tick = 7 }, rig.Sent);
        Assert.Contains(new OpeningHoursCommand(0, 23) { Tick = 7 }, rig.Sent);
    }

    /// <summary>
    /// A host with the window registered over a fresh kitchen, and the commands it queues.
    /// </summary>
    sealed class Rig
    {
        public readonly PancakesSystem Kitchen = new(Tests.Kitchen.Catalogue);
        public readonly List<SimCommand> Sent = [];
        public readonly UiHost Host = new();
        public readonly WelcomeWindow Window;

        public Rig()
        {
            Kitchen.Inputs(NewWorld(), []);
            Window = new WelcomeWindow(() => Kitchen, Sent.Add, () => 7);
            Host.Register(Window);
        }

        /// <summary>
        /// The panel buttons the host gives a building of <paramref name="record"/>.
        /// </summary>
        public IReadOnlyList<UiBuildingAction> Actions(string record, bool owned)
        {
            var building = new UiSelectedBuilding("instance-1", record, "stand-1", "Stand", owned);
            return Host.BuildingActions(new UiBuildingContext(building, WorldSnapshot.Empty, () => 7, Sent.Add));
        }

        /// <summary>
        /// Opens the window from the stand's button.
        /// </summary>
        public void Open() => Actions(Ids.WelcomeStand, owned: true).Single().Press();

        /// <summary>
        /// The host's controls on a screen of <paramref name="width"/> by <paramref name="height"/>, the small one unless given.
        /// </summary>
        public IReadOnlyList<UiControl> Arrange(int width = ScreenWidth, int height = ScreenHeight) =>
            Host.Arrange(UiMode.Meitou, width, height, new UiBindings(),
                new Dictionary<string, UiRect> { [UiSlots.Overlay] = new(0, 0, width, height) });
    }

    static World NewWorld() => new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
}
