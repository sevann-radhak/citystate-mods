# Changelog

## 1.9.1: a second try for your fire stations

### Changed and fixed
- Two players saw police stations in place of fire stations. The cause is not proven: nobody could repeat it. Each weak point that the code showed is corrected:
  - When the stations are not ready at the start of the scene, the mod tries again just before the lots of the save are built, and for a new city when it is ready.
  - An error at one station of the save no longer stops the change of the others.
  - When the files of the brick building cannot be read, the next scene tries again. Before, the building stayed off until the next launch.
- The warning in the log gives the reason each time, and says that the stations are not lost. Before, it pointed to an error that the log writes only once per launch.
- Thank you to ViVi and Darkadler, who reported it.

### For mod authors
- No new patches, and no change to the data saved in the city or to the shared data.

## 1.9.0: large explosions at heavy industry

### New
- Large fires at heavy industry burst into an explosion: seven bursts of fire one after the other, a column of smoke that opens at its top, a low ring of dust and some debris. Medium explosions have the same shape, smaller. The option "Explosions at fires" turns them off.
- The explosion has its own picture, `Images/blast.png`. A script makes it (`tools/blast_atlas.py`). It uses no file of the game.

### Changed and fixed
- The fire button no longer shares its place with a button of another mod in the Services menu. The check runs each time the menu opens.
- When another mod already adds fire stations, one short note explains why Fire Department adds no second fire button. It shows once per game session.
- A drill on an empty building no longer starts. The lot button says why.
- Thank you to hirorishi, Anaobia, hutchyy_1 and nazzanbexs, whose reports led to the check of the Services menu.

### For mod authors
- Explosions are limited in cost: one at a time, at most 254 particles in 3 draw calls, for up to 12.4 game seconds. Low quality shows half of the fire and the smoke, and no dust or debris.
- The menu check moves only Fire Department's own button. Buttons of other mods are never moved.
- Fire Department adds no fire button when the fire stations come from another mod, not from the game.
- No change to the data saved in the city. A save from 1.8.0 loads as before.

## 1.8.0: big fires no longer look alike

### New
- Big fires have five looks: slow grey smoke, flames from window to window, a burning roof, a whole wall of flames, or low flames around a factory. The building and the size of the fire decide.
- Small explosions: a sudden flame at a window, most of all in factories. New option "Explosions at fires".
- You can hear the fire burn, even before the trucks arrive.
- With my mod City Advisor 2.5.0 or newer (optional), the yearly newspaper tells about your fires. With my mod City Challenges (optional), also the fires in your landmarks.

### Changed and fixed
- The mod keeps the fires of 24 months, not 12.
