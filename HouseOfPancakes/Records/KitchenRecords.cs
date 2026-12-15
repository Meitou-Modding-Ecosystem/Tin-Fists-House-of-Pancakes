using System.Numerics;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Recipes;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace HouseOfPancakes.Records;

/// <summary>
/// The dish item, the stove and the serving table (docs/house-of-pancakes.md "Records"). Each copies a game record for its look and fields.
/// </summary>
static class KitchenRecords
{
    /// <summary>
    /// The game's Foodcube, the dish's stand-in look.
    /// </summary>
    const string Foodcube = "43959-rebirth.mod";

    /// <summary>
    /// The game's Cooking Stove, the stove's stand-in look.
    /// </summary>
    const string CookingStove = "1944-gamedata.base";

    /// <summary>
    /// The game's Small Table, the serving table's stand-in look.
    /// </summary>
    const string SmallTable = "3471-otto.mod";

    /// <summary>
    /// What the heat lamp upgrade adds to the serving table's cost: the game's Electrical Components, Iron Plates and Copper Alloy Plates, and how
    /// many of each (the owner's numbers).
    /// </summary>
    static readonly (string Item, int Count)[] HeatLampCost = [("42164-gamedata.base", 1), ("42159-gamedata.base", 1), ("42160-gamedata.base", 2)];

    /// <summary>
    /// The heat lamp's power draw (the owner's number), as the game's negative <c>power output</c> of a consumer.
    /// </summary>
    public const int HeatLampPower = 5;

    /// <summary>
    /// The game's Resource storage functionality: a store limited by <c>limit inventory</c> or <c>itemtype limit</c>.
    /// </summary>
    const string ResourceStorage = "1518-gamedata.base";

    /// <summary>
    /// The game's Shop Counter, whose look the Welcome stand takes.
    /// </summary>
    const string ShopCounter = "3469-otto.mod";

    /// <summary>
    /// <c>item function</c> of food: the dish is eaten as food.
    /// </summary>
    const int FoodFunction = 3;

    /// <summary>
    /// The dish record's own <c>charges</c>: above 1 so the game counts it as food. A cooked dish's charges are set to its ingredients' nutrition.
    /// </summary>
    const float DishCharges = 2;

    /// <summary>
    /// The smallest the stove's grid gets, in inventory cells, whatever the ingredients' sizes.
    /// </summary>
    const int StoveMinimum = 8;

    /// <summary>
    /// The mod's folder under the game's mods folder, which item icon paths name.
    /// </summary>
    public const string ModFolder = "HouseOfPancakes";

    /// <summary>
    /// The stove's <c>stackable bonus mult</c>: inside it each ingredient stacks five times as high as it does elsewhere.
    /// </summary>
    public const float StoveStack = 5;

    /// <summary>
    /// How far in front of its centre (local +Z) the stove's own model is worked from, in world units: its 0.76 m depth halved and half a metre
    /// more.
    /// </summary>
    public const float StoveFront = 8.8f;

    /// <summary>
    /// Where along its 2.3 m front the stove's own model is worked from (local X), in world units: left, middle and right.
    /// </summary>
    static readonly float[] StoveSpots = [-7.2f, 0, 7.2f];

    /// <summary>
    /// Where the Welcome stand's own model is worked from, in world units: beside its painted front, to the right as guests see it (local -X is
    /// their left), a little forward, facing the way the sign does, so its steward stands next to it and not in front of it.
    /// </summary>
    public static readonly Vector3 StandSpot = new(9, 0, 2);

    /// <summary>
    /// The serving table's grid, in inventory cells.
    /// </summary>
    const int TableWidth = 8, TableHeight = 8;

    /// <summary>
    /// The dish, the stove, the serving table and its heat lamp upgrade.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase game) =>
        [.. DishKinds.All.Select(kind => Dish(game, kind)), Stove(game), ServingTable(game), HeatedServingTable(game), WelcomeStand(game)];

    /// <summary>
    /// A dish of a kind: the Foodcube's look and fields, food, made by no game recipe (only the stove makes it), one per stack since each carries
    /// its recipe, with the kind's own icon (made by tools/make-icons.py) in place of a picture drawn from the mesh: the game takes an <c>icon</c>
    /// file by its bare name from its Icons group, which a mod's <c>items/icons</c> folder joins.
    /// </summary>
    static FcsRecord Dish(GameDatabase game, DishKind kind)
    {
        var model = RecordKit.Model(game, FcsRecordType.Item, Foodcube, "Foodcube");
        var record = RecordKit.Copy(model, kind.Record, "Dish", "ingredients");
        record.Filenames["icon"] = $@".\mods\{ModFolder}\items\icons\houseofpancakes-dish-{kind.Icon}.png";
        record.Bools["auto icon image"] = false;
        record.Ints["item function"] = FoodFunction;
        record.Floats["charges"] = DishCharges;
        record.Ints["stackable"] = 1;
        record.Strings["description"] = "A dish cooked to order on a restaurant stove. Its name, worth and how filling it is come from its recipe.";
        return record;
    }

    /// <summary>
    /// The stove: its own model when the deployed data has it, else the Cooking Stove's look, at the Cooking Stove's build cost; a store no hauler
    /// fills (only its cook puts ingredients in), in the restaurant build menu.
    /// </summary>
    static FcsRecord Stove(GameDatabase game)
    {
        var standIn = RecordKit.Model(game, FcsRecordType.Building, CookingStove, "Cooking Stove");
        var record = RecordKit.OnOwnLook(game, Ids.StoveLook, standIn, Ids.Stove, "Restaurant Stove", "functionality", "upgrades to", "produces");
        if (game.Find(Ids.StoveLook) is { Type: FcsRecordType.Building }) RecordKit.UseNodes(record, StoveFront, RecordKit.FacingIn, StoveSpots);
        var (width, height) = StoveGrid(game);
        SetNoHauling(record, width, height);
        record.Floats["stackable bonus mult"] = StoveStack;
        RecordKit.Listed(record,
            "A stove for cooking to order. Press Cooking grid to set the dish its cook makes, and give someone the Cook job here.");
        return record;
    }

    /// <summary>
    /// The serving table: its own model when the deployed data has it, else the Small Table's look, at the Small Table's build cost; a store no
    /// hauler fills, where cooks leave dishes and servers take them, upgraded in place to <see cref="HeatedServingTable"/>. Not a store limited
    /// to the dish: the game sizes a resource storage limited to one item as that item's footprint, which holds a single dish.
    /// </summary>
    static FcsRecord ServingTable(GameDatabase game)
    {
        var record = TableOf(game, Ids.ServingTableLook, Ids.ServingTable, "Serving Table");
        RecordKit.Links(record, "upgrades to", (Ids.HeatedServingTable, 0, 0));
        RecordKit.Listed(record, "Cooks set dishes down here when a stove fills up, and servers carry them to the tables. Holds dishes only.");
        return record;
    }

    /// <summary>
    /// The serving table with a heat lamp: the serving table's store on its own model (with the lamp), costing the serving table's goods and
    /// the lamp's (<see cref="HeatLampCost"/>), so upgrading a serving table owes only the lamp, and drawing <see cref="HeatLampPower"/>.
    /// </summary>
    static FcsRecord HeatedServingTable(GameDatabase game)
    {
        var record = TableOf(game, Ids.HeatedServingTableLook, Ids.HeatedServingTable, "Serving Table with Heat Lamp");
        if (!record.References.TryGetValue("construction", out var cost)) record.References["construction"] = cost = [];
        foreach (var (item, count) in HeatLampCost) cost.Add(new FcsReference(item, count, 0, 0));
        record.Ints["power output"] = -HeatLampPower;

        RecordKit.Listed(record, "A serving table under a heat lamp. While it has power, dishes kept here stay fresh twice as long. Holds dishes only.");
        return record;
    }

    /// <summary>
    /// A serving table on <paramref name="look"/> (the Small Table's when the data lacks it), an 8x8 store no hauler fills.
    /// </summary>
    static FcsRecord TableOf(GameDatabase game, string look, string id, string name)
    {
        var standIn = RecordKit.Model(game, FcsRecordType.Building, SmallTable, "Small Table");
        var record = RecordKit.OnOwnLook(game, look, standIn, id, name, "functionality", "upgrades to", "produces");
        SetNoHauling(record, TableWidth, TableHeight);
        return record;
    }

    /// <summary>
    /// The Welcome stand: its own menu board model when the deployed data has it (docs/structures.md), else the Shop Counter's look, at the Shop
    /// Counter's build cost and with no storage; its window sets the Serving Menu.
    /// </summary>
    static FcsRecord WelcomeStand(GameDatabase game)
    {
        var standIn = RecordKit.Model(game, FcsRecordType.Building, ShopCounter, "Shop Counter");
        var record = RecordKit.OnOwnLook(game, Ids.WelcomeStandLook, standIn, Ids.WelcomeStand, "Welcome Stand",
            "functionality", "upgrades to", "produces", "limit inventory");
        record.Bools["has inventory"] = false;
        if (game.Find(Ids.WelcomeStandLook) is { Type: FcsRecordType.Building })
            RecordKit.UseNodes(record, StandSpot.Z, RecordKit.FacingOut, StandSpot.X);
        RecordKit.Listed(record, "Guests wait here to be seated. Press Serving Menu to choose the ingredients, the dishes and the opening hours.");
        return record;
    }

    /// <summary>
    /// The stove's grid, in inventory cells: a dish of nine of the largest ingredient, three times the widest ingredient's footprint across and three
    /// times the tallest's down (the base game's Wheatstraw and Water are 5x5, so 15x15), at least <see cref="StoveMinimum"/> each way.
    /// </summary>
    public static (int Width, int Height) StoveGrid(GameDatabase game)
    {
        var records = IngredientCatalogue.From(game).All.Select(i => game.Find(i.Id)).OfType<GameRecord>().ToList();
        int width = records.Select(r => r.GetInt("inventory footprint width")).DefaultIfEmpty(0).Max();
        int height = records.Select(r => r.GetInt("inventory footprint height")).DefaultIfEmpty(0).Max();
        return (Math.Max(3 * width, StoveMinimum), Math.Max(3 * height, StoveMinimum));
    }

    /// <summary>
    /// Makes the piece a store the hauling AI finds nothing to put in: a Resource storage whose <c>itemtype limit</c> is BUILDING, a type no item
    /// has (Bathhouse's job posts do the same).
    /// </summary>
    static void SetNoHauling(FcsRecord record, int width, int height)
    {
        record.Bools["has inventory"] = true;
        RecordKit.Links(record, "functionality", (ResourceStorage, 0, 0));
        record.References.Remove("limit inventory");
        record.Ints["itemtype limit"] = (int)FcsRecordType.Building;
        SetGrid(record, width, height);
    }

    /// <summary>
    /// Sets the piece's storage grid, in inventory cells.
    /// </summary>
    static void SetGrid(FcsRecord record, int width, int height)
    {
        record.Ints["storage size width"] = width;
        record.Ints["storage size height"] = height;
    }
}
