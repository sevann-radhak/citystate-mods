# City Challenges

Set goals for your city and win medals. Bronze, silver and gold medals for goals such as population, jobs, health and education, in six chapters with 24 challenges. With my mod City Transit, two ferry challenges more, in the chapter "On the water".

**Version:** 1.6.0 · Made for game build 27639566 (Update 2.0)

## What it does

- **Medals for goals.** Each challenge has a bronze, a silver and a gold medal. Some medals must be held for a number of months.
- **Mayor levels.** Medals give points: bronze 1, silver 2, gold 3. Eight levels, from Newcomer to Legend. From level 2, your city has fireworks every year.
- **City paths.** At mayor level 3 you choose a path for your city: Industry, Commerce, Middle class, Education or Traffic. Each path gives a small benefit each month. Nothing changes in your city until you choose one. You can change the path 60 months after your last choice.
- **Interest return and festival.** With a path, a part of your debt interest comes back each month, and once a year a festival brings new residents.
- **Follow your goals.** Follow up to three challenges. They stay on screen in a small panel, with the value now and your progress. You can drag the panel to another place.
- **History counts.** When you open an older city, its medals from the past are counted once, in one notice.
- **You cannot lose a challenge.** A late medal is simply a smaller one.
- **Options.** Show or hide the panel, show or hide the medal notices, turn the yearly fireworks on or off, turn the city benefits on or off (on by default), turn on the cash prize (off by default), and show the welcome guide again. A city that used cheats gets no cash prize.

## New in 1.6.0

- **The Great Pyramid**, a second world wonder, at mayor level 8. It needs a city path and a free, dry place of 170 x 205 m. It rises in five stages over 12 game months and pays money each month. "Look inside" shows its rooms when it is complete.
- **City news** (with City Advisor 2.5.0 or newer, optional): the yearly newspaper tells your new medals, mayor level, path, monuments and landmarks.
- **Ferry challenges** (with City Transit, optional): two challenges for your ferry lines. Their medals count for your mayor level.

## How to open it

- The medal button in the mods bar opens the window. Its "Paths" button opens the path window.
- There is no default key. You can set one for the window in the key settings of the game.
- The welcome guide opens once, a few seconds after a city is on screen. You can open it again from the options.
- Players who come from an older version see one "What's new" card instead.

## Monuments

The Monuments are objects of the city: the Egyptian Obelisk and Stonehenge, the Easter Island Moai at mayor level 2, the Tower of Pisa at mayor level 3, and at mayor level 4 the Lighthouse of Alexandria. At mayor level 8 you can build the Great Pyramid. You place them with the Monuments window: a card that is ready shows "Choose a place". A monument can be shown or moved later. Without this mod the city still opens, and the game says that a mod is missing.

**Landmark buildings.** From mayor level 6, each city path has one or two landmarks. The Brick Factory, Les Halles Market, the Wainwright Building and the Radcliffe Camera replace the look of a normal building that you choose. The Palm House and the Arc de Triomphe are placed like a monument. Before you remove the mod, press "Back to normal" on each landmark building: without the mod it is a normal building. "Back to normal" also returns the old limits of its floors and class.

## Promise

City Challenges reads your city and gives medals and a mayor level. It does not change your roads. It changes a building only when you choose it as a landmark, and "Back to normal" returns it. If you choose a path, it also adds a small benefit each month and a yearly festival with new residents. You can turn the benefits off at any time.

## What it does not do

- It does not change your roads. It changes a building only when you choose it as a landmark, and "Back to normal" returns it.
- The money it adds is the path benefit and the interest return, when you choose a path, the monthly income of the monuments, and the cash prize, when it is on. The festival adds residential demand, not money. In one month the path benefit and the interest return are together at most 3 % of your tax income, and the monuments at most 2 %.
- It does not change the rules of the game.

## For mod authors

Facts for City Challenges 1.6.0. Questions are welcome on the Steam Workshop page.

### Monuments

- Each monument is a placed object of the game. Its content ID starts with the mod ID: `6ba638cea7dc4cdfa67d78b2cd7eabe2/obelisk`, `/stonehenge`, `/moai`, `/pisa`, `/lighthouse` and `/pyramid`. The save keeps only this object, so a city opens without the mod.
- The objects are registered with `SGModManager.AddProp` at each scene: `propSize` 6, `ParkKind.Monument`. The Lighthouse has 12 seats, the others none.
- The object itself is an invisible flat slab. The mod draws the model, the stone foot and the flames on it. The stages of the Lighthouse change only the model, not the object.
- The mod adds no land value of its own.
- The mod uses the first object of each ID in the city. If your mod removes it, the monument is gone and the player can build it again at the full price.
- When the player builds or moves a monument, the mod removes the trees on its ground with `FloraMatrix`.

### Landmark buildings

- Six new monument IDs: `factory`, `market`, `offices`, `library`, `palmhouse` and `arch`.
- Only two of them are objects with a content ID: `palmhouse` and `arch`, as `6ba638cea7dc4cdfa67d78b2cd7eabe2/palmhouse` and `/arch`. The other four (the Brick Factory, Les Halles Market, the Wainwright Building and the Radcliffe Camera) have no content ID: they are normal lots.
- A landmark building keeps its staff and its work. While it is a landmark, the mod changes the limits of its floors and its class, and "Back to normal" returns the old limits.
- Version 3 of `city-rewards.json` stores a real landmark of a city. Version 1 and 2 files still load.

### City data

- Two files in the mod's own folder of the save: `city-challenges.json` (medals) and `city-rewards.json` (paths and monuments).
- The mod changes only these values of the city: cash (price of a monument, path benefit, interest return, cash prize) and residential demand (yearly festival).
- City news for other mods, in the AppDomain key `citystate.events.v1`: my mod ID to a function (first month, last month), at most four lines a year. Only .NET types.
- The ferry challenges read `citystate.transit.v1`: the lines with mode `ferry` and their `riders`.
- While "Look inside" is open, the mod moves the camera and hides the alert icons. A camera jump of another mod closes the view.

### Patches and keys

- No Harmony patches.
- One key for the window, not set by default.
- Escape closes an open window of the mod first (`SGModAPI.EscapeHandlers`).

### Tests with other mods

- City Advisor 2.3.0 and Fire Department 1.7.0, together with City Challenges 1.4.0, in the game on 27 December 2026: the log has no exceptions.
- City Challenges 1.5.0 with City Advisor 2.4.0, Fire Department 1.7.2, Save Guard 1.1.0 and City Transit 1.0.1, in the game on 28 December 2026: the log has no exceptions.
- Tested with City Advisor 2.5.0, Fire Department 1.7.3, Save Guard 1.1.0 and [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) 1.1.1 (all optional).
- City Challenges 1.6.0 with City Advisor 2.5.0, Fire Department 1.7.3, Save Guard 1.1.0 and a test version of [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) 1.2.0 (all optional).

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
