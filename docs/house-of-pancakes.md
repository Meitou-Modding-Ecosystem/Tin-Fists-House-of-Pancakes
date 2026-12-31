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

Worth is the game's trade value (`ItemValue`, quality 50). Nutrition is what one unit feeds in a dish (`Recipes/CookedNutrition.cs`), from
the merged data's recipes (each item's `ingredients`, an amount over 100 being the units one item takes) and `charges` x `food quality mult`:

- food (`item function` 3) feeds its own (Bread 30, Dried Meat 15);
- Water and alcohol feed nothing;
- anything else feeds the most any recipe of a food makes of one unit of it: the food's nutrition, less what its food inputs feed themselves,
  split evenly over the units of its other inputs, liquids left out, and handed down through an input that is not food to that input's own
  recipe (Bread's 30 to Strawflour, then 3 to each of its 10 Wheatstraw). Raw meat keeps its own when that is more. With the base data Raw
  Meat feeds 15 (Dried Meat), Greenfruit 5.6 (Foodcube less its Bread), Riceweed 2.2 (Gohan), Wheatstraw 3;
- what no recipe cooks into food (Tobacco, Hemp, Hashish) feeds 4, about one crop's worth.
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
rename a kept recipe. In a shared game every clan shares the one book (Multiplayer below).

## Records

Made in the data phase from the merged data (`Records/`), so the mod ships no game content. Saves and other mods name them by
these ids.

| Record | Id | Made from | What it is |
| --- | --- | --- | --- |
| Dish | `1-HouseOfPancakes.mod` | Foodcube (`43959-rebirth.mod`) | food made only by the stove, one per stack; each carries its recipe |
| Dish (casserole, grilled meat, flapjacks, taco) | `2-` to `5-HouseOfPancakes.mod` | Foodcube | the same, one record per dish kind for its icon (Dishes below); not ingredients |
| Restaurant Stove | `10-HouseOfPancakes.mod` | its own model, the Cooking Stove's (`1944-gamedata.base`) cost | a store no hauler fills (`itemtype limit` BUILDING): only its cook puts ingredients in. Its grid holds a dish of nine of the largest ingredient (3 x the widest ingredient's footprint across, 3 x the tallest's down, at least 8: 15x15 in the base game, Wheatstraw and Water being 5x5), and ingredients stack 5 times as high in it (`stackable bonus mult` 5) |
| Serving Table | `11-HouseOfPancakes.mod` | its own model, Small Table's (`3471-otto.mod`) cost | an 8x8 store no hauler fills; only cooks put dishes in. `upgrades to` the next row |
| Serving Table with Heat Lamp | `19-HouseOfPancakes.mod` | its own model, Small Table's cost plus 1 Electrical Components (`42164-gamedata.base`), 1 Iron Plates (`42159-gamedata.base`), 2 Copper Alloy Plates (`42160-gamedata.base`) | the Serving Table's store, a power consumer drawing 5 (`power output` -5); dishes in it stay fresh twice as long while powered (Heat lamps below) |
| Welcome Stand | `12-HouseOfPancakes.mod` | its own model (a menu board), the Shop Counter's (`3469-otto.mod`) cost | no storage; its window sets the Serving Menu |
| Dining Table (2, 4, 6 seats) | `13-`, `14-`, `15-HouseOfPancakes.mod` | 2: its own model, Small Table's (`3471-otto.mod`) cost; Table (`3472-otto.mod`), Round table (`900-gamedata.base`) | the game's `table` function (`14498-gamedata.base`), no storage; guests sit round it |
| Restaurant Stool, Sitting Box, Bench | `16-`, `17-`, `18-HouseOfPancakes.mod` | Stool (`3468-otto.mod`), Sitting Box (`16858-nodes_otto1.mod`), Bench (`3461-otto.mod`), their cost | the game seat's chair; only guests and squad meals sit on it, closed to idle sitters |
| Dining at the restaurant | `90-HouseOfPancakes.mod` | new `AI_TASK`, task type 5303, urgent | the guest goal, added to every race's and the player faction's `AI Goals` |
| A meal at the restaurant | `91-HouseOfPancakes.mod` | new `AI_TASK`, task type 5305, urgent | the squad meal goal, added to the player faction's `AI Goals` |
| houseofpancakes_server_talk | `93-HouseOfPancakes.mod` | new `ANIMATION`, category 0, looped, whole body | the server's talking clip, held as a mod clip (Animations below) |
| House of Pancakes animations | `94-HouseOfPancakes.mod` | new `ANIMATION_FILE` | names the clip files; linked to every race on the human skeletons (Animations below) |
| Restaurant guests | `1002-` to `1306-HouseOfPancakes.mod` | each guest kind's squad template | `1000 + 100 x kind + size`: the leader plus size - 1 of its first member, `dont multiply` |

The pieces sit in the RESTAURANT build menu and found a player outpost where they stand, once Culinary Arts is done.

Own models (`Structures/`, docs/structures.md): `welcome-stand.glb` (block 0, building `900000-`), `restaurant-stove.glb` (block 1,
`900100-`), `dining-table-2.glb` (block 2, `900200-`, turned 90 degrees so its place mats face front and back), `serving-table.glb` (block 3,
`900300-`), `serving-table-heat-lamp.glb` (block 4, `900400-`, the table and its lamp as two parts) and the dishes shown on the tables,
`dish-casserole.glb`, `dish-grilled-meat.glb`, `dish-rice-bowl.glb`, `dish-cactus-jack.glb` and `dish-taco.glb` (blocks 5 to 9, `900500-` to
`900900-`, 0.3 m long, the taco 0.2 m, no collision), imported into the deployed mod and unlocked by nothing on their own. A piece copies its model's building, keeping its stand-in's
`construction` and `build materials`; where the data has no model (tests, tools reading the game alone) it copies the stand-in's look.
The stove on its own model has three of the game's use nodes (`1183-gamedata.base`) 0.88 m in front of its centre, at its left, middle and
right, so anyone using it (its store, a Use order) walks to the nearest one at the front; its cook stands at the middle one.
The Welcome Stand on its own model has one, 0.9 m to the right of its painted front as guests face it and 0.2 m forward, facing out: its
steward's post, where it stands beside the sign looking the way the sign does.

## Research

First research bench projects, paid in Books like the game's own Cooking (`Records/ResearchRecords.cs`, Crafting list):

| Project | Id | Cost | Hours | Needs | Unlocks |
| --- | --- | --- | --- | --- | --- |
| Culinary Arts | `80-HouseOfPancakes.mod` | 3 Books | 5 | | Restaurant Stove, Serving Table, Welcome Stand, the dining tables |
| Mixology | `81-HouseOfPancakes.mod` | 3 Books | 4 | Culinary Arts | serving drinks |
| Heat Lamps | `82-HouseOfPancakes.mod` | 1 Book | 4 | Culinary Arts | Serving Table with Heat Lamp (built, or a Serving Table upgraded) |

## Heat lamps

A Serving Table upgrades in place to a Serving Table with Heat Lamp once Heat Lamps is researched (the game's upgrade: same building, the lamp's
goods owed; dishes in it stay). It draws 5 power. On each check (`Cooking/HeatLamps.cs`) every dish in a finished one gains the game hours since
the last check times the lamp's power share (none while it has no power or is switched off) in the tag `house.of.pancakes.warm`; freshness
counts from the cooking hour plus half those hours, so a dish kept under a powered lamp stays fresh twice as long. Servers and cooks take the
stalest dish first by the same count.

## Cooking grid

An owned Restaurant Stove's panel has a Cooking grid button. Its window (`Kitchen/StoveWindow.cs`):

- Left: the Serving Menu's approved ingredients (every ingredient until some are approved). Drag one onto a cell, or pick a cell and click an ingredient to fill it; the pick then moves to the next empty cell.
- Centre: the 3x3 grid (right click empties a cell), the recipe's name (type a new one, Enter keeps it; empty brings the made one back), its
  worth, nutrition and service quality, Mark as favourite, Add to bill (Remove from bill when the grid's dish is on it) and Clear grid.
- Stove bill (`Cooking/StoveBills.cs`): up to 10 dishes in the order added, each line its number and name (loads it into the grid; over a grid
  in progress it asks first) and - and + around how many to keep ready (0 to 20, a new line 0): how many of the dish its cook keeps ready in the
  base beyond the guests' orders. At 0 the dish is cooked only to order.
- Right: the Serving Menu's dishes, then favourites (and any other dish on the bill). A click adds the dish to the end of the bill, or takes it off
  when it is on it (shown picked); a full bill takes no more. A name too long for its button is cut with "...", the whole name in its tooltip.

The window opens with the bill's first dish in the grid. Each stove's bill is saved per building; a save from before bills gives each stove's one
recipe as its only line, kept ready 0.

## Cook

The Restaurant Stove offers "Work as: Cook" (task type 5301). A cook cooks to order, else down the stove's bill (`Cooking/CookPlan.cs`),
one errand at a time:

1. A dish in hand goes to the base's nearest serving table with room, else back into the stove.
2. The recipe is the oldest guest order that the base's serving tables and stoves hold fewer dishes of than are ordered and whose ingredients
   the base holds; with none, the first line of the stove's bill (Cooking grid) they hold fewer of than its orders plus its keep ready count
   and whose ingredients the base holds, else the first such order, then line, it is short of. Otherwise the cook does nothing. The count is for the whole
   base: two stoves with the same line keep that many between them.
3. When the stove has no room for the dish or the next ingredient, the cook takes the stove's oldest dish to the base's nearest serving table
   with room. With no serving table with room, the cook does nothing.
4. Otherwise the cook fetches the first ingredient the stove lacks from the base's nearest store holding it (as many as the recipe still needs)
   and puts it in the stove. It starts only when the stove, its hands and the stores hold the whole recipe between them.
5. Once the stove holds the whole recipe, the cook spends 10 game minutes under a "Cooking" bar. Time spent cooking earns Cooking
   experience at the normal stove rate (`ExperienceSource.Work`). Fetching ingredients, stocking and moving dishes earn none.
   When cooking finishes, the stove's ingredients are used up and
   the dish goes into the stove. No serving table is needed to cook: serving tables only take dishes when a stove fills up.

The base is the stove's outpost; a stove in no outpost reaches 125 m. Stoves and serving tables are never fetched from.

The stove's panel shows a Cook line under Cooking grid (`Cooks.Status`, worked out on each check): what its cook does (cooking, fetching an
ingredient, taking a dish to a serving table) or why it does nothing (no cook given the job, every order's dish ready and waiting for a server,
no orders and an empty bill, enough of every bill
dish ready or all of them made only to order, a full stove and no serving table with room, short of an ingredient with how many the base's stores hold). "The cook has not started yet" means there is work but the cook is on
something else.

## Dishes

A dish is a Dish item whose tag (under `house.of.pancakes`) holds its recipe's key. Its charges are the recipe's nutrition, so eating it feeds
what its ingredients would. A trader prices it as the Dish record scaled to the recipe's worth (`PancakesSystem.Price`). Its tooltip shows the
recipe's name from the save's book and its worth. A recipe cooked for the first time enters the book.

A save keeps a dish's charges but not its full value, so a load rebuilds that from the Dish record (1), and the engine's food pick
(`FeedSystem.Best`) takes a dish holding more than its full value for no food: its carrier never eats it, and when hungry fetches food that
"Ditch items" puts straight back. `Dishes.Mend` gives every dish carried, bagged, stored or on the ground its recipe's nutrition back as its
full value, on the first check after a load and every 10 checks after (for characters and buildings loaded later).

The dish's record follows its shape, as its look on the table does: a bake is the casserole (`2-`), a salad or skewer the grilled meat (`3-`),
a toast or odd toast the flapjacks (`4-`), a taco or odd taco the taco (`5-`), any other the rice bowl (`1-`, which dishes cooked before the
kinds keep) (`Cooking/DishKinds.cs`). Each record names its own icon, `.\mods\HouseOfPancakes\items\icons\houseofpancakes-dish-<kind>.png`
with `auto icon image` off; the game finds it by file name in its Icons group, which the mod's `items/icons` folder joins. `tools/make-icons.py`
makes the icons from `art/icons/dish-<kind>.png`, fitted into the Foodcube's 3x2 inventory footprint at 50 px a cell. On the ground or in a
hand every kind still shows the Foodcube's model.

## Welcome stand

An owned Welcome Stand's panel has a Serving Menu button. Its window (`Kitchen/WelcomeWindow.cs`) sets the Serving Menu of its owner's
restaurant (`Kitchen/ServingMenu.cs`, one per faction, saved with the guests: Multiplayer below). The window is 1560 by 680 pixels,
narrower or shorter where the screen lacks room (20 pixels kept from its sides and bottom); the right column takes the width gained or lost.

- Top: the opening hours (open all day until changed; hours that pass midnight wrap round), the largest group let in (2 to 6, at first 6) and
  the groups a day (0 to 12, at first 4).
- Left: every ingredient with how many the stand's base holds, an On/Off switch to approve it for cooking, and a button to show only those in
  the base. The names drag onto the grid.
- Centre: the grid as on the stove, but a right click on an empty cell marks it X (kept empty by the search). Check Recipes lists the best X
  recipes of the approved ingredients (Check Recipes, above), filled cells fixed and X cells left out. Right of the grid, Add to menu puts
  the grid's dish on the menu (Remove while it is on). It is off for an empty grid, an ingredient not approved, a full menu or a shape the
  menu already holds (one dish of each shape, Names below), with a short reason under it and the whole in its tooltip. Clear grid, right of
  the grid's bottom row, empties every cell and X.
- Right: the found recipes with their service quality, each name at its bar's left and cut with three dots where too long (its tooltip shows
  the whole); a click loads one into the grid.
- Dish shapes (beside the found recipes' count) opens a help over the window (`Kitchen/ShapeGuide.cs`): every shape of Names below drawn as a
  small grid of starch, food and liquid cells, with its rule and the words its dishes are named with. Tips, beside it, opens a help with the
  menu's rules and every quality number of Bills and Value below (`Kitchen/TipGuide.cs`, read from the rules' own constants).
- Bottom: the menu's dishes (at least 2 for guests to come, at most 6), each with its ingredients in three rows and a Take off button.
- Performance, after the title, opens the Restaurant performance window (Performance below).

## Dining tables

A table seats 2, 4 or 6 (`Guests/Seating.cs`). It works as the game's tables (function 16, BF_TABLE), so a Stool, Old Stool, Sitting Box or
Sitting Pillow near it turns its sitter towards it (engine docs/game/ai-tasks.md "Seat facing"). Its seats go evenly round it from its front, each 4 units past its edge as the game's footprint
measures it (10 units from its centre where there is no measure), the sitter facing the table. A group sits at one table: among the stand
owner's tables within 100 m of the stand that no group holds and that seat it, the one with the fewest seats, then the nearest.

## Guests

Guest groups (`Guests/Dining.cs`) are the kinds Bathhouse sends: drifters, traders, bounty hunters and Shek, whichever are at peace with the
restaurant's owner. Until the reputation milestone every kind may come.

- A group sets out when the restaurant is open, the menu holds at least 2 dishes, a Welcome stand of the restaurant's owner has one of the
  owner's dining tables within 100 m, no pause is on, fewer than *Most guest groups at once* (setting, 2) of that restaurant's are out, and the open hours shared by the stand's groups a day have passed since the last
  (4 a day open all day: one every 6 hours).
- Its size is rolled from 2 up to the menu's largest group and the stand's largest table. It spawns 80 to 150 m away as a held platoon and walks
  to the stand, where its people wait side by side 4 m in front of it.
- The group arrives when the first of it reaches the stand. The steward seats it (below); waiting more than 1 hour first lowers its tip.
- A group still unserved 4 hours after it arrived leaves hungry, and no group comes for 3 days.
- Seated guests sit on the restaurant's seats round their table, one each in place order, through the engine's own sitting
  (`ProductionSystem.SitOn`: they walk there, sit facing the table and play the chair's clip). A table's chairs (`Guests/Chairs.cs`) are the
  table owner's finished Restaurant Stools, Sitting Boxes and Benches within 15 units of its edge (25 from its centre where there is no measure)
  whose nearest table is this one; the game's own seats are left to idle sitters. Each restaurant seat is closed to the public
  (`Chairs.KeepPrivate`), so the game's sitting around (275) never takes it; a guest's sit order does not ask. Inside an open house this holds
  from MeitouClientSandbox PR 275 on (once upstream releases it); an older Meitou goes by the house's flag there. A chair another guest holds, or one the game would not seat it on (taken, shut off), is skipped. A guest with no chair
  sits on the floor at a seat of the table, those more than 6 units from the group's chairs first. One whose chair is lost on the way
  (someone sat there first, it was torn down), or that is sent to it 3 times without sitting, sits on
  the floor instead. The chair is saved; after a load the guest is seated on it again.
- A guest's status box says what it waits for and the hours before its group leaves. The stand's
  panel shows how many wait to be seated and any pause; a table's shows the group seated there.
- Debug row "send guests (kind)" sends a group to the host's restaurant now, whatever the hours and pacing.
- A group leaves once every guest has paid. One leaving hungry (above) still pays for the dishes eaten; a group where nobody is left unserved
  never leaves hungry.

## Steward

The Welcome Stand offers "Work as: Seat Guests" (task type 5302, `Guests/Stewards.cs`), a permanent job. The steward stands at its post beside
the stand's painted front, facing out (above). When a group waits and a table fits it, a steward standing at its post seats it: the steward walks to the table and back,
and the guests walk to their seats. Without a steward on duty a group waits until it leaves.

The job runs only while a group waits that a table fits, or while the steward walks a group to its table, so one person can seat guests and
serve tables in the job list's order. With no work in any of its jobs, a player's character holding Seat Guests (jobs switch on) stands at its
stand's post, facing out: the goal "Keeping the restaurant's post" (task type 5306, AI_TASK 92-, TP_FLUFF, in the player faction's AI Goals,
`Guests/StewardPosts.cs`), which the chooser weighs only after every job and more pressing goal, just before idling.

## Server

Every dining table offers "Work as: Serve Tables" (task type 5304, `Guests/Servers.cs`), a permanent job serving every table within 100 m of the
one it was given at. A free server picks, in this order, an errand no other server holds:

1. A dish it carries, to the guest who ordered it.
2. The bill, to a group whose guests have all eaten.
3. Orders, from a seated group (the longest seated first). Once the server has stood there 5 seconds, each guest who has sat for its rolled
   10 to 30 seconds orders; when all have, the server walks to the base's nearest Restaurant Stove and calls the orders ("Order in! 2 ...").
4. An ordered dish waiting on the base's serving tables or stoves, fetched into its hands (the oldest order first): serving tables before
   stoves, the oldest dish first.

Once there, a server faces the table (the stove when calling orders) and talks (Animations below): while it takes orders, and for one play
of the clip (5.2 seconds) after calling the orders, bringing a dish or bringing the bill, before its next errand.

The job runs only while there is such an errand. With nothing to do, a server whose job list holds only Serve Tables stands in front of its
table (`Guests/Posts.cs`); one with other jobs gets on with them and comes back when a table needs it.

## Service

- A guest orders a dish picked at random from the Serving Menu, among those nobody in its group has ordered while there are any, says it in a speech bubble and, with *Show orders on screen* (setting, on), the
  order shows as a notice. The stove's window lists recipes ordered.
- The guest's status box says what it waits for (a table, a server, the dish, the bill); the table's panel lists each order with its hours.
- A guest served the dish it ordered eats for 10 to 30 seconds, then waits for the bill. A dish cooked within 4 game hours of reaching the table
  is fresh (each dish keeps its cooking hour in the tag `house.of.pancakes.cooked`); hours under a heat lamp count half (Heat lamps).
- At the bill every guest who ate pays (below) and the group leaves.

## Squad meals

An owned dining table's panel has an Eat here button (`Guests/Meals.cs`). The presser's selected living people of the table's owner who are not
at a meal already sit down there, as many as the table seats, while no guest group holds it:

- Each needs a dish: the first it carries, else one in the base's serving tables, then its stoves, beyond the number guests have ordered of that recipe. One without
  is left out and the player is told.
- They take the table's chairs no guest or diner holds, as guests do (Guests above), the rest floor seats clear of them. Guests are not seated
  at a table a meal holds, nor given its chairs.
- The meal goal (task type 5305) runs from the walk to the last bite, so other mods can read a meal by its row (`cold.Running.Row`).
- Seated, each eats for 10 to 30 seconds: the dish is used up and feeds its charges (a hundredth of a hunger point each) up to a full stomach.
  Then it gets up. No bill. With no dish left by then it gets up hungry and the player is told.
- An order of the player's, a fight or anything else that takes a diner ends its meal. The table's panel shows how many eat there. Diners are
  saved.

## Dishes on the table

While a guest eats its order, or a squad diner its meal (the dish it carries, else the first spare one), the dish stands on the table in front
of it (`Guests/Plates.cs`): on the line from the table's centre to the eater, its centre 0.25 m in from the table's edge as the game's
footprint gives it, on the table's top (2 top 0.89 m, 4 top 1.0 m, 6 top 0.76 m above the table's base), the model's front (+Z) toward the
eater. The look follows the dish's shape: a bake the casserole, a salad or skewer the grilled meat, a toast or odd toast the cactus jack
flapjacks, a taco or odd taco the taco, any other the rice bowl. The simulation
works the plates out at each check (every 30 ticks) and the mod's frame draws each look building (`ModMeshes.DrawBuilding`, manifest
`apiVersion` 4) while the shown world's tick is within 4 checks of them. Nothing is saved: after a load the plates come back at the next check.

## Bills

A guest pays its dish's worth x (1 + (the recipe's service quality + the service's) / 100), never below 0 (`Guests/Bills.cs`). From a group's
first order until it pays, a label over its table (`Guests/BillLabels.cs`, 1.5 m over the table's centre, in the game's floater font and
price yellow) shows "Bill c.N": the orders' full worth (100%, before the recipes' quality and the service). When the group pays, the sum floats
up from the same point as the game's price floater over a shop's buyer (`Floater.Price`). The service's:

| What | Percent |
| --- | --- |
| Served over 2 game hours after ordering | -10 |
| Served over 3 game hours after ordering | -30 (instead) |
| No decoration within 100 m of the table | -20 |
| Each decoration within 100 m | +2, at most +10 |
| Seated more than 1 hour after reaching the stand | -20 |
| Fresh | +16 |
| Each dish on the Serving Menu after the first | +4 |
| A dish a guest placed earlier in the group already ordered | -15 |

Decorations (`Guests/Decorations.cs`) are Bathhouse's (every piece of its build menu whose text starts "Decoration:"), counted by record id when
it loads, and every building unlocked by a research project named "Interior Decorating Items and Houseplants" (any case) in the loaded data:
Universal Wasteland Expansion's 70 potted houseplants. The list is read when the mod loads, so nothing counts without UWE. Bathhouse counts
the same research's unlocks.

## Performance

Each restaurant keeps a history (`Guests/History.cs`, saved with it): for each of the last 30 game days (a game day is 24 game hours), the
groups that paid and left, the groups that left hungry, the meals paid for, the cats they brought (a resident's as much as its purse held) and
the sum of the meals' satisfaction. A meal's satisfaction is its recipe's quality plus its service's, the percent its tip adds (Bills above).
Older days are dropped.

The Serving Menu's Performance button opens the Restaurant performance window (`Kitchen/PerformanceWindow.cs`, 900 by 640 pixels, less on a
smaller screen), which shows the viewer's own restaurant. Its History tab, the only tab so far:

- The last 30 days' totals: cats, meals, groups served, groups left hungry and the average satisfaction.
- A row a day, newest first, from today back 30 days (not before the world's first day): the day ("Today", "Yesterday", else "Day N" with
  the first day 1), groups, left hungry, meals, income, the average satisfaction as a signed whole percent ("none" without meals) and a bar
  of the income against the best of the 30 days.

## Value

| What | Rule |
| --- | --- |
| Worth | ingredients' worth x (1 + 2% x cooking hours); cooking takes a flat 10 game minutes. Guests pay the full worth, not a trader's sale price, and the tip is the only markup |
| Nutrition | the ingredients' summed (above) |
| Service quality | +4% per cell used, +16% per different ingredient, +10% for alcohol in a dish that is not a drink |

## Check Recipes

The Welcome stand and the cocktail bar list the best X recipes (at most 5000) of the active ingredients (`RecipeSearch`). A cell marked X is
never used; a cell holding an ingredient keeps it in every recipe. The search walks (cells used, different ingredients) from the highest
service quality down and, within one, mixes the ingredients across all cells first; it stops once it has X that nothing left can beat. The
same inputs always give the same list.

## Fiefdom

`Guests/FiefdomDraw`. With [Fiefdom](https://github.com/teppuM/meitou-fiefdom) (0.8.1) loaded, a player town with a built Welcome stand (its own
town, or its parent building's) gains Fiefdom visitor draw equal to two staffed single-category shop counters, 2 × 1.25 = 2.5, however many
stands it has. Fiefdom sends a group every `VisitorHours / (1 + 0.35 × draw)` hours (at least 3), up to `1 + floor(draw / 2)` groups at once
(at most 4), and fills each visitor's purse by draw. A Harmony postfix on Fiefdom's `FiefdomSystem.VisitorDrawOf`, found by name in
`Initialize`, so the mod never references Fiefdom; without it nothing is patched, and a Fiefdom without that method only gets a log line.
Fiefdom's town window still lists only its own shops and inn in the visitors line.

`Guests/FiefdomSeats`. Fiefdom (0.9.8) seats a visiting group on any free seat in a public building of its town (`FiefdomSystem.PublicSeats`,
goal row 7314 "Sitting in town"), asking only the building's flag, so the restaurant's seats drew them. A Harmony postfix on `PublicSeats`, found
by name like the draw, drops every seat closed to the public itself (`BuildSite.Public`), and each check stands up anyone Fiefdom sat on one.

`Guests/Residents`. Fiefdom's residents dine in place of outside groups, never on top of them. A resident is a player character whose squad
Fiefdom tags `home:` with its own purse (the player's own squads never come). Once an outside group has set out that game day, every other
group due goes to residents while any are free: of the stand owner's faction, off work (no job), up, within 3000 units of the stand, not
already a guest or at a squad
meal, and with the dearest menu dish's full worth in the household's purse. The group's size is rolled as for an outside group and filled from
the largest household first. Residents become guests at once and walk to the stand from where they are; seating, orders and bills are a
guest's. Each pays its full bill, tip included, from the household's purse, as much as it holds. When no resident is free the outside group
comes instead. The day of the last outside group and whose turn is next are saved.

## Animations

`items/animations/houseofpancakes_male.skeleton` / `houseofpancakes_female.skeleton` hold the mod's clips on male_skeleton / female_skeleton
bones: Kenshi Animations' `kr_stand_and_chat` (Meshy's Stand_and_Chat, 5.17 s) copied as `houseofpancakes_server_talk` by
`python3 -I tools/copy-clips.py <kenshiraces_anims_<gender>.skeleton> <out> kr_stand_and_chat=houseofpancakes_server_talk`, so the mod needs
no Kenshi Animations. The data phase adds an ANIMATION_FILE (`94-`) naming them and links it to every race on the human skeletons
(`AnimationRecords.OnHumanSkeleton`: a `male mesh` under `data/character/meshes/` but the Hive Queen's, or a fitted body in any mod's
`items/races/`), and an ANIMATION record per clip (`93-`, category 0 with no idle flag or move speed, so no idle or walk picks it). A server
holds the clip through `CharacterCold.ModClip`, set at each step it talks and cleared when it stops. Only races loaded before the mod get the
clips: it goes below Kenshi Races and its race packs in the mod list, or their servers talk standing still.

## Multiplayer

In a shared game every clan runs a restaurant of its own, as Bathhouse does (`Guests/Restaurant.cs`, `Played.cs`):

- Per faction: the Serving Menu (ingredients, dishes, opening hours, largest group, groups a day), the history (Performance above) and the
  pacing (next group, pause after a group left hungry, the residents' turn). Each group is sent to a Welcome stand of the restaurant's owner, seated at the owner's tables and
  chairs, served by the owner's people, and pays the owner; its notices go to the owner only. Cooks make only the orders of their stove
  owner's guests, servers serve only their table owner's.
- Shared: the recipe book (names come from the save's seed, so a grid has one name for everyone; a player's own name and the favourite star
  are shared too) and the stoves' bills (each kept by its stove, so only its owner changes it).
- Save version 9 keeps a restaurant per faction and each group's owner; 10 adds each restaurant's history. An older save's one restaurant and its groups go to the host's faction
  at the first step.
- Commands (`Network/Commands.cs`): every button sends a registered command with a codec and a server check. Bills, Eat here and the pieces'
  jobs need a piece of the sender's faction; Eat here sits down the sender's selection, read on the server. The Serving Menu's buttons change
  the sender's own restaurant; the recipe book's take any player; the debug row only the host.
- The pieces' right-click jobs (Work as: Cook, Seat Guests, Serve Tables) send the mod's own command (`Network/OfferedJobs.cs`), as the game's
  order naming a mod's job type is refused from a joined player until MeitouClient fork PR 285 is released.
- View (`Network/KitchenViewCodec.cs`, snapshot extra `view`): the kitchen's view is sent with each snapshot (`Network/ViewSource.cs`) and every
  window, panel, bar, label and plate reads it (`KitchenFeed`), never the mod's system, which does not run on a joined player's game. Each
  viewer's windows show its own faction's Serving Menu.
- Needs Meitou 0.28.0 (`apiVersion` 9): the first release with `RegisterCommand`, `RegisterSnapshotExtra` and `WorldSnapshot.Viewer`.

## Design

The owner's rules for the parts still to come:

- Drinks are ordered first when the drinks menu is on, and billed like food.
- The restaurant's own decorations count here and in Bathhouse's soak quality.

## What's new

Once a world runs, when the mod is newer than the version the player last saw, the shared What's new window (GutenStructure
docs/whats-new.md) lists each release since from `HouseOfPancakes/changes.json` (newest first). Its X, Esc or a click outside it closes it and keeps
the version in the hidden setting `SeenVersion`. Each player-facing version bump adds an entry at the top.
