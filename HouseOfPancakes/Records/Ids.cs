namespace HouseOfPancakes.Records;

/// <summary>
/// The string ids of the records the mod adds in the data phase (docs/house-of-pancakes.md "Records"). Saves and other mods name them, so a number
/// is never reused for another record.
/// </summary>
public static class Ids
{
    /// <summary>
    /// The data file's name; every id ends with it.
    /// </summary>
    public const string FileName = "HouseOfPancakes.mod";

    /// <summary>
    /// A cooked dish (<c>ITEM</c>, food): one record for every recipe, the recipe kept on the item's tag.
    /// </summary>
    public const string Dish = "1-" + FileName;

    /// <summary>
    /// The dishes of their own kind (<c>ITEM</c>, the Dish's copies with their own icons; <c>Cooking/DishKinds.cs</c>): casserole (a bake),
    /// grilled meat (a salad or skewer), flapjacks (a toast) and taco.
    /// </summary>
    public const string CasseroleDish = "2-" + FileName, GrilledMeatDish = "3-" + FileName, FlapjackDish = "4-" + FileName, TacoDish = "5-" + FileName;

    /// <summary>
    /// The kitchen stove the grid window sets and a cook works (<c>BUILDING</c>).
    /// </summary>
    public const string Stove = "10-" + FileName;

    /// <summary>
    /// The serving table that holds cooked dishes for the servers (<c>BUILDING</c>).
    /// </summary>
    public const string ServingTable = "11-" + FileName;

    /// <summary>
    /// The Welcome stand that sets the Serving Menu and where the steward greets guests (<c>BUILDING</c>).
    /// </summary>
    public const string WelcomeStand = "12-" + FileName;

    /// <summary>
    /// The Welcome stand's own model, a freestanding menu board: the building the structure import makes from
    /// <c>Structures/welcome-stand.glb</c> (block 0 in <c>Structures/ids.json</c>: building 900000), present only in the deployed mod.
    /// </summary>
    public const string WelcomeStandLook = "900000-" + FileName;

    /// <summary>
    /// The Restaurant Stove's own model: the building imported from <c>Structures/restaurant-stove.glb</c> (block 1: building 900100).
    /// </summary>
    public const string StoveLook = "900100-" + FileName;

    /// <summary>
    /// The 2 seat dining table's own model: the building imported from <c>Structures/dining-table-2.glb</c> (block 2: building 900200).
    /// </summary>
    public const string Table2Look = "900200-" + FileName;

    /// <summary>
    /// The serving table's own model: the building imported from <c>Structures/serving-table.glb</c> (block 3: building 900300).
    /// </summary>
    public const string ServingTableLook = "900300-" + FileName;

    /// <summary>
    /// The serving table with a heat lamp's own model: the building imported from <c>Structures/serving-table-heat-lamp.glb</c> (block 4:
    /// building 900400).
    /// </summary>
    public const string HeatedServingTableLook = "900400-" + FileName;

    /// <summary>
    /// The cactus casserole shown on a table while a bake is eaten: the building imported from <c>Structures/dish-casserole.glb</c> (block 5:
    /// building 900500), drawn by the mod and never built.
    /// </summary>
    public const string CasseroleLook = "900500-" + FileName;

    /// <summary>
    /// The grilled meat platter shown while a salad or skewer is eaten: <c>Structures/dish-grilled-meat.glb</c> (block 6: building 900600).
    /// </summary>
    public const string GrilledMeatLook = "900600-" + FileName;

    /// <summary>
    /// The rice and vegetable bowl shown while a dish of a shape without its own model is eaten: <c>Structures/dish-rice-bowl.glb</c> (block 7: building 900700).
    /// </summary>
    public const string RiceBowlLook = "900700-" + FileName;

    /// <summary>
    /// The cactus jack flapjacks shown while a toast or odd toast is eaten: <c>Structures/dish-cactus-jack.glb</c> (block 8: building 900800).
    /// </summary>
    public const string CactusJackLook = "900800-" + FileName;

    /// <summary>
    /// The taco shown while a taco or odd taco is eaten: <c>Structures/dish-taco.glb</c> (block 9: building 900900).
    /// </summary>
    public const string TacoLook = "900900-" + FileName;

    /// <summary>
    /// The serving table's upgrade with a heat lamp, which keeps the dishes in it fresh twice as long (<c>BUILDING</c>).
    /// </summary>
    public const string HeatedServingTable = "19-" + FileName;

    /// <summary>
    /// The dining tables guests sit at: a 2 top, a 4 top and a 6 top (<c>BUILDING</c>).
    /// </summary>
    public const string Table2 = "13-" + FileName, Table4 = "14-" + FileName, Table6 = "15-" + FileName;

    /// <summary>
    /// The restaurant's seats, copies of the game's Stool, Sitting Box and Bench that only guests and squad meals sit on (<c>BUILDING</c>).
    /// </summary>
    public const string Stool = "16-" + FileName, SittingBox = "17-" + FileName, Bench = "18-" + FileName;

    /// <summary>
    /// The guest goal's <c>AI_TASK</c>: a guest walks to the Welcome stand, waits to be seated and sits at its table. Listed in every race's and
    /// the player faction's <c>AI Goals</c>.
    /// </summary>
    public const string GuestGoal = "90-" + FileName;

    /// <summary>
    /// The guest goal's task type, also the row its walks and sitting run on (README "Numbers").
    /// </summary>
    public const int GuestGoalType = 5303;

    /// <summary>
    /// The squad meal goal's <c>AI_TASK</c>: the player's characters sent to a dining table sit there and eat. Listed in the player faction's
    /// <c>AI Goals</c>.
    /// </summary>
    public const string MealGoal = "91-" + FileName;

    /// <summary>
    /// The squad meal goal's task type, also the row its walks and sitting run on (README "Numbers").
    /// </summary>
    public const int MealGoalType = 5305;

    /// <summary>
    /// The steward's post goal's <c>AI_TASK</c>: a steward with nothing else to do stands at its Welcome stand. Listed in the player faction's
    /// <c>AI Goals</c>.
    /// </summary>
    public const string PostGoal = "92-" + FileName;

    /// <summary>
    /// The steward's post goal's task type, also the row its walk and standing run on (README "Numbers").
    /// </summary>
    public const int PostGoalType = 5306;

    /// <summary>
    /// The server's talking clip's <c>ANIMATION</c> record, held while it stands at a table (<see cref="AnimationRecords"/>).
    /// </summary>
    public const string ServerTalkAnimation = "93-" + FileName;

    /// <summary>
    /// The mod's <c>ANIMATION_FILE</c>, naming the clip files for the game's male and female skeletons (<see cref="AnimationRecords"/>).
    /// </summary>
    public const string Animations = "94-" + FileName;

    /// <summary>
    /// Research: Culinary Arts unlocks the stove and serving table; Mixology, after it, unlocks serving drinks (<c>RESEARCH</c>).
    /// </summary>
    public const string CulinaryResearch = "80-" + FileName, MixologyResearch = "81-" + FileName;

    /// <summary>
    /// Research: Heat Lamps, after Culinary Arts, unlocks the serving table's heat lamp upgrade (<c>RESEARCH</c>).
    /// </summary>
    public const string HeatLampResearch = "82-" + FileName;
}
