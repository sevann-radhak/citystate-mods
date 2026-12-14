# citystate-mods

Mods for **Citystate Metropolis** (Early Access). Each mod lives in its own folder.

## Mods

| Mod | Folder | Status | What it does |
|---|---|---|---|
| Service Finder | `ServiceFinder/` | v7 (in test) | Finds every public service building, shows its status on the map, explains problems and plans where to build next. |

## Service Finder

A read-only helper: the mod never spends money or changes the city. It only reads game data.

### Open and use

- **Floating icon**: click it to open the panel. Drag it anywhere. Near the bottom bar it snaps into place.
  The red badge on the icon shows the number of critical problems.
- **F9**: open or close the panel.
- **F6**: show or hide the map markers (off by default).
- The panel and markers hide by themselves while another game tool or menu is open (roads, zoning,
  budget, stats, overlays), and come back when it closes.

### Panel

- **Summary**: building count, critical problems, warnings and the total monthly cost.
- **Category cards**: Education, Health, Security, Energy, Water, Waste, Parks, Transport.
  Each card shows count, cost, usage and problems. Click a card to filter everything by it.
- **Sub-type chips** (multi-select) where the game has native sub-types:
  Education (Primary, Secondary, University), Security, Waste (Landfill, Recycling).
- **Problems tab**: one card per problem group, with cause and fix. A "Do first" line at the top
  shows the problem that affects the most residents.
- **Buildings tab**: every service building. Sort by usage, cost, trend or name. Filter by all,
  problems, full or closed. "Go" moves the camera to the building and opens the game's inspector.
- **Building detail**: users, workers, funding, design yield, the problem and its fix,
  the usage trend (last 6 months) and the cost per user.
- One filter drives everything: header, tab counts, list, markers and rings always agree.

### Map

- **Markers**: one per building, with the category icon, a status ring (game colours),
  a name label and usage. Markers under the panel are hidden.
- **Service area** of the selected building: lines to the lots it really serves (game assignment data),
  with served count, average and farthest distance, and the lots beyond 400 m.
- **400 m rings**: a soft reference area around each building. Strength is adjustable.
  The game has no fixed radius; 400 m is where the distance cost starts.
- **Plan** (on coverage problem cards): shows the homes without the service, a proposed site and a
  preview ring. The site is chosen to cover the most demand within 400 m (greedy maximum coverage).
  The card explains why, the distance before and after, and recommends the building:
  capacity, workers, blocks and monthly cost, from the game's own formulas.

### Data kept by the mod

- Usage history (6 monthly samples per building) is saved with the city (`history.json`),
  for trends and "full in ~N months".

### Settings

In the game's mod settings and in the panel's gear window:
markers, labels, marker size, rings, ring strength, language, reset icon position.

### Languages

Texts follow the game language, or a language picked in the gear window.
All 14 game languages are included. English and Spanish are written by hand; the others are
automatic translations. Building type names come from the game, in the game language.

## Structure

```
citystate-mods/
├── README.md
├── .gitignore
├── ServiceFinder/
│   ├── ServiceFinder.csproj     Mod build (netstandard2.1, C# 9)
│   ├── icon.png                 Floating icon
│   ├── Icons/                   Solid category icons (education, health, security)
│   ├── Loc/                     One JSON file per game language
│   └── src/
│       ├── Core/                Pure C#, no game types (unit tested)
│       │   ├── Domain/          Categories, sub-types, snapshots, diagnosis, usage
│       │   ├── Rules/           One class per diagnosis rule, and the engine
│       │   ├── Analysis/        Analyzer, grouping, view filter, sort, history, trends, cost
│       │   ├── Coverage/        Service needs, gaps, catchments, site planner, building advice
│       │   └── Localization/    Text keys, formatter, Loc JSON parser, language catalog
│       ├── Game/                The only code that touches game types (reader, busy state, texts, history file)
│       ├── UI/                  Panel, settings window, map markers, rings, floating icon, palette
│       └── ServiceFinderMod.cs  Composition root and wiring
└── ServiceFinder.Tests/         Unit tests for Core and the Loc files (xUnit, net8.0)
```

Developer notes and specs are in `docs/` (git-ignored, not published).

## Build and deploy (Windows)

```
cd ServiceFinder
dotnet build -c Release -p:Deploy=true
```

Other Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.

Deploy copies `ServiceFinder.dll`, `icon.png`, `Icons\` and `Loc\` to
`%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Mods\Service Finder`.
Code mods load only at game start: restart the game after a deploy.

## Test

```
cd ServiceFinder.Tests
dotnet test
```

The tests use no game DLLs. They cover the rules, grouping, filters, sorting, trends, coverage,
site planning, building advice, number formatting, the Loc parser, and check that every
`Loc/*.json` file has the same keys and placeholders as English.

## Adding a language

1. Copy `Loc/English.json` to `Loc/<Game language name>.json`.
2. Translate every `text`. Keep the keys and the `{0}`, `{1}` placeholders.
3. Add the name to `LanguageCatalog.Languages` and its culture to `LanguageCatalog.CultureFor`.
4. Run `dotnet test`.

## Troubleshooting

The mod writes one-line diagnostics to the game's `Player.log`
(`%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Player.log`), prefixed
`[Code Mod: Service Finder]`: language source, rings, F6 state and icon sources.

## License

To be decided.
