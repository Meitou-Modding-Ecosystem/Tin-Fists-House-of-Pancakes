using System.Collections.Immutable;
using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Records;
using HouseOfPancakes.Recipes;
using Meitou.Data.Gameplay.Ai;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;

namespace HouseOfPancakes.Tests;

/// <summary>
/// Squad meals (docs/house-of-pancakes.md "Squad meals"): a dining table's Eat here button sits the player's people down, each eats a dish of its
/// own and gets up fed, on the meal goal's row 5305 throughout.
/// </summary>
public sealed class MealTests
{
    [Fact]
    public void Eat_here_seats_the_players_people_who_carry_a_dish_at_their_own_seats()
    {
        var rig = new Rig();
        var a = rig.Person(dish: true);
        var b = rig.Person(dish: true);

        rig.Meals.Ask(rig.World, rig.Table.Id, [a, b]);

        Assert.Equal(2, rig.Meals.Diners.Count);
        Assert.All(rig.Meals.Diners, d => Assert.Equal(rig.Table.Id, d.Table));
        Assert.Equal(2, rig.Meals.Diners.Select(d => d.Spot).Distinct().Count());
        Assert.Equal([rig.Table.Id], rig.Meals.Tables);
    }

    [Fact]
    public void Someone_with_no_dish_and_none_spare_stays_and_the_player_is_told()
    {
        var rig = new Rig();
        var hungry = rig.Person(dish: false);

        rig.Meals.Ask(rig.World, rig.Table.Id, [hungry]);

        Assert.Empty(rig.Meals.Diners);
        Assert.Contains("There is no dish for one of them.", rig.World.TakeMessages());
    }

    [Fact]
    public void Nobody_selected_asks_for_a_selection_and_another_factions_character_is_left_out()
    {
        var rig = new Rig();
        var stranger = rig.Person(dish: true, faction: 3);

        rig.Meals.Ask(rig.World, rig.Table.Id, []);
        rig.Meals.Ask(rig.World, rig.Table.Id, [stranger]);

        Assert.Empty(rig.Meals.Diners);
        Assert.Contains("Select your people first, then press Eat here.", rig.World.TakeMessages());
    }

    [Fact]
    public void A_table_guests_hold_takes_no_meal_and_guests_are_not_seated_at_a_meals_table()
    {
        var rig = new Rig();
        rig.Dining.Seated(2, rig.Table);

        rig.Meals.Ask(rig.World, rig.Table.Id, [rig.Person(dish: true)]);

        Assert.Empty(rig.Meals.Diners);
        Assert.Contains("Guests are eating at that table.", rig.World.TakeMessages());

        var other = new Rig();
        other.Meals.Ask(other.World, other.Table.Id, [other.Person(dish: true)]);
        var party = other.Dining.Party(2, atStand: true);
        other.Dining.Step();
        other.Dining.Steward();
        other.Dining.Step();
        Assert.Null(party.Table);
    }

    [Fact]
    public void The_meal_goal_walks_a_far_diner_to_its_seat_on_the_meal_row()
    {
        var rig = new Rig();
        var who = rig.Person(dish: true);
        rig.Meals.Ask(rig.World, rig.Table.Id, [who]);

        Assert.True(rig.Start(who));

        var running = rig.World.Characters.Cold(who.Slot)!.Running;
        Assert.Equal(Meals.Row, running!.Row);
        Assert.Equal((TaskType)5305, Meals.Row);
        Assert.Equal((byte)CharacterTask.GoTo, rig.World.Characters.Next[who.Slot].Task);
    }

    [Fact]
    public void A_diner_beside_its_seat_sits_eats_its_own_dish_and_gets_up_fed()
    {
        var rig = new Rig();
        var who = rig.Person(dish: true);
        rig.Meals.Ask(rig.World, rig.Table.Id, [who]);
        var diner = rig.Meals.Diners.Single();
        rig.World.Characters.Next[who.Slot].Position = rig.Dining.Dining.Seats.SeatAt(rig.World, rig.Table, diner.Spot);

        Assert.True(rig.Start(who));
        Assert.True(diner.Sitting);
        rig.Meals.Step(rig.World);
        Assert.True(diner.EatenAt > rig.World.Tick);

        diner.EatenAt = rig.World.Tick;
        rig.Meals.Step(rig.World);

        var cold = rig.World.Characters.Cold(who.Slot)!;
        Assert.Empty(rig.Meals.Diners);
        Assert.DoesNotContain(cold.Inventory!.Items, Dishes.IsDish);
        Assert.Equal(0.3f, cold.Medical!.Fed, 3);
    }

    [Fact]
    public void An_order_ends_the_meal()
    {
        var rig = new Rig();
        var who = rig.Person(dish: true);
        rig.Meals.Ask(rig.World, rig.Table.Id, [who]);

        ((IModGoal)rig.Meals).End(rig.World, who.Slot, who, Meals.Row, ModGoalEnd.Order);

        Assert.Empty(rig.Meals.Diners);
    }

    [Fact]
    public void The_diners_are_saved_and_read_back()
    {
        var rig = new Rig();
        rig.Meals.Ask(rig.World, rig.Table.Id, [rig.Person(dish: true)]);
        var diner = rig.Meals.Diners.Single();
        diner.EatenAt = 1234;

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) rig.Meals.Write(writer);
        stream.Position = 0;
        var read = new Meals(rig.Dining.Dining, k => k);
        using (var reader = new BinaryReader(stream)) read.Read(reader);

        var back = read.Diners.Single();
        Assert.Equal((diner.Who, diner.Table, diner.Chair, diner.Spot, 1234L), (back.Who, back.Table, back.Chair, back.Spot, back.EatenAt));
    }

    [Fact]
    public void An_owned_dining_table_has_an_eat_here_button_that_queues_the_meal()
    {
        var sent = new List<SimCommand>();
        UiBuildingContext Context(string record, bool owned) =>
            new(new UiSelectedBuilding("i", record, "t1", "Table", owned), WorldSnapshot.Empty, () => 9, sent.Add);

        Assert.Empty(GuestPanels.Actions(Context(Ids.Table4, owned: false)));
        Assert.Empty(GuestPanels.Actions(Context(Ids.ServingTable, owned: true)));

        GuestPanels.Actions(Context(Ids.Table4, owned: true)).Single(a => a.Caption == "Eat here").Press();

        var meal = Assert.IsType<SquadMealCommand>(Assert.Single(sent));
        Assert.Equal(("t1", 9L), (meal.Table, meal.Tick));
        Assert.Empty(meal.Diners);
    }

    /// <summary>
    /// The dining rig with a 4 seat table 20 m off and the squad meals over its guests.
    /// </summary>
    sealed class Rig
    {
        public readonly DiningRig Dining = new();
        public readonly Meals Meals;
        public readonly BuildSite Table;

        public Rig()
        {
            Table = Dining.Site("table", Ids.Table4, new Vector3(0, 0, 200));
            Meals = new Meals(Dining.Dining, key => "Dish " + key);
            Dining.Dining.Meals = Meals;
        }

        public World World => Dining.World;

        /// <summary>
        /// A person 50 m from the table, of the player's faction unless given, hunger 1, carrying a dish of 30 charges or nothing.
        /// </summary>
        public CharacterId Person(bool dish, int faction = 0)
        {
            var who = Dining.Spawn(new Vector3(500, 0, 0));
            var cold = World.Characters.Cold(who.Slot)!;
            cold.Faction = faction;
            cold.Inventory = new Inventory();
            cold.Medical = new MedicalState([]) { Hunger = 1 };
            if (dish)
            {
                var item = DiningRig.Dish(new RecipeGrid([Kitchen.Bread, Kitchen.Meat, null, null, null, null, null, null, null]), 10);
                item.Charges = 30;
                Assert.True(cold.Inventory.Add(item));
            }

            return who;
        }

        /// <summary>
        /// The meal goal won for a character: its act-out starts.
        /// </summary>
        public bool Start(CharacterId who) => ((IModGoal)Meals).Start(World, new ModGoalStart(who.Slot, who, null!, Meals.Row, default));
    }
}
