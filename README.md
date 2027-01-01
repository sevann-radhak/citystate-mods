# citystate-mods

Mods for **Citystate Metropolis** (Early Access). One folder per mod, under `mods/`.

## Mods

| Mod | Version | Status | Summary |
|---|---|---|---|
| [City Advisor](mods/CityAdvisor/README.md) | 2.7.0 | [On Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856881019) | Finds public service buildings, explains problems, shows why homes and businesses do not grow, tells the story of each household, follows service vehicles, advises where to build and where to zone, lists your parks with what each one needs, guides you step by step to fix a bus line, shows the ferry and cable car lines of City Transit, your medals and monuments of City Challenges and the private schools on the map, and writes a yearly newspaper of your city. Read-only. |
| [Save Guard](mods/SaveGuard/README.md) | 1.2.0 | [On Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3861356199) | Automatic backups of every city, kept for days, restored in two clicks. |
| [Fire Department](mods/FireDepartment/README.md) | 1.9.1 | [On Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3861396708) | Fires that grow and spread, fire stations, fire trucks in the traffic, fire drills, and a map that shows the danger before a fire and why. |
| [City Challenges](mods/CityChallenges/README.md) | 1.8.0 | [On Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3863325003) | Medals for your city (32 challenges with bronze, silver and gold), mayor levels, city paths, six monuments, two of them world wonders, six landmark buildings, life around each of them and a chronicle of your city. |
| City Transit | 2.4.0 | [On Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) | Passenger ferries and cable cars that your residents really use to go to work. Seven boats with a hovercraft, three cable car styles, lines with several stops, and a change on foot between a ferry and a cable car. |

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
