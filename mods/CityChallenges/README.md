# City Challenges

Set goals for your city and win medals. Bronze, silver and gold medals for goals such as population, jobs, health and education, in eight chapters with 32 challenges.

**Version:** 1.8.0 · Made for game build 27639566 (Update 2.0)

## What it does

- **Medals for goals.** Each challenge has a bronze, a silver and a gold medal. Some medals must be held for a number of months.
- **Mayor levels.** Medals give points: bronze 1, silver 2, gold 3. Eight levels, from Newcomer to Legend. From level 2, your city has fireworks every year.
- **City paths.** At mayor level 3 you choose a path for your city: Industry, Commerce, Middle class, Education or Traffic. Each path gives a small benefit each month. Nothing changes in your city until you choose one. You can change the path 60 months after your last choice.
- **Interest return and festival.** With a path, a part of your debt interest comes back each month, and once a year a festival brings new residents.
- **Follow your goals.** Follow up to three challenges. They stay on screen in a small panel, with the value now and your progress. You can drag the panel to another place.
- **Comebacks.** Four challenges start when your city has a crisis: many abandoned buildings, unemployment, a big debt or traffic jams. End the crisis to win a medal. The faster you do it, the better the medal, and bronze has no time limit. Later you can win a better medal with a faster comeback.
- **Steady hand.** Four challenges for a city that stays well for years: no debt, no power or water failures, few empty buildings, and busy bus lines.
- **Unlock card.** When a monument or a landmark opens, a card shows its picture, its benefit and its price. "Build now" starts the placement. "Later" closes the card, and the Monuments window marks what is new.
- **Chronicle.** A button in the medal window opens the story of your city by year: medals, mayor levels, paths, monuments, landmarks and comebacks. Facts without a known date are in the last group.
- **History counts.** When you open an older city, the medals that the statistics of the game show are counted once, in one notice: population, stars, health, education, jobs, quality of life, clean air, cars, traffic and debt. These count from now on: "In the black", "City treasury", "Middle-class city", "One great park", "Richer than countries", "Better than countries", "Rich small town", "Low-rise city", "Light taxes", and the chapters "Comebacks", "Steady hand" and "On the water". A city without any debt in its statistics gets "Debt free" from now on.
- **Life around the monuments.** Every monument and landmark has details and figures around it, and lamps and fires in the evening and at night. For the look only.
- **You cannot lose a challenge.** A late medal is simply a smaller one.
- **Options.** Show or hide the panel, show or hide the medal notices, turn the yearly fireworks on or off, turn the city benefits on or off (on by default), turn on the cash prize (off by default), and show the welcome guide again. A city that used cheats gets no cash prize.

## How to open it

- The medal button in the mods bar opens the window. Its "Paths" button opens the path window.
- There is no default key. You can set one for the window in the key settings of the game.
- The welcome guide opens once, a few seconds after a city is on screen. You can open it again from the options.
- Players who come from an older version see one "What's new" card instead.

## Monuments

The Monuments are objects of the city: the Egyptian Obelisk and Stonehenge, the Easter Island Moai at mayor level 2, the Tower of Pisa at mayor level 3, at mayor level 4 the Lighthouse of Alexandria, and at mayor level 8 the Great Pyramid. The Pyramid needs a free, dry place of 170 x 205 m and rises in five stages over 12 game months. When it is complete, "Look inside" shows its rooms. You place them with the Monuments window: a card that is ready shows "Choose a place". A monument can be shown or moved later. Without this mod the city still opens, and the game says that a mod is missing.

**Landmark buildings.** From mayor level 6, each city path has one or two landmarks. The Brick Factory, Les Halles Market, the Wainwright Building and the Radcliffe Camera replace the look of a normal building that you choose. The Palm House and the Arc de Triomphe are placed like a monument. Before you remove the mod, press "Back to normal" on each landmark building: without the mod it is a normal building. "Back to normal" also returns the old limits of its floors and class.

## With my other mods

All of them are optional. Without them, nothing about them is shown.

- **City Transit:** the chapter "On the water", with two challenges for ferry lines and one for as many bus lines as ferry lines.
- **Fire Department:** one more challenge in "Comebacks", for plots that a fire emptied and that have a building again. A fire damages a landmark, but never destroys it (Fire Department 1.7.3 or newer).
- **City Advisor 2.5.0 or newer:** the yearly newspaper tells your medals, mayor level, path, monuments, landmarks and comebacks.

## Promise

City Challenges reads your city and gives medals and a mayor level. It does not change your roads. It changes a building only when you choose it as a landmark, and "Back to normal" returns it. If you choose a path, it also adds a small benefit each month and a yearly festival with new residents. You can turn the benefits off at any time.

## What it does not do

- It does not change your roads. It changes a building only when you choose it as a landmark, and "Back to normal" returns it.
- The money it adds is the path benefit and the interest return, when you choose a path, the monthly income of the monuments, and the cash prize, when it is on. The festival adds residential demand, not money. In one month the path benefit and the interest return are together at most 3 % of your tax income, and the monuments at most 2 %.
- It does not change the rules of the game.

## For mod authors

Facts for City Challenges 1.8.0. Questions are welcome on the Steam Workshop page.

### Monuments

- Each monument is a placed object of the game. Its content ID starts with the mod ID: `6ba638cea7dc4cdfa67d78b2cd7eabe2/obelisk`, `/stonehenge`, `/moai`, `/pisa`, `/lighthouse` and `/pyramid`. The save keeps only this object, so a city opens without the mod.
- The objects are registered with `SGModManager.AddProp` at each scene: `propSize` 6, `ParkKind.Monument`. Seats: the Lighthouse 12, the Pyramid 24, Stonehenge 4, the Tower of Pisa 4 and the Palm House 8. The others have none.
- The object itself is an invisible flat slab. The mod draws the model, the stone foot and the flames on it. The stages of the Lighthouse and of the Pyramid change only the model, not the object.
- The mod adds no land value of its own.
- While "Look inside" is open, the mod moves the camera and hides the alert icons. A camera jump of another mod closes the view.
- The mod uses the first object of each ID in the city. If your mod removes it, the monument is gone and the player can build it again at the full price.
- When the player builds or moves a monument, the mod removes the trees on its ground with `FloraMatrix`.

### Landmark buildings

- Six new monument IDs: `factory`, `market`, `offices`, `library`, `palmhouse` and `arch`.
- Only two of them are objects with a content ID: `palmhouse` and `arch`, as `6ba638cea7dc4cdfa67d78b2cd7eabe2/palmhouse` and `/arch`. The other four (the Brick Factory, Les Halles Market, the Wainwright Building and the Radcliffe Camera) have no content ID: they are normal lots.
- A landmark building keeps its staff and its work. While it is a landmark, the mod changes the limits of its floors and its class, and "Back to normal" returns the old limits.
- Version 3 of `city-rewards.json` stores a real landmark of a city. Version 1 and 2 files still load.

### Life around the monuments

- The extra parts are the files `life*.gz.txt` and `life_spots.txt` in `Wonders/<id>`, with shared pictures in `Wonders/Life`. They are drawn on the monument and add no object and no content ID. Without these files the monument looks as before.
- At most 24 real lights of these sets at a time, without shadows, for the three works nearest to the point the camera looks at, in the evening and at night. The older lamps and fires of the monuments themselves (up to 9 on one monument) are not in this number. A file `no-lights.txt` in `Wonders/Life` turns the real lights off.

### City data

- Two files in the mod's own folder of the save: `city-challenges.json` (medals and comebacks) and `city-rewards.json` (paths, monuments, the months of levels and path choices, and what the mod paid in the last 36 months). The fields of 1.7 are optional and the version numbers are the same. If you go back to 1.6 and save, the new fields are lost and the medals stay.
- The mod changes only these values of the city: cash (price of a monument, path benefit, interest return, cash prize) and residential demand (yearly festival).

### Shared data

All keys are in `AppDomain.CurrentDomain.GetData`. Each one is a dictionary from a mod ID to a function, with .NET types only. A function gives a new list at each call and never throws. A value that is not known has no key.

| Key | Function | What it gives |
|---|---|---|
| `citystate.events.v1` | `Func<int, int, IList<IDictionary<string, object>>>` | First and last month, both included. News of those months: `month`, `text`, `weight` (1 to 3), `kind`. At most four in a year |
| `citystate.status.v1` | `Func<IList<IDictionary<string, object>>>` | The city now: rows of `kind` `mod`, `level`, `path`, `monument`, `landmark` and `medal`, with `id` and `name`. A path has `month`, `benefit` and `money` (the last payment, not when the benefits are off). A monument or a landmark has `month` and `state` (`building` or `done`); since 1.8, `progress` (float, 0 to 1) while it is building, and `x`, `z` (float, world metres) with `y` for placed objects. Since 1.8 the `mod` row has `total` (float): the last payment of path, interest and monuments, without the cash prize, and no key when the benefits are off. All these keys are optional |
| `citystate.year.v1` | `Func<int, int, IList<IDictionary<string, object>>>` | First and last month, both included. `path-money`, `monument-money` (unit `money`) and `medals` (unit `count`), with `name` and `value`. A year with a month that is not recorded, or with no money, has no money row |
| `citystate.keep.v1` | `Func<int, bool>` | A lot index. True for a landmark building of the city, also while it is being built: do not destroy this lot. Fire Department reads it |

A month is `World.totalMonths`. The mod also reads two keys, and works without them: `citystate.transit.v1` (lines with `mode` `ferry` and their `riders`) and `citystate.lot.v1` (`state` `held`: a plot that a fire emptied).

### Patches and keys

- No Harmony patches.
- One key for the window, not set by default.
- Escape closes an open window of the mod first (`SGModAPI.EscapeHandlers`).

### Tests with other mods

- City Advisor 2.3.0 and Fire Department 1.7.0, together with City Challenges 1.4.0, in the game on 27 December 2026: the log has no exceptions.
- City Challenges 1.5.0 with City Advisor 2.4.0, Fire Department 1.7.2, Save Guard 1.1.0 and City Transit 1.0.1, in the game on 28 December 2026: the log has no exceptions.
- Tested with City Advisor 2.5.0, Fire Department 1.7.3, Save Guard 1.1.0 and [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) 1.1.1 (all optional).
- City Challenges 1.6.0 with City Advisor 2.5.0, Fire Department 1.7.3, Save Guard 1.1.0 and a test version of [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) 1.2.0 (all optional).
- City Challenges 1.7.0 with City Advisor 2.5.0, Fire Department 1.8.0 and Save Guard 1.1.0 (all optional).
- City Challenges 1.8.0 with City Advisor 2.6.0, City Transit 2.3.0, Fire Department 1.9.0 and Save Guard 1.1.0 (all optional).
- City Challenges 1.7.0 with City Advisor 2.5.1, Fire Department 1.8.0, [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) 2.1.1 and Save Guard 1.1.0 (all optional).

## Build and test

Run these in the folder of the mod (`mods\CityChallenges`):

```
dotnet build src\CityChallenges -c Release
dotnet test tests\CityChallenges.Tests -c Release
dotnet test tests\CityChallenges.ContractTests -c Release
```

- `CityChallenges.Tests` checks the rules, the file formats and the texts. It needs no game.
- `CityChallenges.ContractTests` checks that the game members the mod uses exist in the installed game. It needs the game installed. Without it, the tests pass with a message that they were skipped.
- The build needs the game installed. Another Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.
- Each test project uses the mod's own code. There is no copy.

## Code rules

1. The mod reads the city and adds medals and paths. It does not change the game's files.
2. An error in the mod is written to the game's log and does not stop the game. Each part of the path benefits has its own step, so a game update that breaks one benefit does not break the medals.
3. No Harmony patches and no default key.
4. Texts are in the language files of the `Loc` folder. 14 languages: English and Spanish are the originals, the others are machine translated. A key that is missing in the game's language is taken from English.
