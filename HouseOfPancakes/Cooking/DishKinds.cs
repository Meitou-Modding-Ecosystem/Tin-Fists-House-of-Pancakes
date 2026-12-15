using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;

namespace HouseOfPancakes.Cooking;

/// <summary>
/// One kind of dish as the player sees it (docs/house-of-pancakes.md "Dishes"): its item record, the model shown on a table while it is eaten
/// and its inventory icon (<c>items/icons/houseofpancakes-dish-&lt;Icon&gt;.png</c>, made by tools/make-icons.py).
/// </summary>
public sealed record DishKind(string Record, string Look, string Icon);

/// <summary>
/// The kinds of dish, picked by a recipe's <see cref="DishShape"/>: a bake is a casserole, a salad or skewer grilled meat, a toast or odd toast
/// flapjacks, a taco or odd taco a taco, any other shape the rice bowl (the plain Dish record, which dishes from before the kinds keep).
/// </summary>
public static class DishKinds
{
    /// <summary>
    /// The rice bowl: every shape without a kind of its own.
    /// </summary>
    public static DishKind RiceBowl { get; } = new(Ids.Dish, Ids.RiceBowlLook, "rice-bowl");

    /// <summary>
    /// The casserole: a bake.
    /// </summary>
    public static DishKind Casserole { get; } = new(Ids.CasseroleDish, Ids.CasseroleLook, "casserole");

    /// <summary>
    /// The grilled meat: a salad or a skewer.
    /// </summary>
    public static DishKind GrilledMeat { get; } = new(Ids.GrilledMeatDish, Ids.GrilledMeatLook, "grilled-meat");

    /// <summary>
    /// The flapjacks: a toast or an odd toast.
    /// </summary>
    public static DishKind Flapjacks { get; } = new(Ids.FlapjackDish, Ids.CactusJackLook, "flapjacks");

    /// <summary>
    /// The taco: a taco or an odd taco.
    /// </summary>
    public static DishKind Taco { get; } = new(Ids.TacoDish, Ids.TacoLook, "taco");

    /// <summary>
    /// Every kind, the rice bowl first.
    /// </summary>
    public static IReadOnlyList<DishKind> All { get; } = [RiceBowl, Casserole, GrilledMeat, Flapjacks, Taco];

    /// <summary>
    /// The dish records' ids.
    /// </summary>
    static readonly HashSet<string> Records = [.. All.Select(k => k.Record)];

    /// <summary>
    /// The kind of a dish of this shape.
    /// </summary>
    public static DishKind Of(DishShape shape) => shape switch
    {
        DishShape.Bake => Casserole,
        DishShape.Salad or DishShape.Skewer => GrilledMeat,
        DishShape.Toast or DishShape.OddToast => Flapjacks,
        DishShape.Taco or DishShape.OddTaco => Taco,
        _ => RiceBowl,
    };

    /// <summary>
    /// Whether an item record is one of the dishes.
    /// </summary>
    public static bool IsDish(string? record) => record is not null && Records.Contains(record);
}
