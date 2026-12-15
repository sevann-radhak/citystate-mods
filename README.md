# citystate-mods

Mods for **Citystate Metropolis** (Early Access). One folder per mod, under `mods/`.

## Mods

| Mod | Version | Status | Summary |
|---|---|---|---|
| [City Advisor](mods/CityAdvisor/README.md) | 8.8.1 | In test | Finds public service buildings, explains problems and advises where to build. Read-only. |

## Layout

```
citystate-mods/
├── Directory.Build.props     Shared build settings
├── citystate-mods.sln        All projects
└── mods/
    └── <Mod>/
        ├── README.md         Mod documentation
        ├── src/<Mod>/        Mod code, Loc, icons
        └── tests/<Mod>.Tests/
```

## Releases

Tag format: `<Mod>-v<version>`, for example `CityAdvisor-v8.0.0`.
Each GitHub release attaches only that mod's files.

## Build and test

```
dotnet test citystate-mods.sln
```

Build and deploy commands are in each mod's README.
