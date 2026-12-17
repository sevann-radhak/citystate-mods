# City Advisor

A read-only advisor for Citystate Metropolis. It shows public services, explains problems, and proposes where to build next. It never changes the city.

**Version:** 1.2.0 · **Languages:** 14 · **Tests:** 706 · **License:** MIT

## Features

| Area | What it does |
|---|---|
| Map | One marker per service building, service area lines, 400 m reference rings |
| Map layers | Transport filter: bus lines in the game colours, stops and moving buses. Nature filter: nature sources, park buildings (the game's Park lots) and homes with low nature (orange: low, yellow: fair; larger when the camera is far). Each layer can be turned off in the options |
| Vehicles | A small icon on each vehicle of the filter's fleet: buses (Transport), garbage trucks (Waste), ambulances (Health), police (Security), school buses (Education). It follows the vehicle. Hover: type, building or line, state. Every fleet is on in its filter by default; parked vehicles and the view of all: options. The detail shows "Vehicles: 5 (3 on the road, 2 parked)" and "Show vehicles" |
| Vehicle card | Click a vehicle icon: state, speed, owner, bus line (or "Going back to the depot" for a bus without a line) and destination ("Landfill #2 · 620 m away"). "Go to destination" moves the camera and puts a "Destination" ring on the building. "Show route" draws the route still ahead of the vehicle. "Follow" keeps the camera on it. A bus on its line has no destination or route buttons: the line is on the map |
| Vehicle list | Buildings tab: under the selected depot or service building, "Vehicles on the road (N)" with state, speed and line or distance. "Hide" / "View" closes and opens it. Click a row to open the vehicle card |
| City tab | Next star goals with the game's advice, finances (cash, debt, loan room, costs, taxes), city pulse |
| Goal plans | Click a goal that is not met: a short plan with the numbers of your city now (taxes, income classes, schools, debt, pulse). The first goal not met starts open |
| Staff first | A building with few workers is a staff problem: the card says to fill the jobs first and never offers EXPAND while it would end up as wasted money |
| The plan pin stays while you build | When you open a game build tool from a plan, the pin and ring stay on the map; the panel and markers hide. Menus, loading and confirmation screens hide the pin too, and the plan closes when you build the service near it |
| Wasted money on the all-alerts map | The "All on the map" button also marks the buildings the game flags as wasted money, with a legend row |
| Game version check | At each city load the mod checks the game's lists it reads. If a game update changes them, only the affected part switches off and the panel says which; a normal city shows nothing |
| Crime causes per area | Buildings with low security are grouped by area. Each area has a short card: the main cause, up to three numbered steps with how much crime each takes away (about). A step that needs a new school or police station has a Plan button. Replaces the generic security alert card |
| Relief plan for full buildings | A full building at its maximum size gets a Plan: a new building near its homes, with the users that move, the usage before and after, and the lots it covers |
| Money check on every suggestion | Every card with a building says its price, how it is paid (cash, automatic loan, not possible) and how the monthly balance changes; the same for EXPAND, budget raises and tax cuts |
| Trends of residents and money | Residents of the last 30 days next to the population; arrows on tax income, service costs and the monthly balance (the mod saves one sample a month in the city history) |
| All city alerts on the map | One button shows the homes of every city alert, one colour per alert, with a legend; the way back restores the map exactly |
| Panel | Summary, 8 categories, problems with fixes, balance advice, building list and detail |
| Levels | Four levels on each card: OK (green), Watch (yellow, not a problem yet), Warning (orange), Critical (red). Networks: watch from 80 % or critical within 6 months, warning from 90 %, critical from 96 %. Buildings: watch from 80 % or full within 6 months, warning from 95 % ("nearly full"), from 100 % ("full") or within 3 months, critical from 120 % ("saturated"). A service building or a network much larger than its use gets a "wasted money" warning (the game's Expenses alert). Buses: 85 / 95 / above 105 % |
| Health of homes | Homes at risk of the game's "poor healthcare" alert, with the game limit, the main causes in points and a fix. Health filter shows them on the map. "Show homes" (or "Go to the home" for one) chooses the filter, moves the camera and puts a pulsing ring on each home (red critical, orange warning, yellow watch; "Affected home" label on a single one) |
| Game alerts | The game's alerts have real cards at the game's level: unemployment (jobs needed, sectors that ask for land, or the tax cut that gives jobs), businesses without workers, low land value (weakest part and fix), parking, no access or route, flood. The homes are marked on the map |
| Plan | Proposed site for a new building, with cost and cash flow. The site ring closes with another selection, filter, tab, map icon or F6 off. It stays while a game build tool is open |
| Options | Gear of the panel: language, ring strength, text size (- / + / reset), map layers, icon place, reset all |
| Welcome tour | Shown once at the first city: 5 short steps, Next / Back / Skip. Open it again from the gear |
| Languages | Follows the game language. English and Spanish are hand-written; others are automatic and say so on their language button in the options |

## Controls

| Input | Action |
|---|---|
| Floating icon | Click to open the panel. Drag to move it. |
| F9 | Open or close the panel (the texts show your own keys if you change them in the game's Input settings) |
| F6 | Show or hide everything the mod draws on the map. On again: only what the filters and "Keep filter" give. The panel button "Show/Hide (F6)" does the same |

The panel and markers hide while another game menu is open, and when the game UI is hidden (U).
Escape and a right click without dragging the camera clear the mod's selection first; with nothing to clear, Escape opens the game menu as usual.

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

Tests need no game files. They cover rules, filters, balance, planning, and every `Loc/*.json` file.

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
