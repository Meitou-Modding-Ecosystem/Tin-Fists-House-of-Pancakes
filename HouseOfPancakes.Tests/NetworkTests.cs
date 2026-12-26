using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Network;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;
using static HouseOfPancakes.Tests.Kitchen;

namespace HouseOfPancakes.Tests;

/// <summary>
/// The restaurant in a shared game (docs/house-of-pancakes.md "Multiplayer"): its commands and its view cross between machines, a server takes a
/// joined player's command only for that player's own pieces and restaurant, and each clan runs a restaurant of its own that its guests pay.
/// </summary>
public sealed class NetworkTests
{
    /// <summary>
    /// The host's faction, a clan's and a faction no human plays.
    /// </summary>
    const int HostFaction = 2, Clan = 5, Stranger = 0;

    static readonly RecipeGrid Pancake = Grid([Bread, Egg, null], Empty, Empty);
    static readonly RecipeGrid Stew = Grid([Meat, Water, null], Empty, Empty);

    /// <summary>
    /// One command of every type the interface sends.
    /// </summary>
    static IReadOnlyList<SimCommand> Samples() =>
    [
        new SeeRecipeCommand(Pancake.Key) { Tick = 9 },
        new RenameRecipeCommand(Pancake.Key, "Morning Toast") { Tick = 9 },
        new FavouriteRecipeCommand(Pancake.Key, true) { Tick = 9 },
        new ToggleBillCommand("stove", Pancake.Key) { Tick = 9 },
        new BillKeepCommand("stove", Pancake.Key, 3) { Tick = 9 },
        new SquadMealCommand("table") { Tick = 9 },
        new TakeOfferedJobCommand(Cooks.Type, "stove") { Tick = 9 },
        new ApproveIngredientCommand(Bread, true) { Tick = 9 },
        new OfferDishCommand(Pancake.Key, false) { Tick = 9 },
        new OpeningHoursCommand(8, 20) { Tick = 9 },
        new LargestGroupCommand(4) { Tick = 9 },
        new GroupsPerDayCommand(7) { Tick = 9 },
        new SendGuestsCommand("drifters") { Tick = 9 },
    ];

    #region Commands

    [Fact]
    public void Every_command_of_the_mod_is_registered_once_by_a_valid_name()
    {
        var types = Registered();
        var commands = typeof(HouseOfPancakesMod).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SimCommand)) && !t.IsAbstract).ToHashSet();

        Assert.Equal(commands.OrderBy(t => t.Name), types.Select(t => t.Type).OrderBy(t => t.Name));
        Assert.Equal(types.Count, types.Select(t => t.Name).Distinct().Count());
        Assert.All(types, t => Assert.Matches("^[a-z][a-z-]{0,63}$", t.Name));
        Assert.All(types, t => Assert.NotNull(t.Allow));
        Assert.Equal(commands, Samples().Select(c => c.GetType()).ToHashSet());
    }

    [Fact]
    public void Every_command_comes_back_as_it_was_written()
    {
        var types = Registered().ToDictionary(t => t.Type);
        foreach (var command in Samples())
        {
            var type = types[command.GetType()];
            var read = type.Read(new BinaryReader(new MemoryStream(Bytes(type, command))), 9);

            Assert.Equal(command, read);
        }
    }

    [Fact]
    public void A_joined_player_is_refused_a_command_for_another_clans_stove_or_table()
    {
        using var world = World(out int seat);
        Site(world, "ours", Ids.Stove, Clan);
        Site(world, "hosts", Ids.Stove, HostFaction);
        Site(world, "our-table", Ids.Table4, Clan);
        Site(world, "host-table", Ids.Table4, HostFaction);
        var types = Registered().ToDictionary(t => t.Type);

        Assert.True(Allows(world, types, new ToggleBillCommand("ours", Pancake.Key) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new ToggleBillCommand("hosts", Pancake.Key) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new BillKeepCommand("hosts", Pancake.Key, 2) { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new SquadMealCommand("our-table") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new SquadMealCommand("host-table") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new TakeOfferedJobCommand(Cooks.Type, "hosts") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new ToggleBillCommand("gone", Pancake.Key) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new ToggleBillCommand("ours", Pancake.Key) { Tick = 1, Seat = 9 }));
    }

    [Fact]
    public void Menu_and_book_commands_need_a_seat_and_debug_guests_only_the_host()
    {
        using var world = World(out int seat);
        var types = Registered().ToDictionary(t => t.Type);

        Assert.True(Allows(world, types, new OpeningHoursCommand(8, 20) { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new RenameRecipeCommand(Pancake.Key, "Ours") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new OfferDishCommand(Pancake.Key, true) { Tick = 1, Seat = 9 }));
        Assert.False(Allows(world, types, new SendGuestsCommand("drifters") { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new SendGuestsCommand("drifters") { Tick = 1, Seat = 0 }));
    }

    [Fact]
    public void A_clans_menu_commands_change_its_own_restaurant_and_leave_the_hosts_alone()
    {
        using var world = World(out int seat);
        var system = new PancakesSystem(Catalogue);

        system.Inputs(world,
        [
            new OpeningHoursCommand(8, 20) { Tick = 0, Seat = seat },
            new OfferDishCommand(Pancake.Key, true) { Tick = 0, Seat = seat },
            new ApproveIngredientCommand(Bread, true) { Tick = 0, Seat = seat },
        ]);
        system.Inputs(world, [new LargestGroupCommand(3) { Tick = 0 }]);

        Assert.Equal((8, 20), (system.MenuOf(Clan).OpensAt, system.MenuOf(Clan).ClosesAt));
        Assert.Equal([Pancake.Key], system.MenuOf(Clan).Dishes);
        Assert.Equal((0, ServingMenu.DayHours), (system.MenuOf(HostFaction).OpensAt, system.MenuOf(HostFaction).ClosesAt));
        Assert.Empty(system.MenuOf(HostFaction).Dishes);
        Assert.Empty(system.MenuOf(HostFaction).Approved);
        Assert.Equal(3, system.MenuOf(HostFaction).LargestGroup);
        Assert.Equal(ServingMenu.MostGuests, system.MenuOf(Clan).LargestGroup);
        Assert.NotNull(system.View.Find(Pancake.Key));
    }

    [Fact]
    public void Eat_here_seats_only_the_senders_selected_people_of_the_tables_owner()
    {
        var rig = new DiningRig();
        int seat = AddClan(rig.World, Clan);
        var table = rig.Site("table", Ids.Table4, new Vector3(0, 0, 200), Clan);
        var meals = new Meals(rig.Dining, key => "Dish " + key);
        rig.Dining.Meals = meals;
        var ours = Diner(rig, Clan);
        var hosts = Diner(rig, 0);
        rig.World.Players.Seat(seat)!.Selection.AddRange([ours, hosts]);

        meals.Ask(rig.World, table.Id, Commands.SelectionOf(rig.World, new SquadMealCommand(table.Id) { Tick = 0, Seat = seat }));

        var diner = Assert.Single(meals.Diners);
        Assert.Equal(rig.World.LastingIds.Find(diner.Who), ours);
    }

    [Fact]
    public void An_offered_job_goes_only_to_the_senders_people_at_their_own_piece()
    {
        using var world = World(out int seat);
        Site(world, "ours", Ids.Stove, Clan);
        Site(world, "hosts", Ids.Stove, HostFaction);
        var ours = Person(world, Clan);
        var hosts = Person(world, HostFaction);
        world.Players.Seat(seat)!.Selection.AddRange([ours, hosts]);
        ModJobOffer[] offers = [Cooks.Offer, Stewards.Offer, Servers.Offer];

        OfferedJobs.Apply(world, new TakeOfferedJobCommand(Cooks.Type, "hosts") { Tick = 0, Seat = seat }, offers);
        Assert.Empty(Cold(world, ours).Jobs);

        OfferedJobs.Apply(world, new TakeOfferedJobCommand(Cooks.Type, "ours") { Tick = 0, Seat = seat }, offers);
        Assert.Equal(new PermaJob(Cooks.Type, "ours"), Assert.Single(Cold(world, ours).Jobs));
        Assert.Empty(Cold(world, hosts).Jobs);
    }

    #endregion

    #region Restaurants

    [Fact]
    public void Two_clans_each_run_a_restaurant_whose_guests_pay_their_own_owner()
    {
        var rig = new DiningRig();
        AddClan(rig.World, Clan);
        var clanStand = rig.Site("clan-stand", Ids.WelcomeStand, new Vector3(5000, 0, 0), Clan);
        var hostParty = rig.Seated(2, rig.Site("host-table", Ids.Table2, new Vector3(100, 0, 0)));
        var clanParty = rig.Seated(1, rig.Site("clan-table", Ids.Table2, new Vector3(5100, 0, 0), Clan), clanStand);
        rig.Eat(rig.Members(hostParty)[0], Pancake);
        rig.Eat(rig.Members(hostParty)[1], Stew);
        rig.Eat(rig.Members(clanParty)[0], Stew);
        rig.Step();

        rig.Dining.Settle(rig.World, hostParty);
        rig.Dining.Settle(rig.World, clanParty);

        Assert.Equal(Bill(Pancake) + Bill(Stew), rig.World.Player.Money);
        Assert.Equal(Bill(Stew), Played.Money(rig.World, Clan));
        Assert.Equal(0, Played.Money(rig.World, 9));
        Assert.All(rig.Members(clanParty), g => Assert.Equal(GuestPhase.Done, g.Phase));
    }

    [Fact]
    public void Cooks_and_servers_work_only_their_own_restaurants_guests()
    {
        var rig = new DiningRig();
        AddClan(rig.World, Clan);
        var clanStand = rig.Site("clan-stand", Ids.WelcomeStand, new Vector3(400, 0, 0), Clan);
        var hostTable = rig.Site("host-table", Ids.Table2, new Vector3(100, 0, 0));
        var clanTable = rig.Site("clan-table", Ids.Table2, new Vector3(300, 0, 0), Clan);
        var hostParty = rig.Seated(2, hostTable);
        var clanParty = rig.Seated(2, clanTable, clanStand);
        DiningRig.Order(rig.Members(clanParty)[0], Stew.Key, rig.World.GameHours);
        var attended = new HashSet<string>();

        Assert.Equal([(Stew.Key, 1)], rig.Dining.Wanted(Clan));
        Assert.Empty(rig.Dining.Wanted(0));
        Assert.Equal([hostParty], rig.Dining.ToOrder(rig.World, hostTable, attended).Select(p => p.Party));
        Assert.Equal([clanParty], rig.Dining.ToOrder(rig.World, clanTable, attended).Select(p => p.Party));
    }

    [Fact]
    public void Each_faction_keeps_its_restaurant_through_a_save()
    {
        var system = new PancakesSystem(Catalogue);
        system.MenuOf(HostFaction).SetHours(6, 18);
        system.MenuOf(Clan).Offer(Pancake.Key, true);
        system.MenuOf(Clan).SetGroupsPerDay(9);
        system.Guests.Restaurant(Clan).PausedUntil = 80;
        system.Guests.Restaurant(Clan).ResidentsNext = true;
        system.Guests.Restore(new Party { Tag = "house.of.pancakes.guests.0", Kind = "drifters", Stand = "stand", SentAt = 1, Owner = Clan });
        using var stream = new MemoryStream();
        system.Write(stream);

        var read = new PancakesSystem(Catalogue);
        stream.Position = 0;
        read.Read(stream);

        Assert.Equal([HostFaction, Clan], read.Guests.Restaurants.Keys);
        Assert.Equal((6, 18), (read.MenuOf(HostFaction).OpensAt, read.MenuOf(HostFaction).ClosesAt));
        Assert.Empty(read.MenuOf(HostFaction).Dishes);
        Assert.Equal([Pancake.Key], read.MenuOf(Clan).Dishes);
        Assert.Equal(9, read.MenuOf(Clan).GroupsPerDay);
        Assert.Equal((80.0, true), (read.Guests.Restaurant(Clan).PausedUntil, read.Guests.Restaurant(Clan).ResidentsNext));
        Assert.Equal(0.0, read.Guests.Restaurant(HostFaction).PausedUntil);
        Assert.Equal(Clan, Assert.Single(read.Guests.Parties).Owner);
    }

    [Fact]
    public void A_save_before_version_9_hands_its_one_restaurant_and_groups_to_the_host()
    {
        var system = new PancakesSystem(Catalogue);
        system.Read(new MemoryStream(Version8(opens: 8, closes: 20, pausedUntil: 50, stand: "stand")));
        using var world = World(out _);
        Site(world, "stand", Ids.WelcomeStand, HostFaction);

        system.Inputs(world, []);

        Assert.Equal([HostFaction], system.Guests.Restaurants.Keys);
        Assert.Equal((8, 20), (system.MenuOf(HostFaction).OpensAt, system.MenuOf(HostFaction).ClosesAt));
        Assert.Equal([Pancake.Key], system.MenuOf(HostFaction).Dishes);
        Assert.Equal(50.0, system.Guests.Restaurant(HostFaction).PausedUntil);
        Assert.Equal((7, true), (system.Guests.Restaurant(HostFaction).OutsideDay, system.Guests.Restaurant(HostFaction).ResidentsNext));
        Assert.Equal(HostFaction, Assert.Single(system.Guests.Parties).Owner);
        Assert.Equal([Pancake.Key], system.View.MenuOf(HostFaction).Dishes);
        Assert.Empty(system.View.MenuOf(Clan).Dishes);
    }

    [Fact]
    public void Only_the_factions_own_stand_and_tables_take_its_guests()
    {
        using var world = World(out _);
        Site(world, "host-stand", Ids.WelcomeStand, HostFaction);
        Site(world, "host-table", Ids.Table4, HostFaction, new Vector3(100, 0, 0));
        var clanStand = Site(world, "clan-stand", Ids.WelcomeStand, Clan, new Vector3(0, 0, 100));
        Site(world, "stranger-stand", Ids.WelcomeStand, Stranger);

        Assert.Equal("host-stand", Dining.OpenStand(world, HostFaction)?.Id);
        Assert.Null(Dining.OpenStand(world, Clan));
        Assert.Equal(0, Seating.MostSeats(world, clanStand));
        Assert.Null(Dining.OpenStand(world, Stranger));
    }

    #endregion

    #region View

    [Fact]
    public void The_view_comes_back_as_it_was_written()
    {
        var view = Sample();
        byte[] bytes = Bytes(new KitchenViewCodec(), view);
        var read = new KitchenViewCodec().Read(new BinaryReader(new MemoryStream(bytes)));

        Assert.Equal(bytes, Bytes(new KitchenViewCodec(), read));
        Assert.Equal((view.Seed, view.Host, view.Tick), (read.Seed, read.Host, read.Tick));
        Assert.Equal(view.Recipes, read.Recipes);
        Assert.Equal(view.BillOf("stove"), read.BillOf("stove"));
        Assert.Equal(view.MenuOf(Clan).Dishes, read.MenuOf(Clan).Dishes);
        Assert.Equal(view.MenuOf(Clan).Approved, read.MenuOf(Clan).Approved);
        Assert.Equal((8, 20, 3, 5), (read.MenuOf(Clan).OpensAt, read.MenuOf(Clan).ClosesAt, read.MenuOf(Clan).LargestGroup, read.MenuOf(Clan).GroupsPerDay));
        Assert.Equal(view.Stock["stand"], read.Stock["stand"]);
        Assert.Equal(view.Waits, read.Waits);
        Assert.Equal(view.Rows["table"], read.Rows["table"]);
        Assert.Equal(view.CookLines, read.CookLines);
        Assert.Equal(view.Plates, read.Plates);
        Assert.Equal(view.TableBills, read.TableBills);
        Assert.Equal(view.History.Days, read.History.Days);
        Assert.Equal(view.HistoryOf(Clan).Days, read.HistoryOf(Clan).Days);
        Assert.Equal(12, read.HistoryOf(Clan).Today);
    }

    [Fact]
    public void The_feed_shows_each_viewer_only_its_own_restaurants_menu()
    {
        var feed = new KitchenFeed(Catalogue);
        var view = Sample();

        feed.Take(new WorldSnapshot(1, []) { Extras = [new object(), view], Viewer = new SeatView { Faction = Clan } });
        Assert.True(feed.Running);
        Assert.Same(feed, feed.Shown);
        Assert.Equal([Stew.Key], feed.View.Menu.Dishes);
        Assert.Equal(90, Assert.Single(feed.View.History.Days).Income);
        Assert.Equal(view.Recipes, feed.View.Recipes);

        feed.Take(new WorldSnapshot(1, []) { Extras = [view], Viewer = new SeatView { Faction = HostFaction } });
        Assert.Equal([Pancake.Key], feed.View.Menu.Dishes);

        feed.Take(new WorldSnapshot(1, []) { Extras = [view], Viewer = new SeatView { Faction = 7 } });
        Assert.Empty(feed.View.Menu.Dishes);
        Assert.Empty(feed.View.History.Days);
        Assert.Equal(12, feed.View.History.Today);

        feed.Take(new WorldSnapshot(1, []) { Extras = [view] });
        Assert.Equal([Pancake.Key], feed.View.Menu.Dishes);

        feed.Take(null);
        Assert.False(feed.Running);
        Assert.Null(feed.Shown);
    }

    [Fact]
    public void The_source_hands_over_the_systems_last_view()
    {
        var system = new PancakesSystem(Catalogue);

        Assert.Same(KitchenView.Empty, new ViewSource(() => null).Publish(null!));
        Assert.Same(system.View, new ViewSource(() => system).Publish(null!));
    }

    static KitchenView Sample()
    {
        var host = new MenuView(ImmutableSortedSet.Create(StringComparer.Ordinal, Bread, Egg), [Pancake.Key], 0, 24);
        var clan = new MenuView(ImmutableSortedSet.Create(StringComparer.Ordinal, Meat), [Stew.Key], 8, 20) { LargestGroup = 3, GroupsPerDay = 5 };
        var bills = ImmutableDictionary.Create<string, ImmutableArray<BillLine>>(StringComparer.Ordinal).Add("stove", [new BillLine(Pancake.Key, 2)]);
        var who = new CharacterId(3, 1);
        return new KitchenView(42, [new RecipeView(Pancake.Key, "Morning Toast", true, 17)], bills)
        {
            Host = HostFaction,
            Menus = ImmutableSortedDictionary<int, MenuView>.Empty.Add(HostFaction, host).Add(Clan, clan),
            Menu = host,
            Stock = ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty.Add("stand", ImmutableDictionary<string, int>.Empty.Add(Bread, 4)),
            Waits = ImmutableDictionary<CharacterId, GuestWait>.Empty.Add(who, new GuestWait("a table", 2.5)),
            Rows = ImmutableDictionary<string, ImmutableArray<DiningRow>>.Empty.Add("table", [new DiningRow("Seated", "Drifters (2)", "tip")]),
            CookLines = ImmutableDictionary<string, string>.Empty.Add("stove", "Cooking Morning Toast"),
            Plates = [new Plate(Pancake.Key, "look", Matrix4x4.CreateTranslation(1, 2, 3))],
            TableBills = [new TableBill(new Vector3(4, 5, 6), 90)],
            Histories = ImmutableSortedDictionary<int, HistoryView>.Empty
                .Add(HostFaction, new HistoryView(12, [new HistoryDay(11, 2, 1, 5, 400, 120)]))
                .Add(Clan, new HistoryView(12, [new HistoryDay(12, 1, 0, 2, 90, -10)])),
            History = new HistoryView(12, [new HistoryDay(11, 2, 1, 5, 400, 120)]),
            Tick = 300,
        };
    }

    #endregion

    #region Helpers

    /// <summary>
    /// A version 8 save (one restaurant): an empty book, a menu with the Pancake open from <paramref name="opens"/> to <paramref name="closes"/>, no
    /// bills, one group sent to <paramref name="stand"/>, the pacing and no squad meals.
    /// </summary>
    static byte[] Version8(int opens, int closes, double pausedUntil, string stand)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write((byte)8);
        new RecipeBook().Write(w);
        var menu = new ServingMenu();
        menu.Offer(Pancake.Key, true);
        menu.SetHours(opens, closes);
        menu.Write(w);
        new StoveBills().Write(w);
        w.Write(12.0);
        w.Write(pausedUntil);
        w.Write(1);
        w.Write(1);
        WriteOldParty(w, stand);
        w.Write(0);
        w.Write(7);
        w.Write(true);
        new PancakesSystem(Catalogue).SquadMeals.Write(w);
        w.Flush();
        return stream.ToArray();
    }

    /// <summary>
    /// A group as dining format 4 wrote it (no owner).
    /// </summary>
    static void WriteOldParty(BinaryWriter w, string stand)
    {
        w.Write("house.of.pancakes.guests.0");
        w.Write("drifters");
        w.Write(stand);
        w.Write(1.0);
        w.Write(true);
        w.Write(double.NaN);
        w.Write("");
        w.Write(double.NaN);
    }

    /// <summary>
    /// What a guest who ate a fresh dish of <paramref name="grid"/> at once pays at an undecorated table.
    /// </summary>
    static long Bill(RecipeGrid grid) =>
        Bills.Bill(DishValue.Worth(grid, Catalogue), DishValue.Quality(grid, Catalogue), new Bills.Service(0, Fresh: true, Decorations: 0, WaitedLong: false));

    /// <summary>
    /// A person of <paramref name="faction"/>'s, hungry and carrying a dish, 50 m from the rig's tables.
    /// </summary>
    static CharacterId Diner(DiningRig rig, int faction)
    {
        var who = rig.Spawn(new Vector3(500, 0, 0));
        var cold = rig.World.Characters.Cold(who.Slot)!;
        cold.Faction = faction;
        cold.IsPlayer = true;
        cold.Inventory = new Meitou.Simulation.Items.Inventory();
        cold.Medical = new Meitou.Simulation.Bodies.MedicalState([]) { Hunger = 1 };
        Assert.True(cold.Inventory.Add(DiningRig.Dish(Pancake, 10)));
        return who;
    }

    static byte[] Bytes(ModCommandType type, SimCommand command)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) type.Write(writer, command);
        return buffer.ToArray();
    }

    static byte[] Bytes(KitchenViewCodec codec, KitchenView view)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) codec.Write(writer, view);
        return buffer.ToArray();
    }

    static bool Allows(World world, Dictionary<Type, ModCommandType> types, SimCommand command) => types[command.GetType()].Allow!(world, command);

    /// <summary>
    /// The mod's command types as the game would hold them.
    /// </summary>
    static List<ModCommandType> Registered()
    {
        var sink = new ListSink();
        Commands.Register(sink);
        return sink.Types;
    }

    sealed class ListSink : ICommandSink
    {
        public List<ModCommandType> Types { get; } = [];

        public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
            Types.Add(ModCommandType.Of(HouseOfPancakesMod.Id, name, codec, allow));
    }

    static Meitou.Simulation.Construction.BuildSite Site(World world, string id, string record, int owner, Vector3 at = default)
    {
        var site = new Meitou.Simulation.Construction.BuildSite { Id = id, Record = record, Owner = owner, Complete = true, Materials = [], Position = at };
        world.Buildings.Add(site);
        return site;
    }

    static CharacterId Person(World world, int faction) =>
        world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Person", Faction = faction, IsPlayer = true }, 0);

    static CharacterCold Cold(World world, CharacterId id)
    {
        Assert.True(world.Characters.TryResolveNext(id, out int slot));
        return world.Characters.Cold(slot)!;
    }

    /// <summary>
    /// A world the host plays at <see cref="HostFaction"/>, with a clan at <see cref="Clan"/> and a seat of the clan's.
    /// </summary>
    static World World(out int seat)
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = HostFaction;
        seat = AddClan(world, Clan);
        return world;
    }

    /// <summary>
    /// Adds a clan playing <paramref name="faction"/> and a seat of its to the world's roster; the seat's id. The roster's clans and seats are
    /// added by the server only, so the test reaches its internal members.
    /// </summary>
    static int AddClan(World world, int faction)
    {
        var roster = typeof(PlayerRoster);
        var add = roster.GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        var clan = (PlayerFaction)add.Invoke(world.Players, [faction])!;
        var addSeat = roster.GetMethod("AddSeat", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PlayerFaction)])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction) is gone: update the test's seat setup.");
        return ((PlayerSeat)addSeat.Invoke(world.Players, [clan])!).Id;
    }

    #endregion
}
