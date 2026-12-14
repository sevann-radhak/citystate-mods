# City Advisor

A read-only advisor for Citystate Metropolis. It shows public services, explains problems, and proposes where to build next. It never changes the city.

**Version:** 8 (in test) · **Languages:** 14 · **Tests:** 210

## Features

| Area | What it does |
|---|---|
| Map | One marker per service building, service area lines, 400 m reference rings |
| Panel | Summary, 8 categories, problems with fixes, balance advice, building list and detail |
| Plan | Proposed site for a new building, with cost and cash flow |
| Languages | Follows the game language. English and Spanish are hand-written; others are automatic |

## Controls

| Input | Action |
|---|---|
| Floating icon | Click to open the panel. Drag to move it. |
| F9 | Open or close the panel |
| F6 | Show or hide map markers |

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

Diagnostics go to `Player.log`, prefixed `[Code Mod: City Advisor]`.

## License

To be decided.
