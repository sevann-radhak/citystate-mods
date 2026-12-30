---
name: mods-in-sync
description: Use at the start of a design, before writing code, and before a release of ANY mod in this repo (City Advisor, Save Guard, Fire Department, City Challenges and every new mod). Checks which other mods the change touches and keeps the shared data between mods in step, with City Advisor first.
---

# All mods: keep them in sync

Owner rule (2026-12-28). My mods understand each other. None needs another one. It applies to every change that touches or influences another mod, above all City Advisor, which reads the most from the others.

## When to use it

1. At the start of a design.
2. Before code.
3. Before a release, together with `mod-release-tutorials`.

## Rules

- Every mod is optional and works alone. No mod references the assembly of another, and none declares a dependency.
- Without the other mod, nothing about it is shown: no title, no text, no setting, no empty block. "What's new" may name my
  optional mod when the feature needs it.
- Mods share data only through `AppDomain.CurrentDomain.GetData` / `SetData`, with .NET types only.
- The mod that owns a fact publishes it. No mod reads the save files of another mod.
- A value that is not known has no field. Never send 0 or an empty text for "unknown".
- Released fields keep their documented value: `citystate.fleet.v1` always sends its 11 fields, and uses 0 for a bad speed.
- A new field can be added to a slot. A change of meaning or of a type gets a new slot (`.v2`); the old one stays.
- Publisher: in a slot with one entry for each mod, change only its own entry (`citystate.advisor.alerts.v1` is one single
  function, without entries). Make a new copy at each call, never throw, no work each frame.
- Reader: look the slot up at each use (load order does not matter), ignore unknown fields and values, and go on without the data when a publisher fails. Today: the fleet
  and transit readers keep the last good data for 3 failures in a row; the lot reader ignores a mod after 3 failures until
  another city is loaded.
- Texts that a mod sends are in the language of the game. Game texts do not promote other mods.

## What changes, which mod it can touch, what to do

| What changes | Can touch | What to do |
|---|---|---|
| A new thing the player builds, buys or runs (building, vehicle, line, station) | City Advisor (lists, map, cards, advice) | Publish it, or agree that City Advisor does not show it. A new kind or `mode` needs a reader that accepts it, released first or the same day. Example: City Advisor 2.5.0 drops every `mode` that is not `"ferry"`, with no notice. Since 2.5.1 it reads `kind` first and shows an unknown kind as another line, with neutral words |
| A new event the player would want to remember (a fire, a medal, a completed building) | City Advisor | Agree how it is told before the design is final |
| Money that a mod adds or takes | City Advisor (balance, forecast) | Say whether it is in the monthly balance of the game or only in the cash |
| A change to game buildings (removes, damages, locks or restyles a lot) | Every mod that owns or counts buildings | Check that the lot of another mod is not destroyed or counted wrong. Test them together |
| A new or changed patch of a game method | City Advisor (its notice about mods that change rules) | Tell City Advisor the method and what changes. A patch that does not change what City Advisor reads is added to `IsKnownSafe` in `mods/CityAdvisor/src/CityAdvisor/src/Core/Robustness/PatchReport.cs`, or its notice can show it |
| A change in a shared slot | Every reader of the slot | Follow the rules above, update the form, test with the released reader |
| A new window, panel or keyboard key | Every mod with a window or keyboard key | No overlap on screen; no default keyboard key that is taken. Today: City Advisor F6 and F9, F7 is the game console; City Challenges and Fire Department register theirs with no default; Save Guard has none |
| New files in the save folder of a city | Save Guard | Backup copies every file of the city, also in subfolders, but in the city root and in `terrains` it leaves out `.tmp`, `.old` and `save.inprogress`: do not save data with those names |

## Shared slots of the released versions

The code is the source of truth for the full form. Add or change a row in the release that first ships it.
A dictionary slot has one entry for each mod id.

| Slot | Form | From | Publisher code | Read by | Reader code |
|---|---|---|---|---|---|
| `citystate.fleet.v1` | `IDictionary<string, Func<int, IList<IDictionary<string, object>>>>`: (station lot) | Fire Department | `mods/FireDepartment/src/FireDepartment/src/Core/SharedLists.cs` | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Fleet/OutsideFleet.cs` |
| `citystate.fleet.route.v1` | `IDictionary<string, Func<int, int, float[]>>`: (station lot, vehicle id) | Fire Department | `mods/FireDepartment/src/FireDepartment/src/Core/SharedLists.cs` | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Fleet/OutsideFleet.cs` |
| `citystate.fleet.total.v1` | `IDictionary<string, Func<int, int>>`: (station lot) | Fire Department | `mods/FireDepartment/src/FireDepartment/src/Core/SharedLists.cs` | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Fleet/OutsideFleet.cs` |
| `citystate.lot.v1` | `IDictionary<string, Func<int, IDictionary<string, object>>>`: (lot) | Fire Department | `mods/FireDepartment/src/FireDepartment/src/Core/SharedLists.cs` | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Outcomes/LotEvents.cs` |
| `citystate.transit.v1` | `IDictionary<string, Func<IList<IDictionary<string, object>>>>`: one dictionary for each line | [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) | | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Transit/OutsideTransit.cs` |
| `citystate.transit.household.v1` | `IDictionary<string, Func<int, bool>>`: (game path index) | [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) | | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Transit/OutsideTransit.cs` |
| `citystate.transit.household.v2` | `IDictionary<string, Func<int, string>>`: (game path index); answers `"ferry"`, `"cablecar"`, another text for an other line, or null | [City Transit](https://steamcommunity.com/sharedfiles/filedetails/?id=3864896912) | | City Advisor 2.5.1 and later | `mods/CityAdvisor/src/CityAdvisor/src/Core/Transit/OutsideTransit.cs` |
| `citystate.events.v1` | `IDictionary<string, Func<int, int, IList<IDictionary<string, object>>>>`: (first month, last month), events for the yearly newspaper | no released mod yet | | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Yearly/OutsideEvents.cs` |
| `citystate.advisor.alerts.v1` | `Func<IDictionary<string, object>>`: alert counts, one single function | City Advisor | `mods/CityAdvisor/src/CityAdvisor/src/Core/Advice/AlertSignal.cs` | any mod | |

## Tell the other mod early

- Say which mods the change touches in the design, with the data they need, before code.
- Agree the form of new data with the owner of the reader before either side codes it.
- When a fact about the game or a fault is found that another mod needs, pass it on with the proof, the game version and how sure it is.

## Test together

- Test the publisher and the reader together with the released version of the other mod, and with the version that will ship.
- Test each mod alone: nothing about the other mod shows, and the log has no error.
- Test both load orders when the change is in how a slot is offered or read.
- Test on a copy of a city, in English for pictures.

## Check before release

- [ ] I listed the mods that this change touches, or wrote "none" with the reason.
- [ ] Each shared slot keeps its form, or has a new version.
- [ ] Unknown values have no field.
- [ ] Without the other mod nothing new shows.
- [ ] Tested alone and together; the results say what was not tested in the game.
- [ ] A reader that the change needs is already public, or ships the same day.
- [ ] The table above is up to date.
- [ ] "Tested with" names only the mods and versions that the game test really used.
