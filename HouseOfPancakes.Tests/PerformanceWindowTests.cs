using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Records;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The Restaurant performance window (docs/house-of-pancakes.md "Performance"): the Serving Menu's Performance button opens it, and its History
/// tab lists the last 30 game days newest first with their income and satisfaction under the period's totals, fitting a small screen.
/// </summary>
public sealed class PerformanceWindowTests
{
    /// <summary>
    /// The screen the windows are arranged on (a small one).
    /// </summary>
    const int ScreenWidth = 1280, ScreenHeight = 720;

    /// <summary>
    /// The game day the rig's world is on.
    /// </summary>
    const int Today = 40;

    [Fact]
    public void The_serving_menus_performance_button_opens_the_window()
    {
        var rig = new Rig();
        rig.OpenMenu();
        Assert.False(rig.Performance.IsOpen);

        rig.Host.Dispatch(rig.Arrange().Single(c => c.Caption == "Performance"));

        Assert.True(rig.Performance.IsOpen);
        Assert.Contains(rig.Arrange(), c => c.Caption == "History");
    }

    [Fact]
    public void The_performance_button_sits_between_the_title_and_the_hours()
    {
        var rig = new Rig();
        rig.OpenMenu();

        var controls = rig.Arrange();
        var button = controls.Single(c => c.Caption == "Performance");
        var opens = controls.Single(c => c.Caption == "Opens -");

        Assert.True(button.Bounds.X + button.Bounds.Width < opens.Bounds.X, $"{button.Bounds} / {opens.Bounds}");
    }

    [Fact]
    public void The_history_tab_lists_thirty_days_newest_first_with_income_and_satisfaction()
    {
        var rig = new Rig();
        rig.Home.History.Meal(Today - 1, 120, 30);
        rig.Home.History.Meal(Today - 1, 80, 10);
        rig.Home.History.Group(Today - 1, hungry: false);
        rig.Home.History.Group(Today - 3, hungry: true);
        rig.Publish();
        rig.Performance.Open();

        var texts = Texts(rig.Performance.Window(null)).ToList();

        Assert.Contains("Last 30 days: 200 cats from 2 meals, 1 groups served, 1 left hungry, average satisfaction +20%.", texts);
        int today = texts.IndexOf("Today"), yesterday = texts.IndexOf("Yesterday");
        Assert.True(today >= 0 && yesterday > today);
        Assert.Equal(["Yesterday", "1", "0", "2", "200 c.", "+20%"], texts.Skip(yesterday).Take(6));
        Assert.Equal(["Today", "0", "0", "0", "0 c.", "none"], texts.Skip(today).Take(6));
        Assert.Contains($"Day {Today - 29 + 1}", texts);
        Assert.DoesNotContain($"Day {Today - 30 + 1}", texts);
    }

    [Fact]
    public void The_window_fits_a_small_screen()
    {
        var rig = new Rig();
        rig.Performance.Open();

        var controls = rig.Arrange();

        Assert.Contains(controls, c => c.Caption == "Close");
        Assert.All(controls, c => Assert.True(c.Bounds.X >= 0 && c.Bounds.X + c.Bounds.Width <= ScreenWidth, $"{c.Caption} at {c.Bounds}"));
        Assert.All(controls, c => Assert.True(c.Bounds.Y + c.Bounds.Height <= ScreenHeight, $"{c.Caption} at {c.Bounds}"));
    }

    [Theory]
    [InlineData(null, "none")]
    [InlineData(0.0, "0%")]
    [InlineData(19.6, "+20%")]
    [InlineData(-7.2, "-7%")]
    public void Satisfaction_shows_as_a_signed_whole_percent(double? percent, string shown)
    {
        Assert.Equal(shown, PerformanceWindow.Satisfaction(percent));
    }

    [Fact]
    public void Days_are_named_from_today_back()
    {
        Assert.Equal(["Today", "Yesterday", "Day 39"], new[] { 40, 39, 38 }.Select(d => PerformanceWindow.DayName(d, 40)));
    }

    /// <summary>
    /// Every text in a node and its children, depth first.
    /// </summary>
    static IEnumerable<string> Texts(UiNode node)
    {
        if (!string.IsNullOrEmpty(node.Text)) yield return node.Text;
        foreach (var text in node.Children.SelectMany(Texts)) yield return text;
    }

    sealed class Rig
    {
        public readonly PancakesSystem Kitchen = new(Tests.Kitchen.Catalogue);
        public readonly UiHost Host = new();
        public readonly PerformanceWindow Performance;
        readonly World _world = new(new WorldSettings(), new OpenGroundWalkability((_, _) => 0)) { GameHours = Today * 24 + 9 };
        readonly WelcomeWindow _menu;

        /// <summary>
        /// The host's restaurant.
        /// </summary>
        public Restaurant Home => Kitchen.Guests.Restaurant(_world.Player.Faction);

        public Rig()
        {
            Publish();
            Performance = new PerformanceWindow(() => Kitchen);
            _menu = new WelcomeWindow(() => Kitchen, _ => { }, () => 7, Performance.Open);
            Host.Register(Performance);
            Host.Register(_menu);
        }

        /// <summary>
        /// Publishes the kitchen's view, as each slow step does.
        /// </summary>
        public void Publish()
        {
            Kitchen.Inputs(_world, []);
            Kitchen.SlowWorld(_world);
        }

        /// <summary>
        /// Opens the Serving Menu from its stand's button.
        /// </summary>
        public void OpenMenu()
        {
            var building = new UiSelectedBuilding("instance-1", Ids.WelcomeStand, "stand-1", "Stand", true);
            Host.BuildingActions(new UiBuildingContext(building, WorldSnapshot.Empty, () => 7, _ => { })).Single().Press();
        }

        /// <summary>
        /// The host's controls on the small screen.
        /// </summary>
        public IReadOnlyList<UiControl> Arrange() =>
            Host.Arrange(UiMode.Meitou, ScreenWidth, ScreenHeight, new UiBindings(),
                new Dictionary<string, UiRect> { [UiSlots.Overlay] = new(0, 0, ScreenWidth, ScreenHeight) });
    }
}
