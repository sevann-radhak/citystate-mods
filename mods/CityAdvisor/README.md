# City Advisor

A read-only advisor for Citystate Metropolis. It shows public services, explains problems, and proposes where to build next. It never changes the city.

**Version:** 2.7.1 · **Languages:** 14 · **Tests:** 2727 (+38 local contract tests) · **License:** MIT

## Changes in 2.7.1

- **Fixed for game update 2.1: the breakdown of home wealth is back.** The game changed how it divides the residents of rich homes between middle and high income: from a wealth of 90 they all count as high income (before, from 100). City Advisor saw the difference and hid the wealth breakdown of every home and the advice that depends on it. It now uses the new numbers. The wealth of a home itself did not change.
- **Tested with (all optional):** City Challenges 1.8.0, City Transit 2.4.0, Fire Department 1.9.1 and Save Guard 1.2.0.

## Changes in 2.7.0

- **City achievements.** With [City Challenges](https://steamcommunity.com/sharedfiles/filedetails/?id=3863325003), the City tab has a card with your highest mayor level, your medals, your city path and its money a month, and your monuments and landmarks. It has at most 5 lines. A click on a landmark moves the camera there; the same works for a monument when its mod gives the place. Without City Challenges, there is no card.
- **Newspaper.** The news of my other mods, such as medals and fires, have their own part, "Achievements and fires", with at most 4 lines. The city keeps its six lines. The numbers of the year can include figures of other mods. News that repeats one of the city's own news is left out when its mod marks it.
- **Private schools on the map.** Each private school has an icon with a lilac ring, for primary or secondary. It is faint while the school is not built. The mouse over it shows its pupils and places. They are information: they add no problems. F6 hides them with the other icons.
- **Land tax.** The City tab shows what one step of 0.1 gives a month, and says that a rate above 0.5 works like a higher tax. With a deficit, the advice can propose to raise it as a second option. With spare cash and a high rate, a card proposes to lower it, with the cost.
- **Money of other mods.** When your other mods pay for a deficit, the card says so and gives no date for the end of your money.
- **Changed and fixed.**
  - The parking advice was the wrong way round: cars must park on the road, not on the sidewalk. It also says how to draw parking on a building with the game's own buttons, except on one-floor houses.
  - The advice about high-income homes is corrected: the wealth above 70 can come from any home, not only from middle-income homes. Demand, enough land value and room for the building are also necessary.
  - The alerts of ferry and cable car lines now propose a fix that also works for lines with three or more stops.
  - The advice for businesses counts the land tax with the other taxes.
  - "Where to zone" gives its places also in a big city that grows. Before, each new reading of the city could start the search again.
  - The parks list stays in Nature. Before, it could stay open in another service.
  - The health plan of a star shows its numbers.
  - The advice for a slow bus line names the corridor card only when that card is there.
  - The newspaper does not announce a ferry or cable car line as new when only its stops changed.
  - The home dots of the nature and health maps change colour at once.
- **Tutorials.** What's new: one 2.7.0 card, "Achievements and schools". A player from 2.6.0 sees only this card. A player from 2.5.1 also sees the zones card, and a player from 2.5.0 or an older version also sees the ferry card. It takes at most 15 s from any older version. The welcome tour does not change and stays within 30 s.
- **Tested with (all optional):** City Challenges 1.7.0, City Transit 2.3.0, Fire Department 1.9.0 and Save Guard 1.1.0.

### For mod authors: the status of your city and the figures of a year

**Status.** Put a function under your mod ID in the dictionary `AppDomain.CurrentDomain.GetData("citystate.status.v1")`, of the type `IDictionary<string, Func<IList<IDictionary<string, object>>>>`. If it is null, make it and store it with `SetData`. Each row has:

- `id`, `kind` and `name` (string): necessary. A row without one of them is ignored. The card needs one row of the kind `mod`: its name is the title. The other kinds of the card are `level`, `medal`, `path`, `monument` and `landmark`.
- `level` (int), `state` (string: `building` or `done`), `progress` (0 to 1), `month` (int, `World.totalMonths`), `benefit` (string) and `money` (a month): optional.
- `total` (number): in the `mod` row, all the money your mod gives in a month. City Advisor uses it to know if a deficit is covered.
- `x` and `z` (number): the place, always together. `y` is optional.

City Advisor reads at most 100 rows of each mod.

**Figures of a year.** The same pattern under `"citystate.year.v1"`, of the type `IDictionary<string, Func<int, int, IList<IDictionary<string, object>>>>`, with the first and the last month. Each figure has `id`, `name`, `value`, `unit` (`count` or `money`) and `good` (`"up"` or `true` when more is better). At most 4 figures of each mod. A value of 0 is not printed.

**News.** The events of `citystate.events.v1` can also have `kind` (string) and `same` (string: `star`, `residents`, `debt` or `line`). With `same`, City Advisor leaves out your news when its own newspaper already tells that topic.

**Land tax.** `Estate.TaxRateWithLand()` gives the tax rate of a business sector with the land tax included.

## Changes in 2.6.0

- **Where to zone.** In the City tab, each demand class has a "Show where" button. It marks up to 5 places on the map, numbered 1 to 5, and the panel gives the reasons for and against each one: the land value, the trip to work, the air and the quiet, the security, the schools and the hospital nearby, the free land beside the street, and the traffic. A street is proposed only when its side has zoning points. The first place has the fewest reasons against. The list is read in the background, one street per frame.
- **Your parks in one list.** The Nature card has a Parks list with the score of each park, from the lowest to the highest. Each park says what to add, and how many points it gives. A score is the game's own, from 0 to 100, and the list works with the visits of today. Trees and water also give nature, so they are counted.
- **Where a park is missing.** The map shows an orange "+" at the place that reaches the most homes with little nature and no park within 250 m. A park building counts from its edge, not from its centre.
- **Park numbers.** Each park has a number, its place in the game's list. A new park keeps the numbers of the others.
- **Map.** Zone numbers and park pins are drawn with their own colours. F6 shows or hides them, and they are saved with the options.
- **Changed and fixed.**
  - Unemployment shows "no data yet" right after you load a city, not 0.
  - The advice waits until the city is ready.
  - The name of a new ferry or cable car line, or of one of its stops, shows in the panel sooner.
  - A change made while the game is paused shows in the panel.
  - The text of a bus line with no riders no longer says when people choose the bus.
- **Tutorials.** What's new: one 2.6.0 card, "Zones and parks", with a picture of the card. A player from 2.5.1 sees only this card. A player from 2.5.0 also sees the ferry card, and a player from 2.4.0 or an older version also sees the paper of 2.5.0. It takes at most 15 s from any older version. The welcome tour names the zones in its fourth step and stays within 30 s.
- **Tested with (all optional):** City Transit 2.3.0, City Challenges 1.7.0, Fire Department 1.8.0 and Save Guard 1.1.0.

### For mod authors: parks and buildings

- `ParkFacts` and `ParkSnapshot` hold the park: its score, its place in `Parks._.parks` and, for a park building, its centre and its radius. The radius is the distance from the centre to the farthest corner of the lot (`LotData.bezierPoints`). Without corners, the centre is used.
- Park numbers follow the game's list order: the number of a park is its index in `Parks._.parks` plus 1.
- Park scores are computed again when a path changes. Do not keep a reference to an old score.
- The land value is read from `LotData.areaSample.r` (from 0 to 1), with `realtime.landValue` as the fallback when the game does not give the sample.

## Changes in 2.5.1

- **Cable cars.** With [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912), the Transport list has a group "Cable cars": cabins, places, stations, interval, riders, and the money of each line. Choose a line to see its stations. A click on a station moves the camera there, and the line stays chosen. An alert tells when a line has no riders for 6 months. City Transit 2.1.1 or later is necessary: older versions do not share their cable cars.
- **Other lines.** A line of a kind that this version does not know is listed with neutral words. It gives no advice.
- **Reasons and stops.** A line shows the reason its mod gives, when the mod sends one. The stop list shows the closed stops and the people who wait at each stop, when the mod gives them. It also shows the stops with no street: today City Transit tells it for the piers.
- **The map.** Cable cars have their own two choices: the lines and the stations. The cable route is drawn at the height of the cable, from tower to tower, and the stations are visible over their roofs. Two stops of two lines at the same place are listed together under the mouse.
- **Home story.** The story names the trip: by ferry, by cable car, or by ferry or cable car.
- **Newspaper.** A new cable car line, and a new line of another kind, are news. A line that was already in your city is not news again, also after an update of City Transit.
- **Tutorials.** What's new: one 2.5.1 card, "Ferries and cable cars". A player from 2.3.0 or 2.4.0 also sees the paper of 2.5.0, and a player from an older version also sees the bus guide card. The card shows a picture of the game. It takes at most 15 s from any older version.
- **Tested with (all optional):** City Transit 2.1.1, City Challenges 1.6.0, Fire Department 1.8.0 and Save Guard 1.1.0.

## Changes in 2.5.0

- **The newspaper of your city.** At the end of each game year the mod writes an edition: the headline, what happened in the year, the best, the concerns, and the year in numbers.
- **What happened.** Stars, birthdays of the city (10, 25, 50, 75, 100 and every 50 years), round numbers of residents, new, expanded and closed service buildings, new bus and ferry lines, a debt that is paid, a balance that is positive again, bankruptcy, and the best score of all the history of the city.
- **Only real data.** The scores and the stars come from the monthly statistics that the game keeps in the save. Residents, money and the other events come from the monthly record of the mod. The newspaper never guesses a cause.
- **It never opens by itself.** A small mark on the icon and a line in the City tab tell you. Both go away when you read it, or after six months of the game. The option "Yearly newspaper" turns it off.
- **Old saves.** The edition of the last full year is ready on the first day. It has the parts that have data.
- **Your save.** The last 10 editions stay with the city, as numbers, so they follow the language. The version of the history file does not change: City Advisor 2.4.0 still opens it.
- **For mod authors.** A shared list for your events, below.
- **Tested with (all optional):** Fire Department 1.7.2, City Challenges 1.4.0, City Transit 1.1.0 and Save Guard 1.1.0.
- **Tutorials.** What's new: one 2.5.0 card. A player from 2.3.0 also sees the ferry card, and a player from an older version also sees the bus guide card. It takes at most 15 s from any older version. The welcome tour does not change. (In 2.5.1 the ferry card is replaced by the card "Ferries and cable cars".)

### For mod authors: your events in the newspaper

Put a function under your mod ID in the dictionary `AppDomain.CurrentDomain.GetData("citystate.events.v1")`, of the type `IDictionary<string, Func<int, int, IList<IDictionary<string, object>>>>`. If it is null, make it and store it with `SetData`. City Advisor calls the function one time for each edition, with the first and the last month (`World.totalMonths`). Each event has:

- `month` (int).
- `text` (string): one sentence in the language of the player, at most 120 letters, without tags.
- `weight` (int, 1 to 3): 3 can be the headline.

City Advisor takes at most 12 events of each mod in a year.

## Changes in 2.4.0

- **Ferry lines.** With [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912), the Transport list shows each ferry line below the buses: riders, boats, piers, people who wait, cost and balance. A click shows the line on the map. Without a ferry mod, nothing about ferries shows.
- **On the map.** The routes and the piers, with F6 and the same filter as the buses. Two options hide them.
- **Ferry alerts.** No way on the water, a pier with no street, and a line with no riders for 6 months.
- **Home story.** The story says when the trip to work is by ferry.
- **Fix.** A bus line whose route has a missing street stays on the map and in the list. Before, it could disappear after three scans. It gives no speed advice until its route is complete.
- **Alerts for other mods.** An official signal with the number of alerts, below.
- **Tested with:** Fire Department 1.7.2, City Challenges 1.4.0, City Transit 1.0.0 and Save Guard 1.1.0 (all optional).
- **Tutorials.** What's new: one 2.4.0 card, at most 15 s from any older version. The welcome tour does not change.

### For mod authors: the alerts of City Advisor

`AppDomain.CurrentDomain.GetData("citystate.advisor.alerts.v1")` gives a `Func<IDictionary<string, object>>`. Call it on the main thread. It never throws. The fields:

- `ready` (bool): true after the first analysis of the city.
- `total`, `city`, `services`, `critical` (int): the problems now. `total` is the number on the icon.
- `raised` (int): new alerts since the game started. It only goes up, so compare it with your last value.

It is null without City Advisor. If your mod loads first, read it again later.

### For mod authors: your ferry lines in City Advisor

Put a function under your mod ID in the dictionary `AppDomain.CurrentDomain.GetData("citystate.transit.v1")`, of the type `IDictionary<string, Func<IList<IDictionary<string, object>>>>`. If it is null, make it and store it with `SetData`. City Advisor calls it at each analysis, on the main thread. Leave out a number that you do not know: it never shows as 0. Each line has:

- Needed: `id` (int), `stops`, and the kind: `kind` ("ferry" or "cablecar"; any other text is an other line). Without `kind`, `mode` gives it ("ferry" or "cablecar"). A line with neither is left out. Each stop needs `id`, `x`, `y`, `z`.
- `number` (int), `name` (at most 40 letters), `state` ("running", "paused" or "noRoute"), `closing` (bool), `route` (float array: x, y, z of each point) and `r`, `g`, `b` (0 to 1).
- `styleName` (text, shown as it is) and `reasonText` (text, at most 120 letters, shown when the line does not run). Do not send a style id for the name: it is not shown.
- `riders`, `vehicles`, `capacity`, `waiting`, `onBoard` (int), `cost`, `income` (one game month), `free` (bool), `intervalSeconds`, `lengthMeters`. `vehicles` counts boats or cabins and `capacity` counts places; they are not multiplied.
- For a stop: `name`, `connected` (bool: a street reaches it), `open` (bool) and `waiting` (int: people at this stop now).

The dictionary `citystate.transit.household.v2` (`IDictionary<string, Func<int, string>>`) tells the kind of a trip: "ferry", "cablecar", another text for an other line, or null for no answer. The number is the `workPathIndex` of the household. Without a v2 answer, the dictionary `citystate.transit.household.v1` (`IDictionary<string, Func<int, bool>>`) tells if a trip is by a line of your mod.

## Changes in 2.3.0

- **A guide that stays on the map.** Choose a bus lane or detour card, then open the game's tool. The steps, the line and its number stay in view. The guide moves to the next step when the lanes are connected and when the stop is moved.
- **The exact lanes.** Pins 1 and 2 mark the two lanes to connect. They never take a click.
- **Open the lane editor.** A button on the card presses the game's own button. The mod still changes nothing in the city.
- **No impossible steps.** The mod uses the same rules as the game's lane editor. At a roundabout, a highway junction or a joint without its own surface, the card gives another way.
- **Bus lanes in one direction.** The mod looks only at the bus lane that goes the way of the line.
- **Detours.** The stops have the numbers of their order on the line. The game adds a stop only on the streets of the line, so the steps say: add it there, then drag it.
- **Chosen line.** The line of a card is drawn also when the lines layer is off.
- **Tested with (all optional):** Fire Department 1.6.0 and City Challenges 1.2.0.
- **Tutorials.** What's new: one 2.3.0 card. A player from 2.2.0 also sees the 2.2.1 card. It takes at most 15 s from any older version. The welcome tour does not change.

## Changes in 2.2.1

Published on Steam together with 2.3.0.

- **Service areas follow the ground.** The 400 m areas take the height of the terrain, so a slope no longer cuts them or makes them blink, with the camera moving or still. The heights are read once and kept. They are read again in a new city and each time a game tool or menu closes, because a tool can move earth.
- **Preview area of a plan.** The area of a planned building stays on the map when the camera moves. It used to disappear when the rings were off.
- **The wheel zooms over the map icons.** The icon keeps the click, so the building behind it is not selected; the zoom is the game's own, with its speed and limits.
- **A right click closes the window.** Each right click clears one thing: the plan, the vehicle card, the selection, and then the City Advisor window. A right click on a card, on the game's interface or on another mod's window does nothing. Dragging the camera closes nothing.
- **No false update notice.** The notice "City Advisor needs an update for this game version" could appear with the game paused or slow after a load, and it switched off some advice. The game writes its numbers once per pass, so the checks now count each pass once. A real change in the game still shows the notice.
- **Tutorials.** What's new: one small 2.2.1 card about the mouse, for players from 2.2.0.

## Changes in 2.2.0

- **The story of a household.** The home card has two views: Wealth and Story. Story tells where the household works, how it travels and the minutes of the trip, the schools of its building, and what holds it back or what comes next. The blocker is the same one that the Wealth view shows, except when the household has no job.
- **Now.** One line says what the household does at this moment, with the game's own text.
- **Every household.** The card starts with the household chosen in the game's list. Two arrows go to the previous and the next one.
- **See workplace, See school.** The camera goes there. The card stays on the home.
- **Only real data.** The game does not know the children, the ages or the past of a household, so the story does not mention them. If a game update changes the data, the Story view switches off and the Wealth view stays.
- **Tutorials.** What's new: one 2.2.0 card, at most 15 s from any older version. The last step of the welcome tour names the story and the tour stays within 30 s.

## Changes in 2.1.0

- **Bus money.** Each bus line shows its tickets, its cost and its balance. When you make a line free in the game, a card in the City tab shows its riders and its balance before and after, at 3 and at 12 months.
- **Private schools.** Education shows the private schools with their pupils and free places, and the share of pupils who choose them. When a public school is full, its card also says how many of its pupils a private school could take. It is information, never the first step.
- **12-month charts.** The City tab has charts of the last 12 months: residents, money, taxes, costs and quality of life.
- **Tutorials.** What's new: three 2.1.0 cards, at most 15 s from any older version. The welcome tour names the charts in its City tab step and stays within 30 s.

## Coming next

- **In development: why a school has a poor social mix,** and how many homes must change to improve it.
- **Planned: the way to your first high-income home,** step by step.
- **Planned: the first steps of a new city.**

Plans can change. Tell me in the Steam comments what you want to see next!

## Changes in 2.0.0

The mod has a new look. The advice and the calculations do not change.

- **New look.** All the windows have the copper and glass style of the game, in dark and in light. A new player starts in dark. If you already use City Advisor, your theme does not change: pick the other one in the gear or with the moon or sun button. "Reset all" now goes back to dark.
- **Building icons.** Each type of building has its own icon and colour on the map and in the panel. The arc around the icon shows how full the building is, and its colour shows the state.
- **Do this first.** The most important problem is at the top of the panel, with its cause and its buttons. The other problems are in a short list below. Click one to see the details.
- **City tab.** The alerts, the next star and the finances have a new order. The arc shows how near the next star is.
- **Home, business and vehicle cards.** The home card shows its wealth with an arc and each part with a bar. A part without data has no bar.
- **Options.** One row for each option, with switches. Click the number of the text size or of the ring strength to set it back to its default.
- **Simple map icons.** For a slow computer: set `"simpleMarkers": true` in `settings.json`. The icons then have a full ring without the arc, and fewer names.
- **Fix.** After you change the language, the names of the buildings change at once, also when the game is paused.
- **Fix.** The long lines of a plan, such as the payment with a loan, continue on a second line. Before, their letters were very small.
- **Tutorials.** What's new: three 2.0.0 cards, at most 15 s from any older version. The welcome tour has a new step, "Do this first", and stays within 30 s.

## Changes in 1.9.0

- **Folding home card.** The "–" on the title folds the home card to a small button with the icon. Open it again with that button. "See its class" hides only that building.
- **Toolbar button.** City Advisor is on the game's toolbar all the time, next to the floating icon.
- **Key U fix.** U hides City Advisor also when a menu is already open.
- **Land tax row.** The city's finance table shows "Land tax": the game's money per lot tile (0.50 by default) and the monthly income.
- **Tutorials.** What's new: three 1.9.0 cards (fold, toolbar, key U), at most 15 s from any older version. The welcome tour does not change.

## Changes in 1.8.1

- **Shared key warning.** If another mod uses the same key as City Advisor, a window tells you when the city opens. It shows once for each set of shared keys. City Advisor only sees the keys that a mod registers in the game.
- **Vehicle card.** It stays above the game's bottom bar and beside the open windows. Map icons of other mods no longer cover it.
- **Land value.** A lot that only loses value shows one line, in City Advisor's language.
- **Fix.** A key that is not set no longer counts as a shared key.
- **Tutorials.** What's new: one short 1.8.1 card, at most 15 s from any older version. The welcome tour does not change.

## Changes in 1.8.0

City Advisor reads the fire trucks and the burned lots that another mod publishes, such as Fire Department 1.3.2. It does not look for any mod by name. Without such a mod, these parts stay off.

- **Fire trucks.** The Security filter and the map show each truck: state, destination and route. You can follow a truck, also when it takes another fire on the way back.
- **Trucks per station.** The station says how many trucks it has and how many are out.
- **Burned and damaged lots.** The lot card says if the building burns, is under repair or left an empty lot, with the months left and the land value lost. An empty lot after a fire does not count as free land.
- **Slow lines.** A line must be slow for 3 minutes of game time before its card shows, so a short fire makes no card. A line that is already slow when the city loads shows at once.
- **Camera.** While you follow a vehicle, a click on a fire icon or on another button that moves the camera ends the follow.
- **Fire stations with few buildings.** The card says "many free places", not "wasted money". No text asks you to lower the budget of a fire station or to close it.
- **Coverage.** A fire station explains why the map of a fire mod can be different: City Advisor counts buildings and distance.
- **Tutorials.** What's new: one 1.8.0 card, at most 15 s from any older version. The welcome tour does not change.

## Changes in 1.7.2

Released together with 1.8.0.

- **Fire Department 1.2.** A burned lot stays empty for a while. The game does not queue it in the usual way. When every step of the list is met and another mod keeps the lot out of the queue, the card says so and names the mod, instead of saying the list is wrong.
- **Land value.** When another mod also lowers the land value, the land cards add a note with its name. No name known, no note.
- **Fire stations.** No budget card for a fire station: a lower budget lowers its service quality, so the card would be wrong. The fire texts for expenses and oversupply now say what to do for a station.

## Changes in 1.7.1

- **Fire stations are not police.** If a mod adds fire stations, City Advisor knows them by the game's own service type. It does not look for any mod. Without fire stations, nothing changes.
  - The Security card shows two shares: the shield for the police, the flame for the fire stations.
  - Fire stations have their own icon and colour in the list, on the map and on the plan pin.
  - Their problems have their own card. It counts buildings, not users, and says nothing about crime.
  - Their cost is compared only with other fire stations.
- **Fixes.** A full fire station no longer hides the low security alert. The cost of a higher police budget now includes the fire stations, because the game has one budget for both.
- **Tutorials.** What's new: one 1.7.1 card. A player from 1.6.0 also sees the two 1.7.0 cards, within 15 s. The welcome tour does not change.

## Changes in 1.7.0

- **Why a business stops growing.** Click a shop, an office or an industry: a list shows the floors, land value and demand it needs, with the first missing step and what to do. The card also shows its productivity, the main brake and the points it costs.
- **Check before you widen.** The bus lane card marks the public services and the homes or businesses in the way of a wider street. An orange ring marks each service on the map.
- **Fixes.**
  - Your history is read again when a save's first read fails, also after autosaves rotate.
  - The bus advice cards stay when one line cannot be read.
  - A map layer that fails shows a notice in the panel.
  - The map markers stay below the mod options, the panel and the welcome window.
  - The welcome tour waits for other open windows, so it does not cover another mod's guide.
  - The lot card opens beside the panel, not over it.
  - The panel keeps its place when you change theme or language.
- **Tutorials.** Welcome tour: under 30 s, now with "home, business or empty lot". What's new: two 1.7.0 cards; a player from 1.5.0 or older also sees "Did it work?", within 15 s.

## Changes in 1.6.0

- **Bus lane advice.** A bus lane on the next street does not fix a left turn. The game lets only the left lanes turn there. The card gives the real cause and the steps: change the lane links, then check the line.
- **Old traffic card on a bus lane.** The card names the lane that slows the bus.
- **"Reading the city…".** The panel says this after a load, until the scan ends.
- **New buttons.** "View the junction" and "View streets (N)" show the place on the map.
- **Compatibility shield (M2).** The panel names the other mod that changes a game rule. It warns when two mods use the same key. Buildings from other mods have their own list.
- **Measured result (M3).** After you follow advice, the panel shows the number before and after.
- **Why nothing is built (M4).** Click an empty lot or a home: a card beside the game's info panel lists what is missing. "View where" shows the place.
- **Service staff.** The staff line of the panel says "Service staff": it counts the service buildings in view, not the businesses.
- **Fixes.** The history, the lists of map layers and the icon place are now saved. In 1.5.0 they were not.
- **Tutorials (release rule).** Welcome tour: 29.5 s (limit 30 s), with a new line about the click on a home or an empty lot. What's new has two 1.6.0 cards: about 10 s from 1.5.0 and about 13.5 s from any older version (three cards, limit 15 s).

## Changes in 1.5.0

- **Slow lines.** The card of a slow bus line names the streets that slow it and marks them on the map.
- **Bus lanes.** The mod says where a bus lane helps, and when a line cannot use its bus lane.
- **Middle class plan.** The star plan shows where the city is heading, with the steps and their cost.
- **Tax plan.** The plan cuts the taxes that nobody pays first.
- **Map.** Labels no longer cover each other. A click on a line shows the whole line.

## Changes in 1.4.2

- **Who can take the bus.** Riders need a stop near home and a stop near work: the bus advice checks both.
- **Counts that match.** Each service tile counts the cards in its list.

## Changes in 1.4.1

From a bus playtest in "Test Advisor" (14,353 residents, one depot and one line for 12 game months).

- **Lines are proposed sooner (B1).** A new line needs jobs at least 400 m away, not 800 m. In the game about half the people drive at 800 m (walk chance = (3 - distance / drive time) / 2, with 2 to 8 minutes of parking).
- **New lines get time (B2).** The "no riders" card waits 6 game months. New lines fill slowly, because people take time to choose the bus.
- **Stop gaps count only people with no stop (B3).** People that a stop of any line already serves are not counted.
- **One bus shortage card (B4).** With the depots card and only one short line, the line card is not repeated.
- **Depot first (B5).** With no bus depot, the coverage card starts with "build a bus depot first".
- **Text.** The housing card title "Main brake" is now "Main blocker" (player report), and "obstacle" in 7 languages that read it as a car brake.
- **Tutorials (release rule).** Welcome tour unchanged (about 29 s). What's new has one 1.4.1 card: about 4 s from 1.4.0 and about 14.75 s from any older version (three cards, limit 15 s).

## Changes in 1.4.0

From a third playtest toward star 3 (11,000 to 14,700 residents).

- **Floating icon stays put.** The icon is anchored to the nearest edge with a fixed distance, so it keeps its place when the resolution changes. The default place is the same (right edge). Old saved positions convert once.
- **Jobs first.** With unemployment of 8 % or more and businesses that want room, the residents plan asks for offices, shops or industry first, not more homes.
- **New buildings.** A building younger than 3 months with missing workers gets a Watch card ("it hires its workers in its first 3 months"), not a critical one.
- **Spare cash and the tax goal in one model.** With debt, the card says how many points of residential tax the monthly gain pays. Without debt and with the tax goal open, the card lowers the tax before it proposes the fund.
- **After a load.** The mod waits until the game updates every lot (11 passes): the Nature tile shows "…" and the star plan says the maps are still updating.
- **Clearer texts.** The tax plan text no longer says "1 point per month"; the monthly balance help says it is the same figure as the game's bar; the site pin says "near the pin (on a free spot)"; trees are free and decoration areas have an upkeep.
- **Tutorials (release rule).** The welcome tour is unchanged (about 29 s, limit 30 s). What's new has two 1.4.0 cards: about 9 s from 1.3.2 and about 14 s from any older version (three cards, limit 15 s).

## Changes in 1.3.2

From a full playtest of a new city up to star 2 (11,000 residents).

- **One card per full building.** A full building gets one card with the best fix. When EXPAND is cheaper per place, the card of the building stays, with places, price, monthly cost and the View and Go buttons. When a new building is better, the card with the build plan stays.
- **Real cost of EXPAND.** Services and networks (water, power) give the extra places and the extra monthly cost of the game. Measured in game: water +₼896 said, +₼895 real; schools, hospital and police within 2-9 % (the game pays extra workers for a short time after an expansion).
- **Warnings before the problem.** Services warn when a building is nearly full, with the months left. After an expansion the forecast uses the new places at once.
- **One card per school type.** Elementary, high school and university are told apart. The university waits until about 15,000 residents.
- **Unemployment.** The watch card shows one rate, the one the game shows, from 10 % (before the game's alert at 12 %).
- **Energy.** A plant at its top level is not told to expand: the card says to build another plant.
- **Clearer texts and fixes.** 26 fixes in all (F1-F11 from the first playtest, N1-N15 from the second), each with a test.
- **Tutorials (release rule).** The welcome tour is unchanged (about 29 s, limit 30 s). What's new has one 1.3.2 card: about 6 s from 1.3.1 and at most about 15 s from any older version (three cards).

## Changes in 1.3.1

- **Home wealth card.** Open a home to see its wealth, how many points it needs to move up a class, and which row holds it back most: jobs, health, housing, taxes or commute. Each row says what to do.
- **Class outlook.** The City tab shows where the demand of each class is going, what the wealth of its residents supports, and about when homes can move down a class or be abandoned.
- **Homes at risk.** A card warns before the game abandons homes or moves them down a class, with the exact cause: flood, no road, no route to jobs, land value too low or low demand.
- **Calmer panel.** Neutral category cards with a thin colour strip, two button styles, visible borders, and bigger small text.
- **Theme button.** The moon or sun button next to the gear switches between Light and Dark.
- **Safe after game updates.** If the game changes its wealth formula, the breakdown stays hidden until a new version of the mod.
- **Tutorials (release rule).** The welcome tour reads in about 29 s (limit 30 s). The What's new window reads in about 11 s from 1.3.0 (two cards) and about 15 s from any older version (three cards; limit 15 s).

## Changes in 1.3.0

- **Best value first.** For each problem the mod compares improving what exists (switch on a closed building, raise its budget) and building new, in one model. The option that solves most of the problem for each ₼ (price plus 12 months of costs) wins. Closed buildings are switched on one at a time, best value first; with a negative monthly balance the others wait until it is positive. The police station that cuts most crime per ₼ comes first, unless another one cuts almost double.
- **Balance after a load.** From a load until the first month change the game's monthly balance is not final, so the mod does not show it (header, Finances, money lines and months of cash). It shows up by itself when the game confirms it.
- **If you do nothing.** Problem cards have a new line between the cause and the solution: what the game does if you do not act. Only facts read in the game's code.
- **What to do with your cash.** With spare cash, a card says to pay back debt, to put money in the sovereign fund, or to move the fund to the debt. It names the button of the Budget window, says how much your monthly balance goes up, and always keeps at least 3 months of costs in cash.
- **Demand in plain words.** The City tab has a Demand section: for each class, how many residents or jobs are missing or too many, where business demand is going, and a warning before the game abandons buildings or moves homes down a class.
- **Unemployment in one sentence.** Free jobs per 100 people without a job, a card when the city grows more slowly (from 8% shown) or stops (12%), and a note when a small city's shown number differs from the real one.
- **Good practices.** The City tab ends with four habits: protect what is hard to get back, read the limits (EXPAND cannot be undone), stop in time, and check your choice.
- **Clearer texts.** Help texts of money, quality of life and productivity give the game's real numbers. EXPAND advice for a building that is nearly full says that it cannot be undone. Replacing a building: build the new one first.
- **Detail box.** A selected problem card gets a taller box when the window has room; the solution always has priority and nothing is drawn under the buttons.
- **Tutorials (release rule).** The welcome tour has 5 steps and reads in about 28 s (limit 30 s). The What's new window has two 1.3.0 cards and reads in about 14 s (limit 15 s) for any version a player comes from; older cards went out. A unit test checks both limits.
-

## Changes in 1.2.1

- **Smoother in big cities.** The city is read over several frames and analysed on a worker thread, so a city of 5,000 lots no longer stops the game for a long scan. The panel keeps its last report.
- **Dark theme.** Pick Light or Dark in the gear (Light is the default). The panel, the options, the tour and the vehicle card follow it; the map colours do not change. Reset all goes back to Light.
- **What's new window.** It shows once, the first time you open the game after an update, and covers everything new since the version you had (from 1.0.0: the cards of 1.1.0, 1.2.0 and 1.2.1; at most six cards, newest first). The version is marked and `settings.json` is written at the moment the window first shows, so closing it any way, or closing the game, never brings it back. A game tool that closes it may reopen it in the same session, twice at most. A settings file with the tour done and no saved version counts as 1.0.0 (the field is new). New players see the tour instead, and the options window no longer has a "See what's new" button: "Show the welcome tour again" is the complete tour. New functions carry a small NEW chip until you click them or load three cities. On the bus card, Show opens the panel on Transport and the window steps aside; it comes back at the next card when you close the panel. On the theme card, Try turns on the dark theme and the same button then says Light to go back. Skip (or the card button), Back and Next have the same gap between them.
- **Count badges.** The red counts on the Services and City tabs and on the mod icon are a little bigger than in 1.2.0 (48 units) and sit inside their tab, with a small gap from the edge.
- **Panel refresh.** After a scan the panel rebuilds only the parts that changed, and an opened group draws at most 30 rows (then "and N more").
- **Panel height follows the game.** The window is as tall as the game screen allows (at most 1900, 80 less than the canvas), and the map icons follow the game's UI scale.
- **Bus line advice.** New cards in Transport: jammed streets, lines with few riders, and areas with no stop near. The coverage card says what to do with each suggested stop, one numbered line each: "add a stop on line N at pin K (on its route)" when a line passes within 300 m (the pin is moved onto the route and the residents are counted again from there; if the route keeps under 60% of them, or under 200, it becomes an extension), "extend line N to pin K: about X m of new route" up to 1,000 m, and otherwise "new line from pin K to the job area at pin J (about X km)". It also says when the nearest line already reaches jobs. Stops within 1,200 m of each other are one proposal; stops under 200 residents, or under 10% of the best one, are dropped. On the map: a numbered blue pin on each stop (always on a road where the game can put a stop), a violet pin J on each job area, the route of each line a proposal names, and a thin dashed guide from each extension to its line or its job pin. Each card button says what it does: "Show the line", "Show streets (N)", "Go to the stop", "Show homes and stops". Jammed streets are drawn as wide opaque bands (red, orange) that grow with the zoom.
- **Readable category cards.** The small second lines of the cards (money at the top right, "full now", homes at risk, the Nature note, buses in use) use a stronger ink, at least 7:1 on every card in both themes (it was the panel's muted ink at about 4.6:1, faint in the dark theme). The Nature note is as big as the other sub lines and shorter ("Parks: N · X/month").
- **Options window.** It never grows past the game screen: it scrolls, and its title bar with the close button stays in view.
- **Tour and maps.** The map icons and drawings hide while the tour or the news window is open, and on the loading screen and when a city closes. The tour has eight steps and shows only the first time.
- **Budget of each building.** A building whose own budget (set in the inspector) is under 100% gets a "Low budget" card: warning under 75%. The detail shows the building budget and the city funding.
- **Risk of closing from the first check.** A building that starts to fail the game's flood or road checks says "Risk of closing" with the count ("2 of 5"), before the game closes it.
- **Why a building was abandoned.** One cause and one fix for each state (power, water, road access, transport, low demand, low land value, flood). A building under construction or expanding is never "Abandoned".
- **Safer saved history.** `history.json` ignores damaged values (not a number, negative, or too long), tells one lot from another by index and position, and now also saves the utility network history, so the "critical soon" forecast works at once after loading. Old files still load.
- **Settings save once.** `settings.json` is written 0.5 s after the last change (and on city unload, game save and quit). An old settings file (schema below 2) is reset with a warning in the log.
- **Clearer Spanish.** One glossary for the Spanish texts, checked by a test; fix lines that gave no action now say what to do.
- **Tests and CI.** GitHub Actions runs the unit tests on every push and pull request to `main` and `release/**`. A local contract test checks the game's fields, enums and indices against the installed game.
-

## Features

| Area | What it does |
|---|---|
| Map | One marker per service building with its icon and an arc for its use, service area lines, 400 m reference rings |
| Map layers | Transport filter: bus lines in the game colours, stops and moving buses. Nature filter: nature sources, park buildings (the game's Park lots) and homes with low nature (orange: low, yellow: fair; larger when the camera is far). Each layer can be turned off in the options |
| Vehicles | A small icon on each vehicle of the filter's fleet: buses (Transport), garbage trucks (Waste), ambulances (Health), police and the fire trucks of another mod (Security), school buses (Education). It follows the vehicle. Hover: type, building or line, state. Every fleet is on in its filter by default; parked vehicles and the view of all: options. The detail shows "Vehicles: 5 (3 on the road, 2 parked)" and "Show vehicles" |
| Vehicle card | Click a vehicle icon: state, speed, owner, bus line (or "Going back to the depot" for a bus without a line) and destination ("Landfill #2 · 620 m away"). "Go to destination" moves the camera and puts a "Destination" ring on the building. "Show route" draws the route still ahead of the vehicle. "Follow" keeps the camera on it. A bus on its line has no destination or route buttons: the line is on the map |
| Vehicle list | Buildings tab: under the selected depot or service building, "Vehicles on the road (N)" with state, speed and line or distance. "Hide" / "View" closes and opens it. Click a row to open the vehicle card |
| City tab | Next star goals with the game's advice, finances (cash, debt, loan room, costs, taxes), demand of each class, city pulse, good practices |
| Why it does not grow | Click an empty lot, a home, a shop, an office or an industry: a card lists what is ready, what is missing and what to do. With a fire mod, it also says if the lot burns, is damaged or is empty after a fire. For a business it also shows the productivity and its main brake |
| The story of a household | Click a home and open "Story": where the household works, its trip and the minutes in traffic, the schools of its building, what holds it back and what it does now. Arrows go to the other households; two buttons take the camera to the workplace and to the school |
| Bus line money | Each bus line shows its tickets, its cost and its balance. A free line shows its cost and what its riders of now would pay with tickets |
| Bus lane advice | Says where a bus lane helps and why a line cannot use it. Before you widen a street, it marks the public services and the homes or businesses in the way. The steps and the exact lanes stay on the map while you use the lane editor |
| Did it work? | After you follow advice on a bus line, a tax or a service, or make a bus line free, a card shows the number before and after |
| Goal plans | Click a goal that is not met: a short plan with the numbers of your city now (taxes, income classes, schools, debt, pulse). The first goal not met starts open |
| Staff first | A building with few workers is a staff problem: the card says to fill the jobs first and never offers EXPAND while it would end up as wasted money |
| The plan pin stays while you build | When you open a game build tool from a plan, the pin and ring stay on the map; the panel and markers hide. Menus, loading and confirmation screens hide the pin too, and the plan closes when you build the service near it |
| Wasted money on the all-alerts map | The "All on the map" button also marks the buildings the game flags as wasted money, with a legend row |
| Game version check | At each city load the mod checks the game's lists it reads. If a game update changes them, only the affected part switches off and the panel says which; a normal city shows nothing |
| Crime causes per area | Buildings with low security are grouped by area. Each area has a short card: the main cause, up to three numbered steps with how much crime each takes away (about). A step that needs a new school or police station has a Plan button. Replaces the generic security alert card |
| Private schools | Education shows the private schools with their pupils and free places, and the share of pupils who choose them |
| Relief plan for full buildings | A full building at its maximum size gets a Plan: a new building near its homes, with the users that move, the usage before and after, and the lots it covers |
| Money check on every suggestion | Every card with a building says its price, how it is paid (cash, automatic loan, not possible) and how the monthly balance changes; the same for EXPAND, budget raises and tax cuts |
| 12-month charts | City tab: residents, money, taxes, costs and quality of life over the last 12 months (the mod saves one sample a month in the city history) |
| Trends of residents and money | Residents of the last 30 days next to the population; arrows on tax income, service costs and the monthly balance (the mod saves one sample a month in the city history) |
| All city alerts on the map | One button shows the homes of every city alert, one colour per alert, with a legend; the way back restores the map exactly |
| Panel | Summary, 8 categories, the problem to do first, the other problems with fixes, balance advice, building list and detail |
| Levels | Four levels on each card: OK (green), Watch (yellow, not a problem yet), Warning (orange), Critical (red). Networks: watch from 80 % or critical within 6 months, warning from 90 %, critical from 96 %. Buildings: watch from 80 % or full within 6 months, warning from 95 % ("nearly full"), from 100 % ("full") or within 3 months, critical from 120 % ("saturated"). A service building or a network much larger than its use gets a "wasted money" warning (the game's Expenses alert). Buses: 85 / 95 / above 105 % |
| Health of homes | Homes at risk of the game's "poor healthcare" alert, with the game limit, the main causes in points and a fix. Health filter shows them on the map. "Show homes" (or "Go to the home" for one) chooses the filter, moves the camera and puts a pulsing ring on each home (red critical, orange warning, yellow watch; "Affected home" label on a single one) |
| Game alerts | The game's alerts have real cards at the game's level: unemployment (jobs needed, sectors that ask for land, or the tax cut that gives jobs), businesses without workers, low land value (weakest part and fix), parking, no access or route, flood. The homes are marked on the map |
| Plan | Proposed site for a new building, with cost and cash flow. The site ring closes with another selection, filter, tab, map icon or F6 off. It stays while a game build tool is open |
| Options | Gear of the panel: language, dark or light theme, text size and ring strength (− / +, a click on the number resets it), map layers, vehicles, icon place, reset all |
| Welcome tour | Shown once at the first city: 5 short steps, Next / Back / Skip. Open it again from the gear |
| Languages | Follows the game language. English and Spanish are hand-written; others are automatic and say so on their language button in the options |

## Controls

| Input | Action |
|---|---|
| Floating icon | Click to open the panel. Drag to move it. |
| F9 | Open or close the panel (the texts show your own keys if you change them in the game's Input settings) |
| F6 | Show or hide everything the mod draws on the map. On again: only what the filters and "Keep filter" give. The panel button "Show/Hide (F6)" does the same |

The panel and markers hide while another game menu is open, and when the game UI is hidden (U).
A right click, without dragging the camera, goes back one step: the plan, the vehicle card, the selection and then the City Advisor window. Escape closes the open window first.

## Build and deploy (Windows)

```
cd mods\CityAdvisor\src\CityAdvisor
dotnet build -c Release -p:Deploy=true
```

Output goes to `%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Mods\City Advisor`.
Restart the game after each deploy. For another Steam library, add `-p:GameDir="D:\...\Citystate Metropolis"`.

The deploy copies the DLL, `icon.png`, `preview.png` (Workshop picture), `Loc/` and `Icons/`. It copies `mod.json` only
when the mod folder has none, or with `-p:DeployModJson=true`. Its `id` must never change: settings and city data use it.
The game writes `workshopId` into the installed `mod.json` at the first Publish: copy that value back into the repo
before you deploy `mod.json` again. The master picture is `Art/icon-source.png` (not deployed).

## Diagnostics

Developer log lines and self-checks are off. To turn them on, set `"diagnostics": true` in the mod's
`settings.json` (folder `ModSettings/<mod id>`) and restart the game.

## Test

```
cd mods\CityAdvisor\tests\CityAdvisor.Tests
dotnet test
```

Tests need no game files. They cover rules, filters, balance, planning, the Spanish glossary, and every `Loc/*.json` file.
GitHub Actions (`.github/workflows/cityadvisor-tests.yml`) runs them on Ubuntu with .NET 8.

The performance tests always check the garbage budgets. The time checks need `CITYADVISOR_PERF_STRICT=1` (set it on your own
machine; otherwise the measured times are only written to the test output). `CITYADVISOR_PERF_SCALE=2` doubles the time budgets on a slow machine.

Contract test (local only, needs the game; it passes with a message when the game is not found):

```
cd mods\CityAdvisor\tests\CityAdvisor.ContractTests
dotnet test -c Release
```

It loads the game's `Assembly-CSharp.dll` by path and checks the private fields, enums and indices that City Advisor reads.
Run it after each game update. Another Steam library: add `-p:GameDir="D:\...\Citystate Metropolis"`.

## Layout

```
mods/CityAdvisor/
├── README.md
├── src/CityAdvisor/
│   ├── CityAdvisor.csproj
│   ├── src/
│   │   ├── Core/     Pure C#: domain, rules, analysis, coverage, planning, advice, localization
│   │   ├── Game/     The only code that touches game types
│   │   ├── UI/       Panel, markers, rings, floating icon
│   │   └── CityAdvisorMod.cs
│   ├── Loc/          One JSON file per language
│   └── Icons/
└── tests/
    ├── CityAdvisor.Tests/           Unit tests of Core (also run by the CI)
    └── CityAdvisor.ContractTests/   Checks against the installed game (local only)
```

## Adding a language

1. Copy `Loc/English.json` to `Loc/<Game language>.json`.
2. Translate each `text`. Keep the keys and the `{0}`, `{1}` placeholders.
3. Add the language to `LanguageCatalog`.
4. Run `dotnet test`.

## Logs

Diagnostics go to `Player.log`, prefixed `[Code Mod: City Advisor]`. The line `Vehicle position check:` gives the result of the check of the vehicle places: it needs at least 5 vehicles on the road with a written place (agents still at (0, 0, z) are left out). A failure hides the vehicle markers; the check runs again every 30 s and a pass shows them again. Each change is logged.

The route of a vehicle is the game's own route: `allPaths[workPathIndex]` while the vehicle goes to work, else `allPaths[homePathIndex]`. The game's `pathIndex` is only the step along it. A bus on a line has the line id in these fields. The destination building is found by the mod: the lot whose entrance is nearest to the end of the route (up to 80 m).

| Line | What it gives |
|---|---|
| `Route:` | One per new route of the chosen vehicle: route id, step, start, end, gap to the vehicle, length left, and the direction at the start (`ahead`, `side`, `BEHIND`) |
| `Buses (lines …):` | At most every 30 s, when it changes: route, step, line and state of up to 12 buses |

## License

MIT. See [LICENSE](../../LICENSE).
