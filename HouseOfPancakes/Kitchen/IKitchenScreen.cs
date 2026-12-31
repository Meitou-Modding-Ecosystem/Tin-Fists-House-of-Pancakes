using HouseOfPancakes.Recipes;

namespace HouseOfPancakes.Kitchen;

/// <summary>
/// What the windows and panels read of the kitchen: the published view and the loaded data's ingredients. In the game it is the snapshot's view
/// (<see cref="Network.KitchenFeed"/>), so it works on a joined player's game where the mod's system does not run; tests read the system itself.
/// </summary>
public interface IKitchenScreen
{
    /// <summary>
    /// The view the windows show.
    /// </summary>
    KitchenView View { get; }

    /// <summary>
    /// The ingredients of the loaded data.
    /// </summary>
    IngredientCatalogue Catalogue { get; }

    /// <summary>
    /// The ingredients the windows list for cooking: the Serving Menu's approved ones, or every one until some are approved.
    /// </summary>
    IEnumerable<Ingredient> Approved()
    {
        var approved = View.Menu.Approved;
        return approved.Count == 0 ? Catalogue.All : Catalogue.All.Where(i => approved.Contains(i.Id));
    }
}
