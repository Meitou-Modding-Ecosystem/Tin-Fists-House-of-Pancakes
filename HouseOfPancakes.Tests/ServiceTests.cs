using System.Numerics;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Orders, meals and bills (docs/house-of-pancakes.md "Service", "Bills"): a guest orders once seated and the server has stood there, eats the dish
/// it ordered, waits for the bill, and pays worth plus tip; a group walking out pays for what it ate; orders and meals are saved.
/// </summary>
public sealed class ServiceTests
{
    static readonly RecipeGrid Pancake = Grid([Bread, Egg, null], Empty, Empty);
    static readonly RecipeGrid Stew = Grid([Meat, Water, null], Empty, Empty);

    [Fact]
    public void A_fresh_dish_at_a_decorated_table_adds_its_bonuses_to_the_recipe_quality()
    {
        var service = new Bills.Service(1, Fresh: true, Decorations: 3, WaitedLong: false);

        Assert.Equal(Bills.FreshBonus + 3 * Bills.PerDecoration, service.Percent);
        Assert.Equal(157, Bills.Bill(100, 35, service));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 4)]
    [InlineData(6, 20)]
    public void Each_dish_on_the_menu_after_the_first_adds_four(int dishes, int percent)
    {
        Assert.Equal(percent, Bills.MenuPercent(dishes));
        Assert.Equal(percent - Bills.RepeatPenalty, new Bills.Service(0, false, 1, false, dishes, Repeat: true).Percent - Bills.PerDecoration);
    }

    [Fact]
    public void A_group_orders_different_dishes_while_the_menu_has_them_and_a_repeat_pays_less()
    {
        var rig = new DiningRig();
        var party = rig.Seated(3, rig.Site("four", Ids.Table4, new Vector3(100, 0, 0)));
        rig.Menu.Offer(Pancake.Key, true);
        rig.Menu.Offer(Stew.Key, true);
        rig.Step();

        Assert.True(rig.Dining.TakeOrders(rig.World, party, ServerThere(rig), rig.Menu, new PancakesSettings()));

        var guests = rig.Members(party);
        Assert.Equal([Pancake.Key, Stew.Key], guests.Take(2).Select(g => g.Order!).Order());
        foreach (var guest in guests) Eat(rig, guest, RecipeGrid.FromKey(guest.Order!));
        rig.Step();
        rig.Dining.Settle(rig.World, party);

        var bare = new Bills.Service(0, Fresh: true, Decorations: 0, WaitedLong: false, MenuDishes: 2);
        long expected = guests.Sum(g => Bills.Bill(DishValue.Worth(RecipeGrid.FromKey(g.Order!), Catalogue),
            DishValue.Quality(RecipeGrid.FromKey(g.Order!), Catalogue), bare with { Repeat = g.Place == 2 }));
        Assert.Equal(expected, rig.World.Player.Money);
    }

    [Theory]
    [InlineData(0, -20)]
    [InlineData(1, 2)]
    [InlineData(5, 10)]
    [InlineData(9, 10)]
    public void Decorations_add_two_percent_each_up_to_ten_and_none_take_twenty(int count, int percent)
    {
        Assert.Equal(percent, Bills.DecorationPercent(count));
    }

    [Theory]
    [InlineData(2.0, 0)]
    [InlineData(2.1, 10)]
    [InlineData(3.0, 10)]
    [InlineData(3.1, 30)]
    public void A_slow_dish_loses_ten_percent_past_two_hours_and_thirty_past_three(double hours, int percent)
    {
        Assert.Equal(percent, Bills.SlowPercent(hours));
    }

    [Fact]
    public void A_long_wait_to_be_seated_takes_twenty_percent_and_a_bill_never_goes_below_nothing()
    {
        Assert.Equal(-Bills.SeatingPenalty + Bills.PerDecoration, new Bills.Service(0, false, 1, WaitedLong: true).Percent);
        Assert.Equal(0, Bills.Bill(100, -200, new Bills.Service(0, false, 1, false)));
    }

    [Fact]
    public void A_guest_orders_from_the_menu_once_the_server_has_stood_there_five_seconds()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        rig.Menu.Offer(Pancake.Key, true);

        Assert.False(rig.Dining.TakeOrders(rig.World, party, rig.World.Tick, rig.Menu, new PancakesSettings()));
        Assert.All(rig.Members(party), g => Assert.Equal(GuestPhase.Seated, g.Phase));

        Assert.True(rig.Dining.TakeOrders(rig.World, party, ServerThere(rig), rig.Menu, new PancakesSettings()));
        Assert.All(rig.Members(party), g => Assert.Equal((GuestPhase.Ordered, Pancake.Key), (g.Phase, g.Order)));
        Assert.Equal([Pancake.Key, Pancake.Key], rig.Ordered);
        Assert.Equal([(Pancake.Key, 2)], rig.Dining.Wanted());
    }

    [Fact]
    public void A_guest_not_yet_ready_to_order_keeps_the_server_waiting()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        rig.Members(party)[1].ReadyAt = rig.World.Tick + 1000;
        rig.Menu.Offer(Pancake.Key, true);

        Assert.False(rig.Dining.TakeOrders(rig.World, party, ServerThere(rig), rig.Menu, new PancakesSettings()));
        Assert.Equal([GuestPhase.Ordered, GuestPhase.Seated], rig.Members(party).Select(g => g.Phase));
    }

    [Fact]
    public void The_server_calls_a_tables_orders_at_the_stove()
    {
        var rig = new DiningRig();
        var party = rig.Seated(3, rig.Site("four", Ids.Table4, new Vector3(100, 0, 0)));
        var guests = rig.Members(party);
        DiningRig.Order(guests[0], Pancake.Key, 10);
        DiningRig.Order(guests[1], Stew.Key, 10);
        DiningRig.Order(guests[2], Pancake.Key, 10);

        Assert.Equal($"Order in! 2 Dish {Pancake.Key} and Dish {Stew.Key}.", rig.Dining.Call(party));
    }

    [Fact]
    public void Orders_are_wanted_oldest_first()
    {
        var rig = new DiningRig();
        var guests = rig.Members(rig.Seated(3, rig.Site("four", Ids.Table4, new Vector3(100, 0, 0))));
        DiningRig.Order(guests[0], Stew.Key, 9.5);
        DiningRig.Order(guests[1], Pancake.Key, 9);
        DiningRig.Order(guests[2], Stew.Key, 10);

        Assert.Equal([(Pancake.Key, 1), (Stew.Key, 2)], rig.Dining.Wanted());
    }

    [Fact]
    public void A_guest_eats_only_the_dish_it_ordered_and_a_dish_cooked_within_four_hours_is_fresh()
    {
        var rig = new DiningRig();
        var guests = rig.Members(rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0))));
        DiningRig.Order(guests[0], Pancake.Key, 9);
        DiningRig.Order(guests[1], Pancake.Key, 9);
        double now = rig.World.GameHours;

        Assert.False(rig.Dining.Serve(rig.World, guests[0].Who.Value, DiningRig.Dish(Stew, now)));
        Assert.True(rig.Dining.Serve(rig.World, guests[0].Who.Value, DiningRig.Dish(Pancake, now - 1)));
        Assert.True(rig.Dining.Serve(rig.World, guests[1].Who.Value, DiningRig.Dish(Pancake, now - Bills.FreshHours - 1)));

        Assert.All(guests, g => Assert.Equal((GuestPhase.Eating, now), (g.Phase, g.ServedAt)));
        Assert.Equal([true, false], guests.Select(g => g.Fresh));
        Assert.All(guests, g => Assert.True(g.EatenAt > rig.World.Tick));
    }

    [Fact]
    public void A_guest_done_eating_waits_for_the_bill()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        var party = rig.Seated(2, table);
        foreach (var guest in rig.Members(party)) Eat(rig, guest, Pancake);

        rig.Step();

        Assert.All(rig.Members(party), g => Assert.Equal(GuestPhase.Eaten, g.Phase));
        Assert.Equal(party, Assert.Single(rig.Dining.BillDue(rig.World, table, new HashSet<string>())).Party);
        Assert.All(rig.Dining.Waits(rig.World).Values, w => Assert.Equal("Waiting for the bill", w.Label));
    }

    [Fact]
    public void The_bill_pays_each_guest_its_dish_worth_and_its_tip()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        var guests = rig.Members(party);
        Eat(rig, guests[0], Pancake);
        Eat(rig, guests[1], Stew);
        rig.Step();

        rig.Dining.Settle(rig.World, party);

        var bare = new Bills.Service(0, Fresh: true, Decorations: 0, WaitedLong: false);
        long expected = Bills.Bill(DishValue.Worth(Pancake, Catalogue), DishValue.Quality(Pancake, Catalogue), bare)
            + Bills.Bill(DishValue.Worth(Stew, Catalogue), DishValue.Quality(Stew, Catalogue), bare);
        Assert.Equal(expected, rig.World.Player.Money);
        Assert.All(guests, g => Assert.Equal(GuestPhase.Done, g.Phase));
    }

    [Fact]
    public void A_decoration_near_the_table_raises_the_bill()
    {
        var rig = new DiningRig();
        var table = rig.Site("two", Ids.Table2, new Vector3(100, 0, 0));
        rig.Site("plant", Decorations.Bathhouse.First(), new Vector3(150, 0, 0));
        var party = rig.Seated(2, table);
        foreach (var guest in rig.Members(party)) Eat(rig, guest, Pancake);
        rig.Step();

        rig.Dining.Settle(rig.World, party);

        var decorated = new Bills.Service(0, Fresh: true, Decorations: 1, WaitedLong: false);
        long first = Bills.Bill(DishValue.Worth(Pancake, Catalogue), DishValue.Quality(Pancake, Catalogue), decorated);
        long repeat = Bills.Bill(DishValue.Worth(Pancake, Catalogue), DishValue.Quality(Pancake, Catalogue), decorated with { Repeat = true });
        Assert.Equal(first + repeat, rig.World.Player.Money);
    }

    [Fact]
    public void A_group_all_eating_does_not_walk_out_after_four_hours()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        foreach (var guest in rig.Members(party)) Eat(rig, guest, Pancake, eaten: false);
        rig.World.GameHours += Dining.GiveUp + 0.1;

        rig.Step();

        Assert.All(rig.Members(party), g => Assert.Equal(GuestPhase.Eating, g.Phase));
        Assert.Equal(0, rig.Dining.PausedUntil);
    }

    [Fact]
    public void A_group_walking_out_pays_for_what_it_ate_and_pauses_the_guests()
    {
        var rig = new DiningRig();
        var party = rig.Seated(2, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0)));
        var guests = rig.Members(party);
        Eat(rig, guests[0], Pancake, eaten: false);
        DiningRig.Order(guests[1], Stew.Key, rig.World.GameHours);
        rig.World.GameHours += Dining.GiveUp + 0.1;

        rig.Step();

        Assert.All(guests, g => Assert.Equal(GuestPhase.Done, g.Phase));
        Assert.True(rig.World.Player.Money > 0);
        Assert.Equal(rig.World.GameHours + Dining.PauseHours, rig.Dining.PausedUntil, 6);
    }

    [Fact]
    public void Orders_and_meals_are_saved()
    {
        var rig = new DiningRig();
        var guest = rig.Members(rig.Seated(1, rig.Site("two", Ids.Table2, new Vector3(100, 0, 0))))[0];
        Eat(rig, guest, Pancake, eaten: false);

        var copy = new Dining(null, default, new Stewards());
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) rig.Dining.Write(writer);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            copy.Read(reader);
        }

        var read = Assert.Single(copy.Guests);
        Assert.Equal((guest.Phase, guest.ReadyAt, guest.Order, guest.OrderedAt, guest.ServedAt, guest.Fresh, guest.EatenAt),
            (read.Phase, read.ReadyAt, read.Order, read.OrderedAt, read.ServedAt, read.Fresh, read.EatenAt));
    }

    [Fact]
    public void A_save_from_before_orders_loads_its_guests_unordered()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(12.0);
            writer.Write(0.0);
            writer.Write(1);
            writer.Write(0);
            writer.Write(1);
            writer.Write(7UL);
            writer.Write("house.of.pancakes.guests.0");
            writer.Write(0);
            writer.Write((byte)GuestPhase.Seated);
        }

        stream.Position = 0;
        var dining = new Dining(null, default, new Stewards());
        using (var reader = new BinaryReader(stream)) dining.Read(reader, 1);

        var guest = Assert.Single(dining.Guests);
        Assert.Equal((GuestPhase.Seated, -1L, (string?)null), (guest.Phase, guest.ReadyAt, guest.Order));
        Assert.Equal(12.0, dining.NextGroupAt);
    }

    /// <summary>
    /// The tick a server got to a table at, long enough ago for the first order.
    /// </summary>
    static long ServerThere(DiningRig rig) => rig.World.Tick - (long)Math.Ceiling(Dining.ServerPause / rig.World.TickSeconds);

    /// <summary>
    /// A guest who ordered a recipe now and was served it fresh; done eating unless <paramref name="eaten"/> is false.
    /// </summary>
    static void Eat(DiningRig rig, Guest guest, RecipeGrid grid, bool eaten = true)
    {
        DiningRig.Order(guest, grid.Key, rig.World.GameHours);
        Assert.True(rig.Dining.Serve(rig.World, guest.Who.Value, DiningRig.Dish(grid, rig.World.GameHours)));
        if (eaten) guest.EatenAt = rig.World.Tick;
    }
}
