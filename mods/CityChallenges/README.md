# City Challenges

Set goals for your city and win medals. Bronze, silver and gold medals for goals such as population, jobs, health and education, in six chapters with 24 challenges.

**Version:** 1.1.0 · Made for game build 27639566 (Update 2.0)

## What it does

- **Medals for goals.** Each challenge has a bronze, a silver and a gold medal. Some medals must be held for a number of months.
- **Mayor levels.** Medals give points: bronze 1, silver 2, gold 3. Eight levels, from Newcomer to Legend. From level 2, your city has fireworks every year.
- **Follow your goals.** Follow up to three challenges. They stay on screen in a small panel, with the value now and your progress. You can drag the panel to another place.
- **History counts.** When you open an older city, its medals from the past are counted once, in one notice.
- **You cannot lose a challenge.** A late medal is simply a smaller one.
- **Options.** Show or hide the panel, show or hide the medal notices, turn the yearly fireworks on or off, turn on the cash prize (off by default), and show the welcome guide again. A city that used cheats gets no cash prize.

## How to open it

- The medal button in the mods bar opens the window.
- There is no default key. You can set one for the window in the key settings of the game.
- The welcome guide opens once, a few seconds after a city is on screen. You can open it again from the options.
- Players who come from 1.0 see one "What's new" card instead.

## What it does not do

- It does not change your buildings, roads or money. The cash prize, when it is on, is the only money it adds.
- It does not change the rules of the game.

## Build and test

Run these in the folder of the mod (`mods\CityChallenges`):

```
dotnet build src\CityChallenges -c Release
dotnet test tests\CityChallenges.Tests -c Release
dotnet test tests\CityChallenges.ContractTests -c Release
```

- `CityChallenges.Tests` checks the rules and the texts. It needs no game.
- `CityChallenges.ContractTests` checks that the game members the mod uses exist in the installed game. It needs the game installed. Without it, the tests pass with a message that they were skipped.
- The build needs the game installed. Another Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.
- Each test project uses the mod's own code. There is no copy.

## Code rules

1. The mod reads the city and adds medals. It does not change the game's files.
2. An error in the mod is written to the game's log and does not stop the game.
3. No Harmony patches and no default key.
4. Texts are in the language files of the `Loc` folder. A key that is missing in the game's language is taken from English.
