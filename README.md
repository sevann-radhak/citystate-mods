# citystate-mods

Mods for **Citystate Metropolis** (Early Access). Each mod lives in its own folder under `mods/`.

## Mods

| Mod | Folder | Version | Status | What it does |
|---|---|---|---|---|
| City Advisor | [`mods/CityAdvisor/`](mods/CityAdvisor/README.md) | 8 (tag `CityAdvisor-v8.0.0`) | In test | Finds every public service building, shows its status on the map, explains problems and advises a new building only when the city needs one. |

## Layout

```
citystate-mods/
├── README.md                 This index
├── .gitignore
├── Directory.Build.props     Shared build settings (game folder, C# version, nullable)
├── citystate-mods.sln        All mods and tests in one solution
└── mods/
    └── CityAdvisor/
        ├── README.md         Mod documentation: use, build, test, languages
        ├── src/CityAdvisor/  Mod project (csproj, src, Loc, Icons)
        └── tests/CityAdvisor.Tests/
```

Each new mod goes in `mods/<Name>/` with its own `README.md`, `src/` and `tests/`.

## Releases

Each mod has its own version tag, named `<Mod>-v<version>`, for example `CityAdvisor-v8.0.0`.
A release on GitHub attaches only the files of that mod. Players download the built mod, not the source.

## Build and test

Each mod's README has its build and test commands. From the repo root you can also run:

```
dotnet test citystate-mods.sln
```
