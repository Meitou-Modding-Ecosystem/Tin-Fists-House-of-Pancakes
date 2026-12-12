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
    /// The stove's grid, in inventory cells: room for the nine ingredients of one dish and the dish.
    /// </summary>
    const int StoveWidth = 8, StoveHeight = 8;

    /// <summary>
    /// The serving table's grid, in inventory cells.
    /// </summary>
    const int TableWidth = 8, TableHeight = 8;

    /// <summary>
    /// The dish, the stove and the serving table.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase game) => [Dish(game), Stove(game), ServingTable(game), WelcomeStand(game)];

    /// <summary>
    /// The dish: the Foodcube's look and fields, food, made by no game recipe (only the stove makes it), one per stack since each carries its
    /// recipe.
    /// </summary>
    static FcsRecord Dish(GameDatabase game)
    {
        var model = RecordKit.Model(game, FcsRecordType.Item, Foodcube, "Foodcube");
        var record = RecordKit.Copy(model, Ids.Dish, "Dish", "ingredients");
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
        var record = OnOwnLook(game, Ids.StoveLook, standIn, Ids.Stove, "Restaurant Stove", "functionality", "upgrades to", "produces");
        SetNoHauling(record, StoveWidth, StoveHeight);
        RecordKit.Listed(record,
            "A stove for cooking to order. Press Cooking grid to set the dish its cook makes, and give someone the Cook job here.");
        return record;
    }

    /// <summary>
    /// The serving table: the Small Table's look, a store for dishes only, where cooks leave dishes and servers take them.
    /// </summary>
    static FcsRecord ServingTable(GameDatabase game)
    {
        var model = RecordKit.Model(game, FcsRecordType.Building, SmallTable, "Small Table");
        var record = RecordKit.Copy(model, Ids.ServingTable, "Serving Table", "functionality", "upgrades to", "produces");
        record.Bools["has inventory"] = true;
        RecordKit.Links(record, "functionality", (ResourceStorage, 0, 0));
        RecordKit.Links(record, "limit inventory", (Ids.Dish, 0, 100));
        SetGrid(record, TableWidth, TableHeight);
        RecordKit.Listed(record, "Cooks set finished dishes down here and servers carry them to the tables. Holds dishes only.");
        return record;
    }

    /// <summary>
    /// The Welcome stand: its own menu board model when the deployed data has it (docs/structures.md), else the Shop Counter's look, at the Shop
    /// Counter's build cost and with no storage; its window sets the Serving Menu.
    /// </summary>
    static FcsRecord WelcomeStand(GameDatabase game)
    {
        var standIn = RecordKit.Model(game, FcsRecordType.Building, ShopCounter, "Shop Counter");
        var record = OnOwnLook(game, Ids.WelcomeStandLook, standIn, Ids.WelcomeStand, "Welcome Stand",
            "functionality", "upgrades to", "produces", "limit inventory");
        record.Bools["has inventory"] = false;
        RecordKit.Listed(record, "Guests wait here to be seated. Press Serving Menu to choose the ingredients, the dishes and the opening hours.");
        return record;
    }

    /// <summary>
    /// A piece copied from the building the structure import made from its own model (docs/structures.md, <paramref name="look"/>) when the data
    /// has it, keeping <paramref name="standIn"/>'s build cost; else copied from the stand-in (tests and tools that read the game without the
    /// deployed mod).
    /// </summary>
    static FcsRecord OnOwnLook(GameDatabase game, string look, GameRecord standIn, string id, string name, params string[] skip)
    {
        var model = game.Find(look) is { Type: FcsRecordType.Building } own ? own : standIn;
        var record = RecordKit.Copy(model, id, name, skip);
        if (model != standIn) KeepCost(standIn, record);

        return record;
    }

    /// <summary>
    /// A piece on its own model keeps its stand-in's build cost (its <c>construction</c> goods and Building Materials) and build speed, so only
    /// its look changes.
    /// </summary>
    static void KeepCost(GameRecord standIn, FcsRecord record)
    {
        RecordKit.CopyLinks(standIn, record, "construction");
        record.Ints["build materials"] = standIn.Ints.GetValueOrDefault("build materials");
        record.Floats["build speed mult"] = standIn.Floats.GetValueOrDefault("build speed mult", 1);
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
