# citystate-mods

Mods for **Citystate Metropolis**. Each mod lives in its own folder.

## Mods

| Mod | Folder | Status | What it does |
|---|---|---|---|
| Service Finder | `ServiceFinder/` | v3 (localization and clean architecture) | Shows public service buildings on the map, with status, problems, causes and suggested fixes. |

## Service Finder

- **F6**: show or hide the map markers (off by default).
- **F9** or the toolbar button: open the panel.
- Problems tab: one card per problem group, with cause and fix.
- Buildings tab: every service building, most urgent first.
- Texts follow the game language, live. English and Spanish are written by hand. Other languages are automatic translations.
- The mod never spends money or changes the city. It only reads data.

Documentation for developers is in `docs/` (not published).

## Structure

```
citystate-mods/
├── README.md
├── .gitignore
└── ServiceFinder/
    ├── ServiceFinder.csproj     Mod build (netstandard2.1)
    ├── icon.png
    ├── Loc/                     One JSON file per game language
    └── src/
        ├── Core/                Pure C#: domain, rules, grouping, localization keys
        │   ├── Domain/          Categories, snapshots, diagnosis, usage
        │   ├── Rules/           One class per diagnosis rule, and the engine
        │   ├── Analysis/        Analyzer, grouping, panel queries
        │   └── Localization/    Text keys, formatter, language catalog
        ├── Game/                The only code that touches game types
        ├── UI/                  Panel, map markers, palette, sprites
        └── ServiceFinderMod.cs  Composition root and wiring
ServiceFinder.Tests/            Unit tests for Core and the Loc files (xUnit)
```

## Build and deploy (Windows)

```
cd ServiceFinder
dotnet build -c Release -p:Deploy=true
```

Other Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.

Deploy copies `ServiceFinder.dll`, `icon.png` and `Loc\` to the game's Mods folder.

## Test

```
cd ServiceFinder.Tests
dotnet test
```

The tests use no game DLLs. They check the rules, grouping, number formatting, and that every
`Loc/*.json` file has the same keys and placeholders as English.

## Adding a language

1. Copy `Loc/English.json` to `Loc/<Game language name>.json`.
2. Translate every `text`. Keep the keys and the `{0}`, `{1}` placeholders.
3. Add the name to `LanguageCatalog.Languages` and its culture to `LanguageCatalog.CultureFor`.
4. Run `dotnet test`.

## License

To be decided.
