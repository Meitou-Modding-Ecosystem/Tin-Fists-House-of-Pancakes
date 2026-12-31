using System.Numerics;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// A restaurant's history (docs/house-of-pancakes.md "Performance"): each paid meal and each group that leaves is noted on its game day, only the
/// last 30 days are kept, and the history is saved.
/// </summary>
public sealed class HistoryTests
{
    static readonly RecipeGrid Pancake = Grid([Bread, Egg, null], Empty, Empty);
    static readonly RecipeGrid Stew = Grid([Meat, Water, null], Empty, Empty);

    [Fact]
    public void A_paid_bill_notes_each_meal_its_cats_and_its_satisfaction_on_the_day()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        var guests = rig.Members(party);
        rig.Eat(guests[0], Pancake);
        rig.Eat(guests[1], Stew);
        rig.Step();

        rig.Dining.Settle(rig.World, party);

        var day = Assert.Single(rig.Home.History.All);
        var bare = new Bills.Service(0, Fresh: true, Decorations: 0, WaitedLong: false);
        int satisfaction = DishValue.Quality(Pancake, Catalogue) + DishValue.Quality(Stew, Catalogue) + 2 * bare.Percent;
        Assert.Equal(Dining.Day(rig.World.GameHours), day.Day);
        Assert.Equal((1, 0, 2), (day.Groups, day.Hungry, day.Meals));
        Assert.Equal(rig.World.Player.Money, day.Income);
        Assert.Equal(satisfaction, day.Satisfaction);
        Assert.Equal(satisfaction / 2.0, day.AverageSatisfaction);
    }

    [Fact]
    public void A_group_walking_out_is_noted_hungry_with_the_meals_it_paid_for()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        var guests = rig.Members(party);
        rig.Eat(guests[0], Pancake, eaten: false);
        DiningRig.Order(guests[1], Stew.Key, rig.World.GameHours);
        rig.World.GameHours += Dining.GiveUp + 0.1;

        rig.Step();

        var day = Assert.Single(rig.Home.History.All);
        Assert.Equal((0, 1, 1), (day.Groups, day.Hungry, day.Meals));
        Assert.Equal(rig.World.Player.Money, day.Income);
    }

    [Fact]
    public void Only_the_last_thirty_days_are_kept()
    {
        var history = new History();
        history.Meal(0, 10, 5);
        history.Meal(1, 20, 5);
        history.Group(1, hungry: false);

        history.Meal(30, 30, 5);
        history.Meal(29, 5, 5);

        Assert.Equal([1, 29, 30], history.All.Select(d => d.Day));
        Assert.Equal([29, 30], history.View(31).Days.Select(d => d.Day));
        Assert.Equal([30], history.View(59).Days.Select(d => d.Day));
    }

    [Fact]
    public void The_view_lists_every_recent_day_newest_first_and_none_before_the_first()
    {
        var history = new History();
        history.Group(1, hungry: true);
        history.Meal(3, 50, 20);
        history.Meal(3, 70, 40);

        var view = history.View(4);
        var recent = view.Recent().ToList();

        Assert.Equal([4, 3, 2, 1, 0], recent.Select(d => d.Day));
        Assert.Equal((2, 120L, 30.0), (recent[1].Meals, recent[1].Income, recent[1].AverageSatisfaction!.Value));
        Assert.Null(recent[0].AverageSatisfaction);
        Assert.Equal(History.Days, history.View(100).Recent().Count());
        Assert.Equal((1, 2, 120L), (view.Total().Hungry, view.Total().Meals, view.Total().Income));
    }

    [Fact]
    public void Each_restaurants_history_comes_back_from_a_save()
    {
        var system = new PancakesSystem(Catalogue);
        system.Guests.Restaurant(2).History.Meal(5, 300, -12);
        system.Guests.Restaurant(2).History.Group(5, hungry: false);
        system.Guests.Restaurant(5).History.Group(6, hungry: true);
        using var stream = new MemoryStream();
        system.Write(stream);

        var read = new PancakesSystem(Catalogue);
        stream.Position = 0;
        read.Read(stream);

        Assert.Equal(system.Guests.Restaurant(2).History.All, read.Guests.Restaurant(2).History.All);
        Assert.Equal(new HistoryDay(6, Hungry: 1), Assert.Single(read.Guests.Restaurant(5).History.All));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(23.9, 0)]
    [InlineData(24, 1)]
    [InlineData(24 * 40 + 5, 40)]
    public void A_game_day_is_twenty_four_game_hours(double hours, int day)
    {
        Assert.Equal(day, Dining.Day(hours));
    }

}
