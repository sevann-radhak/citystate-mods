# citystate-mods

Mods for **Citystate Metropolis** (Early Access). One folder per mod, under `mods/`.

## Mods

| Mod | Version | Status | Summary |
|---|---|---|---|
| [City Advisor](mods/CityAdvisor/README.md) | 1.8.1 | On Steam Workshop | Finds public service buildings, explains problems, shows why homes and businesses do not grow, follows service vehicles, and advises where to build. Read-only. |
| [Save Guard](mods/SaveGuard/README.md) | 1.0.1 | On Steam Workshop | Automatic backups of every city, kept for days, restored in two clicks. |
| [Fire Department](mods/FireDepartment/README.md) | 1.3.2 | On Steam Workshop | Fires that grow and spread, fire stations, fire trucks in the traffic, fire drills and a map that shows the danger before a fire. |

## Layout

```
citystate-mods/
├── Directory.Build.props     Shared build settings
├── citystate-mods.slnx       All projects (needs .NET SDK 9.0.200 or later)
└── mods/
    └── <Mod>/
        ├── README.md         Mod documentation
        ├── src/<Mod>/        Mod code, Loc, icons
        └── tests/<Mod>.Tests/
```

## Releases

Tag format: `<Mod>-v<version>`, for example `CityAdvisor-v1.0.0`.
Each GitHub release attaches only that mod's files.

## Build and test

```
dotnet test citystate-mods.slnx
```

Build and deploy commands are in each mod's README.

## License

MIT. See [LICENSE](LICENSE).
