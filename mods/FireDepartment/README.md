# Fire Department

Fires and fire stations for Citystate Metropolis. A building burns, and your nearest station must reach it in time.

**Version:** 1.9.1 · **Languages:** 14 · **License:** MIT

## Why

The game has police, schools and hospitals, but no fire stations. This mod adds the missing service, and a reason to plan it.

## What it does

- **Fire stations.** Services menu, next to the Police Station. A real public service with a lot, staff, costs, budget and capacity. It has its own red brick building with open garages. Free trucks wait in the garages and drive out when a fire starts. Both can be switched off in the options of the mod. Stations built before 1.4 keep their look.
- **Fires.** Homes, shops, offices and factories can burn, with flames, smoke and light on the walls in the evening and at night. More buildings, more fires. A factory burns more often than a shop, and a shop more often than a home. Trash and a low education raise the risk.
- **Public buildings.** Schools, hospitals and police stations can catch fire too. A fire damages them, but they never burn down. You can switch this off in the options of the mod.
- **Official fire stations and fires.** If the game brings its own, the mod pauses its random fires to avoid double fires and asks you. When something new comes later, it asks again. Your trucks keep driving to the fires and drills of this mod.
- **The crew must arrive in time.** The distance, the traffic, the staff and budget of the station and the height of the building decide.
- **A lost home or business burns down.** The lot stays empty for 6 months. Then the game builds there again.
- **Damaged buildings.** A crew that comes late saves the building, but it stays dark and dirty and the land value is lower. The repair takes up to 9 months.
- **Small to extreme fires.** People put out almost half of the fires before anybody calls. A large fire needs two engines and often a ladder truck, an extreme one needs three engines and help from a second station. With too few trucks the work takes longer.
- **Fires can spread.** Only when nobody arrives in time, only to a building that is very near, and not more than three buildings in a row.
- **Fire safety map.** The flame at the top of the maps menu of the game, at the left. Each building is green (safe), yellow (uncertain) or red (at risk), before a fire starts. The panel shows your stations, the fires of the last 12 months and the last fires with the reason of each loss. It hides by itself while you use a tool or a window of the game, and the colors stay.
- **Why this colour.** With the map open, click a building. The panel shows the time of the crew, the main reason for the colour and what to do.
- **Drill on a building.** Start a fire drill at the building that you clicked, when a crew can reach it.
- **Fire drill.** The button is in the panel of the Fire safety map. Your trucks drive to a building and spray water. Nothing is damaged, and the numbers of your city do not change.
- **Fire trucks.** The fire trucks of your station drive to the fire with flashing red and white lights, each truck in its own rhythm, and a siren, spray water until the fire is out and go home. On the way home they take a new fire near them when they are faster than the station. A ladder truck comes to buildings of 7 floors or more. Cars go to the side, wait at the next junction and drive around the trucks at a fire. On the way home the trucks drive like the other cars.
- **A fire you can read.** The ladder rises and sprays from its tip. Smoke is grey, then black, then white when the water wins, and flames break out of the windows. The last truck stays for a while.
- **Big fires do not look alike.** Five looks: slow grey smoke, flames from window to window, a burning roof, a whole wall of flames, or low flames around a factory. The building and the size of the fire decide.
- **Small explosions.** A sudden flame bursts from a window, most of all in factories. You can switch them off with "Explosions at fires" in the options.
- **Fires in the newspaper.** With City Advisor 2.5.0 or newer (optional), the yearly newspaper tells how your fires ended. With City Challenges (optional), it also tells about fires in your landmarks.
- **Fire report card.** Off by default. Turn it on in the options: after each fire a card shows the time of the crew, the result and what to improve.
- **Sounds and alarm.** You hear the fire burn, even before the trucks arrive. A pump and water sound at the fire, and a red lamp over the garage when a crew leaves.
- **Dispatch radio.** The dispatcher and the crews talk during a fire. English voices, made with AI. Off, four volumes and three call settings in the options. New players start with alarms only at 50 %.
- **Effects quality.** Low, Normal or High. It changes only the picture, never the times or the results.
- **Clear messages.** Each fire has an icon above the building and a message that says if the crew will be in time, and why not. One small line below the top bar shows each fire for 6 seconds. It has a colour strip at its left side and flashes once when it is new. It waits while a window or a tool of the game is open, and it stays on the maps. A click moves the camera there.
- **Your difficulty.** Fires: Off, Low, Normal, High or Dynamic. Dynamic gives a good city more work and a city with losses a pause. You can also keep every building: a fire then only damages it. On or off, each one: spreading fires, lower land value after a fire and where no crew can come in time, fire trucks on the roads, their siren, cars that make way, explosions at fires.

## How to start

1. Fires begin in a city with 100 private buildings or more.
2. You have time: the first fire comes 12 months after you install the mod, or 3 months after your first station opens.
3. No fires yet? The panel of the Fire safety map says why: too few buildings, the months until the first fire, or fires are off.
4. Build a station. It opens when it has staff, so your city needs free workers.
5. Start a fire drill in the panel of the Fire safety map to see your crew at work.
6. Open the Fire safety map and look for red and yellow buildings. A second station, more budget or less traffic makes them green.

There is no default key. You can set one for the map in the key settings of the game.

## Numbers

Average serious fires in one month of the game. Small fires that need no crew come on top. Dynamic is between half and two times Normal.

| Private buildings | Low | Normal | High |
|---|---|---|---|
| 500 | 0.06 | 0.14 | 0.35 |
| 2,500 | 0.13 | 0.32 | 0.79 |
| 10,000 | 0.25 | 0.63 | 1.58 |

Up to about this distance one station with full staff and budget saves a building in most cases, calculated with the rules of the mod. Each fire is a little faster or slower, so the map shows the last part as yellow:

| Floors of the building | Free roads | Heavy traffic |
|---|---|---|
| 2 | 1,570 m | 350 m |
| 10 | 2,000 m | 560 m |
| 30 | 2,590 m | 850 m |

One worker serves 30 buildings. A station with too much work is slow.

How many stations? This is the share of fires that take the building in a real city with 59,000 people and 1,084 private buildings, calculated for each building with the traffic of that city:

| Stations | At the best places | At random places |
|---|---|---|
| 0 | 100 % | 100 % |
| 1 | 14 to 22 % | 45 % |
| 2 | 6 to 11 % | 21 to 24 % |
| 4 | 0 % | 10 % |

## What it does not do

- The fire trucks arrive at the calculated time. In a very full street a truck can still touch a car that has no place to go.
- Utilities and parks do not burn. Schools, hospitals and police stations can be damaged, but never burn down.

## Your city is safe

- A save never contains a fire station. The mod saves each station as a police station with a mark, and changes it back when you load the city.
- Without the mod the city opens as always, and your fire stations are police stations. Install the mod again, and they are fire stations again.
- When a game update changes the parts that protect the save, the mod adds no stations until it has an update.
- When the game gets its own fire stations, the mod uses them and adds none.
- An error in the mod never stops a save or a load of the game.
- When the fire stations come from another mod, this mod works with them but does not protect them in your save. Stations that you built with this mod stay protected. A message tells you.

It works by itself. Tested with City Advisor 2.5.0, City Challenges 1.6.0, [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) 1.2.0 and Save Guard 1.1.0 (all optional).

## For mod authors

Facts for Fire Department 1.8.0. Questions are welcome on the Steam Workshop page.

### Shared data, no DLL reference needed

`AppDomain.CurrentDomain.GetData(key)` gives a dictionary by mod ID. The ID of Fire Department is `fc531809ebd042f5a881af1f8d3bb7b8`.

| Key | Value |
|---|---|
| `citystate.fleet.v1` | `Func<int stationLot, IList<IDictionary<string, object>>>`: id, station, type, name, state, x, y, z, heading, speed, destination |
| `citystate.fleet.route.v1` | `Func<int stationLot, int id, float[]>`: x, y, z of the way ahead, one point every 8 m |
| `citystate.fleet.total.v1` | `Func<int stationLot, int>` |
| `citystate.lot.v1` | `Func<int lotIndex, IDictionary<string, object>>`: state (burning, damaged or held), months, landValue, text |
| `citystate.events.v1` | `Func<int firstMonth, int lastMonth, IList<IDictionary<string, object>>>`: the fire news of one year, at most 3 lines. Each line: month (int, `World.totalMonths`), text (string, up to 120 letters), weight (int, 1 to 3), kind ("fire"). A year is 12 months, and the mod keeps the fires of 24 months. An empty list while the year is not over |

### Protected landmarks: read, not offered

Another mod can offer `citystate.keep.v1`: `IDictionary<string, Func<int, bool>>`, mod ID to "is lot index N protected". Fire Department reads it at each use. A protected lot is never lost: a fire there ends as damaged, with at most 0.70 damage. Without the key nothing changes. A wrong type, no key, or a function that throws counts as not protected.

The option "Fires in your landmarks" in the options of this mod is shown only when another mod offers the key. Off: no fire starts or burns on a protected lot.

### Saves, fire service, map and keys

- The looks, the explosions and the sounds never change damage, times or saves.
- A station is saved as a police lot with a style ID that starts with the mod ID, so a city opens without the mod. After the load it is a fire station again. If the fire service is not complete at the load, it stays a police station for that session and keeps its style ID: the next load changes it back.
- Fire stations are a building family of the Fire service. If another mod adds one first, Fire Department adds no button and uses that family.
- Random fires pause when the Fire family has a style without a mod mark, or when the game has new class or list names with fire, burn, blaze, disaster or incident.
- The mod changes no lot when the game has other numbers for police and fire.
- The Fire safety map uses the overlay indicator value 9120.
- The fire message line is one line below the top bar. It hides while a game window or tool is open, not on the maps or the building panel.
- One key for the map, not set by default.

### Harmony patches

- `DataConverter.PackLots`, `DataManager.RebuildLots`
- `SGModManager.BuildVanillaIDs`, `VPIGCatalog.Build`, `MainInterface.ServiceIcon`
- `Overlays.GetBuildingBar`, `LotUtils.UpdateRealtimeStats`
- `TrafficManager.IsLaneClear`, `Economy.DevelopLot`
- `VPIGBuildingRecordBuilder.ResolveColor` and `ResolveWeathering`
- `LotBuilding.PickStyles`, `GetSubSet`, `BuildParkingFence`
- `LotParking.ReadParkingTiles`, `DesignSurfaceParking`
- `VPIGPropManager.Register`
- `Metropolis_Camera.HandleScrollWheelZoom`, `HandlePan`

A tip: the game does not zoom or drag the camera while the pointer is on a screen image that takes the mouse. The last two patches let the fire icons pass it.

### Tests with mods of other authors

1.8.0 is not tested with mods of other authors yet. Earlier tests:

- 25 Dec 2026, Fire Department 1.3.2 with Fire It 0.25.1, in both load orders: the fire button stayed, and the stations stayed fire stations after save, load and restart, and after Fire It was removed.
- 25 Dec 2026, Fire Department 1.3.2 with City Policies & Laws 2.4.1 and Civic Buildings (version not recorded), Fire Department loaded first: the fire button stayed, two places more to the right, and stations stayed after save and load. Restart was not tested.

## Build and test

```
dotnet build src/FireDepartment -c Release -p:Deploy=true
dotnet test tests/FireDepartment.Tests
dotnet test tests/FireDepartment.ContractTests
```

- The build needs the game installed. Another Steam library: add `-p:GameDir="D:\SteamLibrary\steamapps\common\Citystate Metropolis"`.
- `FireDepartment.Tests` covers the rules and the texts. It needs no game.
- `FireDepartment.ContractTests` checks that every game member that the built mod uses exists in the installed game. Run it after each game update.
- `tools/icons.py` makes the icons. `tools/blast_atlas.py` makes the picture of the explosion.

## Layout

```
src/FireDepartment/
├── src/Core/     Rules, schedule, history. No Unity, no game types.
├── src/Game/     Stations, saves, fires, smoke and light. The code that calls the game.
├── src/UI/       Map, panel, messages, guide, options.
├── Images/       Icons, the pictures of the guide and the picture of the explosion
├── Vehicles/     Models of the fire trucks (engine, ladder)
├── Sounds/       Sounds at the fire, see SOUNDS.md
└── Loc/          14 languages
```
