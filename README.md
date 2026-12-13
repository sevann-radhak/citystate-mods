# citystate-mods

A collection of mods for **Citystate Metropolis**. Each mod lives in its own folder.

## Mods

| Mod | Folder | Status | What it does |
|---|---|---|---|
| Service Finder | `ServiceFinder/` | In development (v2) | Shows public service buildings on the map, with status, problems, causes and suggested fixes. |

## Service Finder

Shows public service buildings on the map. A panel lists cards, problems, causes and solutions.

### Features

- **F6**: show or hide the map markers (on by default).
- **F9** or the toolbar button: open the panel.
- Each marker shows the service icon, a status ring and a name with usage in %.
- Status colors: blue (low use), green (good), gold (almost full), red (over capacity), grey (closed or not built).
- **Go to building**: the camera moves to the building and opens the game inspector.
- The panel has 8 categories (Education, Health, Security, Energy, Water, Waste, Parks, Transport), a problem list and a building list.

### Benefits

- See at a glance which services fail or are over capacity.
- Each problem includes its cause and a suggested fix.
- It does not spend money or change the city. It only reads data.
- No Harmony patches, so less risk of breaking other mods.

### Installation

1. Build with the .NET SDK (Windows):

   ```
   cd ServiceFinder
   dotnet build -c Release -p:Deploy=true
   ```

2. The build copies `ServiceFinder.dll` and `icon.png` to the game mods folder:

   `C:\Users\<user>\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Mods\Service Finder\`

   If your game is in another Steam path, add `-p:GameDir="<path to the game>"`.

3. Close the game completely and start it again. Code mods load only at startup.

### Quick test

1. **F6**: you see name markers on the buildings.
2. **F9**: the panel opens on the **Problems** tab.
3. Click a card (for example **Education**): the map shows only that category. Click it again to clear the filter.
4. In **Problems**, click **View** and then **Go**.
5. If something fails: **F7** (mod console), filter for "Service Finder", and copy the text.

### Diagnosis rules

Each building gets the first rule that matches:

1. Under construction or empty: informational.
2. Abandoned: critical.
3. Closed: bankruptcy, no road, flooded or switched off (critical).
4. No workers: critical.
5. Above 105 % usage: critical (expand or build another nearby).
6. 95 % usage or more: warning.
7. Fewer than 80 % of the jobs filled: warning.

Power, water and waste networks: a city-wide problem if they reach 95 %.

### Performance

- Buildings are read at most once every 2 seconds, and only when the city changes.

### Ideas for later phases

- Service radius around each building.
- Alerts when a service goes above 95 %.

## Structure

```
citystate-mods/
├── README.md
├── docs/                   # Local notes, not published (see .gitignore)
└── ServiceFinder/
    ├── Mod.cs              # Mod entry point, events, settings
    ├── ServiceData.cs      # Building scan and diagnosis
    ├── MapMarkers.cs       # Map markers
    ├── ServicePanel.cs     # Panel window
    ├── UiSprites.cs        # Procedurally generated icons
    └── ServiceFinder.csproj
```

## Requirements

- Citystate Metropolis (Steam).
- .NET SDK 8 or later (build only).

## License

To be decided.
