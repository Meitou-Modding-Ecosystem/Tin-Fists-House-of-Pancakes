# Tin-Fist's House of Pancakes

A restaurant: a steward seats guests, servers take orders at tables, cooks make the dishes on a 3x3 grid, a bartender mixes drinks, and guests
pay the bill and a tip set by service quality.

## Ingredients

`IngredientCatalogue` reads the merged data once it loads. An ITEM goes into the grid when it is food, a narcotic or raw meat (`item function`
3, 8 or 15), a `food crop`, Water, named an egg ("Egg" or "Eggs" as a word: Spider Eggs), or listed in the `ingredients` of a food or narcotic
(Strawflour, Riceweed, Hemp). Mods' items count the same way, so UWE's foods join on their own.

| Kind | Rule | Base game |
| --- | --- | --- |
| Liquid | Water, or alcohol: a narcotic with `inventory sound` 12 (the bottle sound) or a drink word in its name or description | Water, Cactus Rum, Bloodrum, Grog, Sake |
| Starch | name holds bread, food cube, gohan, rice (not riceweed), flour, bun, loaf, dough, tortilla, cracker, biscuit, noodle, pancake, waffle or pastry | Bread, Foodcube, Gohan, Rice Bowl, Strawflour |
| Filling | anything else | Greenfruit, Raw Meat, Dried Meat, Hashish |

Worth is the game's trade value (`ItemValue`, quality 50); nutrition is a food's or raw meat's `charges` x `food quality mult`, else 0.
The F10 row "House of Pancakes: list ingredients" lists them with their kind, worth and nutrition.

## Recipes

Any filled grid is a recipe. Its filled cells slide up and left (`RecipeGrid.Canonical`), so a shape smaller than the grid is one recipe
wherever it sits; turned or mirrored it is another. With N ingredients there are (N+1)^9 grids, so they are never listed or named ahead of
time.

A grid is a drink when it holds a liquid and at least half its cells are liquid; Water alone is a drink.

## Names

`RecipeNamer` adapts the food cube rule to a square. Which edges of the filled cells' bounding box are starch in every cell decides the noun:

| Starch edges | Dish |
| --- | --- |
| bottom | toast |
| one other edge | leaning or upside down toast |
| two at a corner | half taco |
| top and bottom | sandwich |
| left and right | sideways sandwich, wrap |
| bottom and both sides (top open) | taco |
| three, open elsewhere | sideways or upside down taco |
| all four | calzone, pie, dumpling |
| none, starch mixed in | bake, hash |

No starch is a salad (a skewer in one line); some liquid a soup; a drink a cocktail; one ingredient in every cell a pile counted out, and a full
grid of food cubes a 4D Foodcube. A full 3x3 dish is a mega one. The flavour is the most used filling (a drink's liquid). A 64-bit FNV-1a hash of
the world's seed and the recipe's key picks the nouns and the nonsense around them (adjectives, a cook's name, an ending, a made up word), so a
grid gets the same name every time in one save and a different one in another. The word lists are in `Recipes/Words.cs`; names have no dashes
or semicolons. The F10 row "House of Pancakes: sample recipe names (count)" names random grids.

## Recipe book

The save keeps every recipe seen (cooked, ordered, listed or set on a menu): its name, made the first time and never made again, the player's
own name, a favourite flag and the tick it was last ordered (`RecipeBook`, saved by `PancakesSystem`). New ingredients in a later load never
rename a kept recipe.

## Records

Made in the data phase from the merged data (`Records/KitchenRecords.cs`), so the mod ships no game content. Saves and other mods name them by
these ids.

| Record | Id | Made from | What it is |
| --- | --- | --- | --- |
| Dish | `1-HouseOfPancakes.mod` | Foodcube (`43959-rebirth.mod`) | food made only by the stove, one per stack; each carries its recipe |
| Restaurant Stove | `10-HouseOfPancakes.mod` | Cooking Stove (`1944-gamedata.base`) | an 8x8 store no hauler fills (`itemtype limit` BUILDING): only its cook puts ingredients in |
| Serving Table | `11-HouseOfPancakes.mod` | Small Table (`3471-otto.mod`) | an 8x8 store for dishes only |
| Welcome Stand | `12-HouseOfPancakes.mod` | Shop Counter (`3469-otto.mod`) | no storage; its window sets the Serving Menu |

The pieces sit in the RESTAURANT build menu and found a player outpost where they stand, once Culinary Arts is done.

## Research

First research bench projects, paid in Books like the game's own Cooking (`Records/ResearchRecords.cs`, Crafting list):

| Project | Id | Cost | Hours | Needs | Unlocks |
| --- | --- | --- | --- | --- | --- |
| Culinary Arts | `80-HouseOfPancakes.mod` | 3 Books | 5 | | Restaurant Stove, Serving Table, Welcome Stand |
| Mixology | `81-HouseOfPancakes.mod` | 3 Books | 4 | Culinary Arts | serving drinks |

## Cooking grid

An owned Restaurant Stove's panel has a Cooking grid button. Its window (`Kitchen/StoveWindow.cs`):

- Left: the Serving Menu's approved ingredients (every ingredient until some are approved). Drag one onto a cell, or pick a cell and click an ingredient to fill it; the pick then moves to the next empty cell.
- Centre: the 3x3 grid (right click empties a cell), the recipe's name (type a new one, Enter keeps it; empty brings the made one back), its
  worth, nutrition and service quality, Mark as favourite, Set on stove (an empty grid clears the stove) and Clear grid.
- Right: the stove's recipe, favourites and recipes ever ordered. Clicking one loads it; over a grid in progress it asks first.

The stove's recipe is saved per building with the recipe book.

## Cook

The Restaurant Stove offers "Work as: Cook" (task type 5301). A cook works the stove's recipe on repeat (`Cooking/CookPlan.cs`), one errand at a
time:

1. A dish in hand goes to the base's nearest serving table with room.
2. With no recipe on the stove, or no serving table with room, the cook does nothing.
3. Otherwise the cook fetches the first ingredient the stove lacks from the base's nearest store holding it (as many as the recipe still needs)
   and puts it in the stove. It starts only when the stove, its hands and the stores hold the whole recipe between them.
4. Once the stove holds the whole recipe, the cook cooks it for 10 game minutes under a "Cooking" bar, the stove's ingredients are used up and
   the dish goes to a serving table.

The base is the stove's outpost; a stove in no outpost reaches 125 m. Stoves and serving tables are never fetched from.

## Dishes

A dish is a Dish item whose tag (under `house.of.pancakes`) holds its recipe's key. Its charges are the recipe's nutrition, so eating it feeds
what its ingredients would. A trader prices it as the Dish record scaled to the recipe's worth (`PancakesSystem.Price`). Its tooltip shows the
recipe's name from the save's book and its worth. A recipe cooked for the first time enters the book.

## Welcome stand

An owned Welcome Stand's panel has a Serving Menu button. Its window (`Kitchen/WelcomeWindow.cs`) sets the save's one Serving Menu
(`Kitchen/ServingMenu.cs`, saved with the recipe book):

- Top: the opening hours (open all day until changed; hours that pass midnight wrap round).
- Left: every ingredient with how many the stand's base holds, an On/Off switch to approve it for cooking, and a button to show only those in
  the base. The names drag onto the grid.
- Centre: the grid as on the stove, but a right click on an empty cell marks it X (kept empty by the search). Check Recipes lists the best X
  recipes of the approved ingredients (Check Recipes, above), filled cells fixed and X cells left out.
- Right: the found recipes with their service quality; a click loads one into the grid, its switch puts it on the menu.
- Bottom: the menu's dishes (at most 6), each with its ingredients in three rows and a Take off button.

## Value

| What | Rule |
| --- | --- |
| Worth | ingredients' worth x (1 + 2% x cooking hours); cooking takes a flat 10 game minutes. Guests pay the full worth, not a trader's sale price, and the tip is the only markup |
| Nutrition | the ingredients' summed |
| Service quality | +5% per cell used, +20% per different ingredient, +10% for alcohol in a dish that is not a drink |

## Check Recipes

The Welcome stand and the cocktail bar list the best X recipes (at most 5000) of the active ingredients (`RecipeSearch`). A cell marked X is
never used; a cell holding an ingredient keeps it in every recipe. The search walks (cells used, different ingredients) from the highest
service quality down and, within one, mixes the ingredients across all cells first; it stops once it has X that nothing left can beat. The
same inputs always give the same list.

## Design

The owner's rules for the parts still to come:

- Guests come in groups of 2 to 6 during the Welcome stand's open hours, sit at 2, 4 or 6 seat tables, and each orders 10 to 30 seconds after
  sitting (after drinks, when the drinks menu is on), picking at random from the active menu of up to 6 dishes.
- An order shows in a speech bubble, on the guest's and the table's panel, and as a gold line on screen (setting). Guests leave after 4 hours
  unserved; then none come for 3 days.
- A server serves every table within 100 m of the table it was assigned at. Cooks will cook what guests order rather than one recipe on repeat.
- Bill = the food and drink's worth x (1 + service quality): over 2 hours -10%, over 3 hours -30%, no decoration -20%, seated after more than
  1 hour at the stand -20%, the recipe's quality, made within 4 hours +20%, +2% per decoration within 100 m up to +10%. Bathhouse's decorations
  count here and ours count there.
