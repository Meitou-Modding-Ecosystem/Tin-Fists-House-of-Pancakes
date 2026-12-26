using GutenStructure.WhatsNew;
using HouseOfPancakes.Cooking;
using HouseOfPancakes.Guests;
using HouseOfPancakes.Kitchen;
using HouseOfPancakes.Network;
using HouseOfPancakes.Recipes;
using HouseOfPancakes.Records;
using Meitou.Data;
using Meitou.Data.Gameplay.Economy;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Production;

namespace HouseOfPancakes;

/// <summary>
/// The mod's entry, named by "entry" in meitou.json (docs/house-of-pancakes.md): finds the ingredients of the loaded data, then registers the
/// settings, the system that keeps the save's recipe book and runs the jobs and guests, the windows and panels, and the debug rows. Its records
/// (dish, kitchen and dining pieces, guest goal and groups, research) are added in the data phase.
/// </summary>
public sealed class HouseOfPancakesMod : IMod, IModDataPhase
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "house.of.pancakes";

    /// <summary>
    /// The snapshot extra's name: the kitchen's view (<see cref="KitchenViewCodec"/>).
    /// </summary>
    public const string ViewName = "view";

    /// <summary>
    /// How many names the sample debug row lists when no count is typed.
    /// </summary>
    const int DefaultSamples = 10;

    /// <summary>
    /// The system of the latest world, for the debug rows.
    /// </summary>
    PancakesSystem? _latest;

    /// <summary>
    /// Adds the mod's records.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        foreach (var record in PancakesData.Records(context.Data)) context.Apply(record);
        int linked = AnimationRecords.LinkRaces(context);
        context.Log($"animations linked to {linked} races on the human skeletons");
    }

    /// <summary>
    /// Registers everything the mod runs.
    /// </summary>
    public void Initialize(ModContext context)
    {
        WhatsNewWindow.Add(context, context.AddSettings(PancakesSettings.Current));
        var catalogue = IngredientCatalogue.From(context.Data);
        context.Log($"{catalogue.All.Count} ingredients");

        long dishBase = DishBase(context.Data);
        var decorations = Decorations.From(context.Data);
        context.Log($"{decorations.Ids.Count} decorations");
        var purpose = context.RngPurpose;
        context.AddSystem(
            "house-of-pancakes", build => _latest = new PancakesSystem(catalogue, dishBase, build.Data, purpose, decorations), SystemAnchor.End);
        Jobs(context);
        if (FiefdomDraw.Patch(context.Harmony) is { } drawn) context.Log(drawn);
        if (FiefdomSeats.Patch(context.Harmony) is { } seats) context.Log(seats);
        context.AddGoalType(Dining.Row, "House of Pancakes: dining at the restaurant");
        context.AddGoalType(Meals.Row, "House of Pancakes: a squad meal at the restaurant");
        context.AddGoalType(StewardPosts.Row, "House of Pancakes: keeping the restaurant's post");
        var feed = Network(context, catalogue);
        context.AddUi(new StoveWindow(() => feed.Shown, context.Enqueue, () => context.Tick));
        var performance = new PerformanceWindow(() => feed.Shown);
        context.AddUi(performance);
        context.AddUi(new WelcomeWindow(() => feed.Shown, context.Enqueue, () => context.Tick, performance.Open));
        context.AddUi(new DishTooltip(() => feed.Shown));
        context.AddUi(new GuestPanels(() => feed.Shown));
        context.AddFrame(new PlateDrawing(() => feed.Shown, context.Meshes).Frame);
        var bills = new BillLabels(() => feed.Shown);
        context.AddUi(bills);
        context.AddFrame(bills.Frame);
        context.AddDebugCommand("House of Pancakes: sample recipe names (count)", debug => Samples(debug, catalogue), hasField: true);
        context.AddDebugCommand("House of Pancakes: list ingredients", _ => Told(context, Ingredients(catalogue)));
        context.AddDebugCommand("House of Pancakes: send guests (kind)", debug => Send(context, debug), hasField: true);
    }

    /// <summary>
    /// Registers the Cook, Seat Guests and Serve Tables jobs and their offers on the pieces' right-click menus, whose rows send the mod's own
    /// command so a joined player's take too (<see cref="OfferedJobs"/>).
    /// </summary>
    static void Jobs(ModContext context)
    {
        context.AddJobType(Cooks.Type, Cooks.Name);
        context.AddJobType(Stewards.Type, Stewards.Name);
        context.AddJobType(Servers.Type, Servers.Name);
        ModJobOffer[] offers = [Cooks.Offer, Stewards.Offer, Servers.Offer];
        foreach (var offer in offers) context.AddJobOffer(offer);

        OfferedJobs.Register(context, offers);
    }

    /// <summary>
    /// The mod's side of a shared game (docs/house-of-pancakes.md "Multiplayer"): its commands, the kitchen's view sent with each snapshot, and the
    /// feed the interface reads it from.
    /// </summary>
    KitchenFeed Network(ModContext context, IngredientCatalogue catalogue)
    {
        Commands.Register(context);
        context.RegisterSnapshotExtra(ViewName, new KitchenViewCodec());
        context.AddSystem("house-of-pancakes view", _ => new ViewSource(() => _latest), SystemAnchor.End);
        var feed = new KitchenFeed(catalogue);
        context.AddFrame(frame => feed.Take(frame.Snapshot));
        return feed;
    }

    /// <summary>
    /// Queues a group of the typed guest kind (drifters, traders, hunters or shek) for the next tick, whatever the hours and pacing say.
    /// </summary>
    string Send(ModContext context, DebugCommandContext debug)
    {
        string key = debug.Field.Trim().ToLowerInvariant();
        if (GuestKinds.All.FirstOrDefault(k => k.Key == key) is null) return $"Kinds: {string.Join(", ", GuestKinds.All.Select(k => k.Key))}";

        context.Enqueue(new SendGuestsCommand(key) { Tick = debug.Tick });
        return $"Sending {key} to the restaurant.";
    }

    /// <summary>
    /// The Dish record's own trade value, which dishes' prices are scaled from; 0 when the data has no Dish.
    /// </summary>
    static long DishBase(GameDatabase data) =>
        data.Find(Ids.Dish) is { } dish ? ItemValue.Of(data, dish, 0, true, PriceConstants.FromDatabase(data)) : 0;

    /// <summary>
    /// Names a few random grids of the catalogue's ingredients, so the namer can be seen in game.
    /// </summary>
    string Samples(DebugCommandContext debug, IngredientCatalogue catalogue)
    {
        if (catalogue.All.Count == 0) return "No ingredients in the loaded data.";

        int count = int.TryParse(debug.Field.Trim(), out int typed) ? Math.Clamp(typed, 1, 100) : DefaultSamples;
        ulong seed = _latest?.Seed ?? 0;
        var random = new Random(unchecked((int)(seed ^ (ulong)debug.Tick)));
        var names = Enumerable.Range(0, count).Select(_ => Sample(random, catalogue, seed));
        return string.Join("\n", names);
    }

    /// <summary>
    /// One random grid and its name, for the debug row only (never saved).
    /// </summary>
    static string Sample(Random random, IngredientCatalogue catalogue, ulong seed)
    {
        var cells = new string?[RecipeGrid.Cells];
        int filled = random.Next(1, RecipeGrid.Cells + 1);
        foreach (int cell in Enumerable.Range(0, RecipeGrid.Cells).OrderBy(_ => random.Next()).Take(filled))
            cells[cell] = catalogue.All[random.Next(catalogue.All.Count)].Id;

        var grid = new RecipeGrid(cells);
        return $"{RecipeNamer.Name(grid, catalogue, seed)}: {Describe(grid, catalogue)}";
    }

    /// <summary>
    /// The grid's rows as text: names, "." for an empty cell.
    /// </summary>
    static string Describe(RecipeGrid grid, IngredientCatalogue catalogue)
    {
        var rows = Enumerable.Range(0, RecipeGrid.Size).Select(row => string.Join(", ",
            Enumerable.Range(0, RecipeGrid.Size).Select(column => grid[row, column] is { Length: > 0 } id ? catalogue.Find(id)?.Name ?? id : ".")));
        return string.Join(" / ", rows);
    }

    /// <summary>
    /// Every ingredient with its kind, worth and nutrition.
    /// </summary>
    static string Ingredients(IngredientCatalogue catalogue) => string.Join("\n",
        catalogue.All.Select(i => $"{i.Name} ({i.Kind}{(i.Alcohol ? ", alcohol" : "")}): worth {i.Worth}, nutrition {i.Nutrition:0}"));

    /// <summary>
    /// Logs a debug answer too (the status line shows only its start).
    /// </summary>
    static string Told(ModContext context, string answer)
    {
        context.Log(answer);
        return answer;
    }
}
