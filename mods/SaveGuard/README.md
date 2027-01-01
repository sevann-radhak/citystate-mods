# Save Guard

Never lose a city again. Automatic backups of every city in Citystate Metropolis, kept for days, restored in two clicks.

**Version:** 1.2.0 · **Languages:** 14 · **License:** MIT

## Why

The game keeps two autosaves for each city. When something inside the city is broken, both of them fail at the same time, and the city is gone. Save Guard keeps a history that goes back days, so you can go back to a state from before the problem.

## What it does

- **Copies the city after every save and autosave.** You do nothing. The copy is made in the background.
- **Copies a save that it does not know yet when you open it**, so your old cities are safe from the first day.
- **A copy of every city after a game update.** When the game version changes, Save Guard copies the newest save of each city, also the cities you do not open, before the first save. It needs no key: turn it off in the options. The button "Back up all cities now" in the options does the same copy at any time.
- **Room for that copy.** It may use up to 1 GB above the disk limit, and the copy itself removes no backup. The next save of a city uses your limits again: then the oldest backups go, until the total fits. The copies from before the update stay longer. A city that does not fit is named in a message.
- **Tells you when there is no backup.** When a save cannot be copied, you get a message, and the game console (F7) has the cause.
- **Keeps a useful history.** The last backups, one for each hour you played, and one for each day you played. Old ones go away by themselves. You set the disk limit (5 GB by default).
- **Fewer copies, if you want.** An optional maximum number of backups for each city, off by default (3 to 50). It is used at the next backup of the city. Backups that you keep never go and do not count. The disk limit (for all cities) still applies.
- **Restores in two clicks.** Press Restore, then Load. The backup comes back as a new save. Nothing is replaced and nothing is deleted.
- **Marks what matters.** "Loads OK" when the game opened that save without errors. "Before the game update" and "Before mod changes" on the last backup from before. These backups stay longer.
- **Names the suspects.** When a city does not load, the window opens and tells you which mods changed since that save.
- **Safe start.** When the game closes while it loads a city, or in the first minute after, the next start does not load it again. You choose what to load.

## How to open it

- The "Backups" tab in the game's Save and Load window: open the menu at the bottom right and press the disk.
- Mods & Modding Tools > Manage Mods > Save Guard > Options.

## What it cannot do

- It does not repair a broken city. It gives you an older state that still works.
- It cannot bring back a city that was lost before the mod was installed.
- It does not turn mods on or off.
- When you load another save of the city that runs now, the game does not save that city first. To keep the last minutes, press "Save and back up now" before you press Restore.
- When the game is open twice, only the first window makes backups. When it closes, the second one goes on within 10 seconds.

## Where the backups are

`%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\CityBackups\<City>\<date> <kind>\`

- Each backup is a normal save folder. You can copy it into `Saves\<City>\` by hand, also when the mod is not installed.
- Files that did not change are stored once and shared by several backups (NTFS hard links). A new backup of a city with 58,000 residents needs about 30 MB, not 120 MB. The Windows Explorer adds shared files several times, so it shows a bigger size than the real one.
- When the drive has less than 1 GB plus one save free, the oldest backups that are not protected go first, so new backups continue. Backups that you keep always stay.
- The folder is outside `Saves`, so Steam Cloud does not upload it. A restored save is a normal save, so Steam Cloud uploads that one.
- To remove everything, unsubscribe from the mod and delete `CityBackups`.

## Safety rules of the code

1. The mod never deletes, renames or changes a file in `Saves`. Restore only adds a new folder.
2. A backup is complete or it does not exist: it is built in a work folder and appears with one rename. Every file is checked with SHA-256.
3. Background work opens no path inside `Saves`. It reads the staged hard links with share flags that let the game move, replace and delete the file.
4. An error in the mod never stops a save or a load of the game.
5. No Harmony patches, no default key, no network.

## Languages

14 languages. English and Spanish are the originals, the others are machine translated. Corrections are welcome!

## For mod authors

- No Harmony patches, no default key, no network.
- Saves: the mod copies a save after `DataManager.SaveCompleted`, and a save that it does not know yet when the game opens it. It never changes or deletes a file in `Saves`. Restore adds a new save folder, and only the `saveInfo.csm` of that copy gets a new name and date.
- Its own data: `CityBackups` next to `Saves`, and `settings.json`, `loading.txt` and `game.txt` in its settings folder. Nothing is stored inside the city.
- Game update: `game.txt` keeps the game version and the UTC ticks of the last successful game save. After a change of the version, the mod reads the newest complete save of each city and stages it, like a normal save. A copy of a save from before the update has `game` = the old version and `beforeGame` = the new one; a save made after the last session gets no label. When a city cannot be copied, the next two starts try again. `sweep=1` is in the `snapshot.txt` of such a job only while it waits.
- The staging of all cities stops the main thread for about 1.5 seconds at most, or for one city if that takes longer. The other cities follow, one in each frame.
- Interface: a "Backups" tab (`Save Guard Tab`) next to the Load tab. A click on another tab of that bar closes the windows of the mod.
- Safe start: after a crash during loading it sets `DataManager.skipAutomaticLaunchLoad`.
- Without the mod, each backup is still a normal save folder.

## Changes in 1.2.0

- A safety copy of every city after a game update, and a "Back up all cities now" button.
- A save that cannot be copied gives a message, and the log has the cause. Before, there was no backup and no word about it.
- With two game windows, the second one makes the backups when the first one closes.
- A new city with the name of an old one: both old autosaves are copied, also when the first save is made by hand.
- "Loads OK" and "Did not load" are only for a load that the mod saw from its start.
- A file that another program holds for a moment is tried again after a short wait.
- The backup error message names the game console (F7).
- The "What's new" window shows the version number.

## Build and test

```
dotnet build src/SaveGuard -c Release -p:Deploy=true
dotnet test tests/SaveGuard.Tests
dotnet test tests/SaveGuard.ContractTests
```

- The build needs the game installed. Another Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.
- `SaveGuard.Tests` covers the core with real files on disk. It needs no game.
- `SaveGuard.ContractTests` checks that every game member that the built mod uses exists in the installed game. Run it after each game update.

## Layout

```
src/SaveGuard/
├── src/Core/     Backups, history, restore. No Unity, no game types.
├── src/Game/     The only code that calls the game.
├── src/UI/       Window, guide, texts.
└── Loc/          14 languages
```
