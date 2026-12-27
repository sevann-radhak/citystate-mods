# City Challenges

Set goals for your city and win medals. Bronze, silver and gold medals for goals such as population, jobs, health and education, in six chapters with 24 challenges.

**Version:** 1.2.0 · Made for game build 27639566 (Update 2.0)

## What it does

- **Medals for goals.** Each challenge has a bronze, a silver and a gold medal. Some medals must be held for a number of months.
- **Mayor levels.** Medals give points: bronze 1, silver 2, gold 3. Eight levels, from Newcomer to Legend. From level 2, your city has fireworks every year.
- **City paths.** At mayor level 3 you choose a path for your city: Industry, Commerce, Middle class, Education or Traffic. Each path gives a small benefit each month. Nothing changes in your city until you choose one. You can change the path 60 months after your last choice.
- **Interest return and festival.** With a path, a part of your debt interest comes back each month, and once a year a festival brings new residents.
- **Follow your goals.** Follow up to three challenges. They stay on screen in a small panel, with the value now and your progress. You can drag the panel to another place.
- **History counts.** When you open an older city, its medals from the past are counted once, in one notice.
- **You cannot lose a challenge.** A late medal is simply a smaller one.
- **Options.** Show or hide the panel, show or hide the medal notices, turn the yearly fireworks on or off, turn the city benefits on or off (on by default), turn on the cash prize (off by default), and show the welcome guide again. A city that used cheats gets no cash prize.

## How to open it

- The medal button in the mods bar opens the window. Its "Paths" button opens the path window.
- There is no default key. You can set one for the window in the key settings of the game.
- The welcome guide opens once, a few seconds after a city is on screen. You can open it again from the options.
- Players who come from 1.0 or 1.1 see one "What's new" card instead.

## Promise

City Challenges reads your city and gives medals and a mayor level. It does not change your buildings or roads. If you choose a path, it also adds a small benefit each month and a yearly festival with new residents. You can turn the benefits off at any time.

## What it does not do

- It does not change your buildings or roads.
- The money it adds is the path benefit and the interest return, when you choose a path, and the cash prize, when it is on. The festival adds residential demand, not money. All money benefits of one month together are at most 3 % of your tax income.
- It does not change the rules of the game.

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
