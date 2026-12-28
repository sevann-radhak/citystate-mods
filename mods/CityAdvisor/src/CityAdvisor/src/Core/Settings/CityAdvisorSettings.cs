using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Settings
{
    /// <summary>
    /// The mod's saved choices (settings.json). The field names are the ones of 1.5.0: <see cref="SettingsJson"/> reads and writes them.
    /// Pure code: the game and Unity do not touch it.
    /// </summary>
    [Serializable]
    public class CityAdvisorSettings
    {
        public int schema;               // 0 = v1 file. 2 = v2. 3 = markers off by default. 4 = sub-type chips. 5 = map layers. 6 = vehicles. 7 = every fleet on.
        public bool showMarkers;         // Off by default: the map starts clean.
        public bool showLabels = true;
        public bool simpleMarkers;       // 2.0.0: the safe look. No arc; the ring takes the colour of the state; a label only on a problem. Off by default.
        public float markerScale = 1f;   // 0.6 .. 1.6
        public bool showRings;           // 400 m reference rings. Off by default.
        public float ringOpacity;        // Ring strength (fill opacity), 0.02 .. 0.30. 0 = default 0.08.
        public IconPlacement icon = new();   // Floating icon position and dock choice
        public int sortKey;                  // Buildings tab sort (BuildingSort). 0 = usage.
        public int filterKey;                // Buildings tab status filter (BuildingFilter). 0 = all.
        public string language;              // The mod's language. Null = the game's language.
        public int levelKey;                 // v3 education level filter. Migrated to subTypes once, then 0.
        public List<int> subTypes = new();   // Chosen sub-types (ServiceKind) of the chosen category. Empty = all.
        public bool keepFilter;              // The panel's filter also applies to F6 with the panel closed.
        public List<int> keptCategories = new();   // That filter's categories (Category). Used only with keepFilter.
        public List<TransitLayerSettings> transitLayers = new();   // v5: lines, stops and vehicles per transit mode
        public bool showNatureSources = true;   // v5: green dots on trees, flowers, decorations and fences
        public bool showLowNature = true;       // v5: homes with nature below 50 (gold) or 35 (red)
        public float textScale;                 // Size of the panel texts, 0.8 .. 1.5. 0 = default 1 (files before this field).
        public List<FleetLayerSettings> fleetLayers = new();   // v6: vehicles on the map, per fleet
        public bool diagnostics;                // Developer log lines and self-checks. Off by default; set in settings.json.
        public bool welcomeDone;                // The welcome tour was finished or skipped: it is not shown again on start.
        public int theme;                       // 1.2.1: 0 = light, 1 = dark (UiTheme). A file without it is from a player who had light.
        public string lastSeenVersion;          // 1.2.1: the last version whose "What's new" window the player saw. Null = never.
        public string keyNoticeSeen;            // 1.8.1: the shared keys of the last notice the player closed (KeyNotice.Signature).
        public List<string> seenNew = new();    // 1.2.1: ids of the NEW chips already clicked (WhatsNew.ChipIds).
        public bool homeCard = true;            // 1.3.1: wealth card beside the game's panel of a home (P1)
        public bool homeCardFolded;             // 1.9.0 A: the card is folded to its button ("–"). Opened again: false.
        public bool homeCardStory;              // 2.2.0: the card opens the Story view (true) or the Wealth view (false, the default).
        public bool newspaper = true;           // 2.5.0: the yearly paper (mark, strip and button). Off: the data is still kept.
        public int newCityLoads;                // 1.2.1: city loads since the update; the NEW chips go away after three.
    }
}
