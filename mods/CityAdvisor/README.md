# City Advisor

A read-only advisor for Citystate Metropolis. It shows public services, explains problems, and proposes where to build next. It never changes the city.

**Version:** 8.8.1 (in test) · **Languages:** 14 · **Tests:** 478

## Features

| Area | What it does |
|---|---|
| Map | One marker per service building, service area lines, 400 m reference rings |
| Map layers | Transport filter: bus lines in the game colours, stops and moving buses. Nature filter: nature sources and homes with low nature (orange: low, yellow: fair; larger when the camera is far). Each layer can be turned off in the options |
| Vehicles | A small icon on each vehicle of the filter's fleet: buses (Transport), garbage trucks (Waste), ambulances (Health), police (Security), school buses (Education). It follows the vehicle. Hover: type, building or line, state. Every fleet is on in its filter by default; parked vehicles and the view of all: options. The detail shows "Vehicles: 5 (3 on the road, 2 parked)" and "Show vehicles" |
| Vehicle card | Click a vehicle icon: state, speed, owner, bus line (or "Going back to the depot" for a bus without a line) and destination ("Landfill #2 · 620 m away"). "Go to destination" moves the camera and puts a "Destination" ring on the building. "Show route" draws the route still ahead of the vehicle. "Follow" keeps the camera on it. A bus on its line has no destination or route buttons: the line is on the map |
| Vehicle list | Buildings tab: under the selected depot or service building, "Vehicles on the road (N)" with state, speed and line or distance. "Hide" / "View" closes and opens it. Click a row to open the vehicle card |
| Panel | Summary, 8 categories, problems with fixes, balance advice, building list and detail |
| Levels | Four levels on each card: OK (green), Watch (yellow, not a problem yet), Warning (orange), Critical (red). Networks: watch from 80 % or critical within 6 months, warning from 90 %, critical from 96 %. Buildings: watch from 80 % or full within 6 months, warning from 95 % or within 3 months, critical from 120 %. Buses: 85 / 95 / above 105 % |
| Health of homes | Homes at risk of the game's "poor healthcare" alert, with the game limit, the main causes in points and a fix. Health filter shows them on the map. "Show homes" (or "Go to the home" for one) chooses the filter, moves the camera and puts a pulsing ring on each home (red critical, orange warning, yellow watch; "Affected home" label on a single one) |
| Game alerts | A card is never better than the game's own alerts. Alerts without a card of the mod are listed on one card |
| Plan | Proposed site for a new building, with cost and cash flow. The site ring closes with another selection, filter, tab, map icon, game tool or F6 off |
| Options | Gear of the panel: language, ring strength, text size (- / + / reset), map layers, icon place, reset all |
| Languages | Follows the game language. English and Spanish are hand-written; others are automatic |

## Controls

| Input | Action |
|---|---|
| Floating icon | Click to open the panel. Drag to move it. |
| F9 | Open or close the panel |
| F6 | Show or hide everything the mod draws on the map. On again: only what the filters and "Keep filter" give. The panel button "Show/Hide (F6)" does the same |

The panel and markers hide while another game menu is open.

## Build and deploy (Windows)

```
cd mods\CityAdvisor\src\CityAdvisor
dotnet build -c Release -p:Deploy=true
```

Output goes to `%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Mods\City Advisor`.
Restart the game after each deploy. For another Steam library, add `-p:GameDir="D:\...\Citystate Metropolis"`.

## Test

```
cd mods\CityAdvisor\tests\CityAdvisor.Tests
dotnet test
```

Tests need no game files. They cover rules, filters, balance, planning, migration, and every `Loc/*.json` file.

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
└── tests/CityAdvisor.Tests/
```

## Upgrading from Service Finder

Delete `Mods\Service Finder` by hand, so the game loads one copy. The mod copies the old settings and usage history on first start, and deletes nothing.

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

To be decided.
