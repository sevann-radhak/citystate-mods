# citystate-mods

Mods for **Citystate Metropolis** (Early Access). Each mod lives in its own folder.

## Mods

| Mod | Folder | Status | What it does |
|---|---|---|---|
| City Advisor | `CityAdvisor/` | v8 (in test) | Finds every public service building, shows its status on the map, explains problems and advises a new building only when the city needs one. |

## City Advisor

A read-only helper: the mod never spends money or changes the city. It only reads game data.

### Open and use

- **Floating icon**: click it to open the panel. Drag it anywhere. Near the bottom bar it snaps into place.
  The red badge on the icon shows the number of problems, the same as the Problems tab without a filter.
- **F9**: open or close the panel.
- **F6**: show or hide the map markers (off by default).
- The panel and markers hide by themselves while another game tool or menu is open (roads, zoning,
  budget, stats, overlays), and come back when it closes.

### Panel

- **Summary**: building count, critical problems, warnings, monthly cost, workers and vacant jobs.
  All of them follow the filter. "Critical" and "warning" count buildings; the Problems tab counts problems, and one
  problem can have several buildings. A building can have more workers than jobs: the game hires whole households.
  Missing and extra workers appear only when there are some. The (?) signs explain the workers and the cost.
- **Category cards**: Education, Health, Security, Energy, Water, Waste, Parks, Transport.
  Each card shows count, cost, usage and problems. Click one or more cards to filter everything by them:
  a chosen card has a frame and a check mark.
- **Sub-type chips** (multi-select, while one category is chosen) where the game has native sub-types:
  Education (Primary, Secondary, University), Security, Waste (Landfill, Recycling).
- **Problems tab**: one card per problem, with cause and fix. A "Do first" line at the top
  repeats the first card. Order: severity, then impact (whole city, danger, social stability, economy, comfort),
  then the number of homes affected. The weights are in `Core/Analysis/ImpactRules.cs`.
- **Balance cards**, one at most per service type (schools, hospital, police, and fire when the city has a station):
  - *No working service*: open, staff or finish what exists; build only when there is nothing.
  - *More users than places*: fill the jobs, improve or expand first; build only when that is not enough.
  - *Much larger than its users*: lower its budget, and do not build more of it.
  - *Not needed yet*: information, while the city is below the population from which the game asks for the service
    (3,500 elementary, 12,000 high school, 15,000 health).
- **Buildings tab**: every service building. Sort by usage, cost, trend or name. Filter by all,
  problems, full or closed. "Go" moves the camera to the building and opens the game's inspector.
- **Building detail**: users, workers and vacant jobs, funding, design yield, the problem and its fix,
  the usage trend (last 6 months) and the cost per user.
- One filter drives everything: header, tab counts, list, markers and rings always agree.
- **Keep on the map**: with the panel closed, F6 normally shows every building. Keep the filter, and F6 shows only the
  chosen categories. It follows later filter changes, and is saved. "Clear filter" ends it.

### Map

- **Markers**: one per building, with the category icon, a status ring (game colours),
  a name label and usage. Markers under the panel are hidden.
- **Service area** of the selected building: lines to the lots it really serves (game assignment data),
  with served count, average and farthest distance, and the lots beyond 400 m.
- **400 m rings**: a soft reference area around each building. Strength is adjustable.
  The game has no fixed radius; 400 m is where the distance cost starts.
- **Plan** (only on a card that advises a new building): shows the homes without places, a proposed site and a
  preview ring. The site is chosen to cover the most demand within 400 m (greedy maximum coverage).
  The card explains why, the distance before and after, the size (the missing places, with no extra),
  the monthly cost, and the cash flow before and after.
  Before it proposes a building, the mod repeats the game's own assignment of homes. If the game would then show
  a "too large" or an "overload" alert, the proposal gets smaller, or becomes "expand" or "do not build now".
- A home beyond 400 m still has its service: the building detail shows how many there are, as information.

### Data kept by the mod

- Usage history (6 monthly samples per building) is saved with the city (`history.json`),
  for trends and "first full in ~N months".

### Update from Service Finder

City Advisor is the new name of Service Finder. At the first start it copies the old settings, and reads the old
usage history of each city. It deletes nothing. Delete the folder `Mods\Service Finder` by hand, so the game
does not load two copies. Until then the panel shows a notice.

### Settings

In the game's mod settings and in the panel's gear window:
markers, labels, marker size, rings, ring strength, language, reset icon position.

### Languages

Texts follow the game language, or a language picked in the gear window.
All 14 game languages are included. English and Spanish are written by hand; the others are
automatic translations. Building type names come from the game, in the game language.

## Structure

```
citystate-mods/mods/CityAdvisor/
├── README.md
├── src/CityAdvisor/
│   ├── CityAdvisor.csproj       Mod build (netstandard2.1, C# 9)
│   ├── icon.png                 Floating icon
│   ├── Icons/                   Solid category icons (education, health, security)
│   ├── Loc/                     One JSON file per game language
│   └── src/
│       ├── Core/                Pure C#, no game types (unit tested)
│       │   ├── Domain/          Categories, sub-types, snapshots, diagnosis, usage
│       │   ├── Rules/           One class per diagnosis rule, and the engine
│       │   ├── Analysis/        Analyzer, grouping, view filter, sort, history, trends, cost
│       │   ├── Coverage/        Service needs, catchments, site planner, building size
│       │   ├── Planning/        Balance per service type, game limits, forecast, city stage, build gate
│       │   ├── Advice/          IAdvisor, the advice cards and the services advisor
│       │   ├── Migration/       Settings and history from the mod's old name
│       │   └── Localization/    Text keys, formatter, Loc JSON parser, language catalog
│       ├── Game/                The only code that touches game types (reader, busy state, texts, history file)
│       ├── UI/                  Panel, settings window, map markers, rings, floating icon, palette
│       └── CityAdvisorMod.cs    Composition root and wiring
└── tests/CityAdvisor.Tests/     Unit tests for Core and the Loc files (xUnit, net8.0)
```

Developer notes and specs are in `docs/` (git-ignored, not published).

## Build and deploy (Windows)

```
cd mods/CityAdvisor/src/CityAdvisor
dotnet build -c Release -p:Deploy=true
```

Other Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.

Deploy copies `CityAdvisor.dll`, `icon.png`, `Icons\` and `Loc\` to
`%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Mods\City Advisor`.
Code mods load only at game start: restart the game after a deploy.

## Test

```
cd mods/CityAdvisor/tests/CityAdvisor.Tests
dotnet test
```

The tests use no game DLLs. They cover the rules, grouping, filters, sorting, trends, the balance
per service type, the build gate and its forecast, site planning, the migration, number formatting, the Loc parser, and check that every
`Loc/*.json` file has the same keys and placeholders as English.

## Adding a language

1. Copy `Loc/English.json` to `Loc/<Game language name>.json`.
2. Translate every `text`. Keep the keys and the `{0}`, `{1}` placeholders.
3. Add the name to `LanguageCatalog.Languages` and its culture to `LanguageCatalog.CultureFor`.
4. Run `dotnet test`.

## Troubleshooting

The mod writes one-line diagnostics to the game's `Player.log`
(`%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Player.log`), prefixed
`[Code Mod: City Advisor]`: language source, migration, rings, F6 state and icon sources.

## License

To be decided.
