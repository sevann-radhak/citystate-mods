using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using ServiceFinder.src.Core.Rules;
using ServiceFinder.src.Game;
using ServiceFinder.src.UI;
using System;
using System.IO;
using System.Linq;
using UnityEngine;

// Service Finder v3 for Citystate Metropolis.
// Composition root: creates the parts and wires them. The rules live in Core, the game access in Game,
// and the windows in UI. See docs/SPEC-v3-localization.md.
namespace ServiceFinder.src
{
    public class ServiceFinderMod : SGCodeMod, IPanelHost
    {
        [Serializable]
        public class Settings
        {
            public int schema;               // 0 = v1 file. 2 = v2. 3 = markers are off by default.
            public bool showMarkers;         // Off by default: the map starts clean.
            public bool showLabels = true;
            public float markerScale = 1f;   // 0.6 .. 1.6
        }

        private const int SettingsSchema = 3;

        public static ServiceFinderMod Instance;

        public Settings settings;
        public SGModKey markersKey;   // Shows or hides the markers. Key names stay in English.
        public SGModKey windowKey;    // Opens or closes the panel

        private readonly GameReader reader = new();
        private readonly CityAnalyzer analyzer = new(DiagnosisEngine.Default);
        private readonly MapMarkers map = new();
        private readonly ServicePanel panel = new();
        private TextFormatter formatter;
        private ProblemTexts texts;
        private CityReport report = Empty();
        private Category? filter;
        private int selectedLot = -1;

        private bool cityReady;
        private bool dirty;
        private float lastScan = -100f;

        // IPanelHost
        CityReport IPanelHost.Report => report;
        Category? IPanelHost.Filter => filter;
        int IPanelHost.SelectedLot => selectedLot;
        ProblemTexts IPanelHost.Texts => texts;
        TextFormatter IPanelHost.Text => formatter;

        Sprite IPanelHost.IconFor(Category category)
        {
            return GameServices.IconFor(category);
        }

        public override void OnLoad()
        {
            Instance = this;
            settings = SGModSettings.Load<Settings>(this);
            if (settings == null || settings.schema < 2)
            {
                settings = new Settings();
            }
            if (settings.schema < SettingsSchema)
            {
                settings.schema = SettingsSchema;
                settings.showMarkers = false;
                SGModSettings.Save(this, settings);
            }
            settings.markerScale = Mathf.Clamp(settings.markerScale, 0.6f, 1.6f);
            markersKey = SGModAPI.RegisterKey(this, "markers", "Service Finder: markers", KeyCode.F6);
            windowKey = SGModAPI.RegisterKey(this, "window", "Service Finder: panel", KeyCode.F9);

            formatter = new TextFormatter(new GameTextSource(), key => LogWarning("Missing text key: " + key));
            texts = new ProblemTexts(formatter);

            // The game raises this event when the player changes the language: texts refresh at once.
            Loc.OnLanguageChanged += ApplyLanguage;

            // Refresh when the city changes. The scan is throttled (see Tick).
            SGModAPI.PassCompleted += () => dirty = true;
            SGModAPI.LotBuilt += _ => dirty = true;
            SGModAPI.LotRemoved += _ => dirty = true;
        }

        public override void OnSceneReady()
        {
            cityReady = false;
            selectedLot = -1;
            filter = null;
            ApplyLanguage();
            map.Create(lot => Select(lot, true), GameServices.IconFor);
            GameObject host = new("Service Finder");
            _ = host.AddComponent<ServiceFinderRunner>();
            string iconPath = Path.Combine(Folder, "icon.png");
            Sprite icon = File.Exists(iconPath) ? SGModAPI.LoadSprite(iconPath) : null;
            _ = SGModAPI.AddToolButton(icon, formatter.Get(TextKeys.ToolbarTooltip), TogglePanel);
        }

        public override void OnCityReady(bool loadedFromSave)
        {
            cityReady = true;
            dirty = true;
        }

        public override void OnSceneUnloading()
        {
            cityReady = false;
            panel.Close();
            map.Destroy();
            selectedLot = -1;
            filter = null;
        }

        public override void OnSettingsUI(SGModSettingsUI ui)
        {
            ui.AddHeader(formatter.Get(TextKeys.SettingsHeader));
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsMarkers), settings.showMarkers, on => { settings.showMarkers = on; Changed(); });
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsLabels), settings.showLabels, on => { settings.showLabels = on; Changed(); });
            _ = ui.AddSlider(formatter.Get(TextKeys.SettingsMarkerSize), 0.6f, 1.6f, settings.markerScale, v => { settings.markerScale = v; Changed(); });
        }

        /// <summary>Called every frame by the runner: keys, then the throttled scan.</summary>
        public void Tick()
        {
            if (!cityReady)
            {
                return;
            }

            if (markersKey.Down)
            {
                settings.showMarkers = !settings.showMarkers;
                Changed();
                SGModAPI.Notify(formatter.Get(settings.showMarkers ? TextKeys.MarkerOn : TextKeys.MarkerOff));
            }
            if (windowKey.Down)
            {
                TogglePanel();
            }

            // At most one scan every 2 s: the scan reads all lots once.
            if (dirty && Time.realtimeSinceStartup - lastScan > 2f)
            {
                dirty = false;
                lastScan = Time.realtimeSinceStartup;
                Scan();
                Redraw();
            }
        }

        public void TogglePanel()
        {
            if (panel.IsOpen) { panel.Close(); return; }
            if (!cityReady)
            {
                return;
            }

            Scan();
            panel.Open(this, formatter.Get(TextKeys.PanelTitle));
            Redraw();
        }

        // ---- IPanelHost ----

        void IPanelHost.ToggleFilter(Category category)
        {
            filter = filter == category ? null : category;
            Redraw();
        }

        void IPanelHost.ClearFilter()
        {
            filter = null;
            Redraw();
        }

        /// <summary>From the list, the map or the "Go" button. Fly = move the camera and open the game's inspector.</summary>
        void IPanelHost.Select(int lotIndex, bool fly)
        {
            Select(lotIndex, fly);
        }

        // ---- Internals ----

        /// <summary>Places the markers for this frame. Called from the runner's LateUpdate.</summary>
        public void ProjectMarkers(Camera cam)
        {
            map.Project(settings.showLabels, settings.markerScale, cam);
        }

        private void Scan()
        {
            report = analyzer.Analyze(reader.ReadBuildings(), reader.ReadCity());
            if (selectedLot >= 0 && !report.Buildings.Any(b => b.Snapshot.LotIndex == selectedLot))
            {
                selectedLot = -1;
            }
        }

        private void Select(int lotIndex, bool fly)
        {
            selectedLot = lotIndex;
            if (fly)
            {
                BuildingReport target = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == lotIndex);
                if (target != null)
                {
                    GameServices.GoTo(target.Snapshot);
                }
            }
            Redraw();
        }

        private void Changed()
        {
            SGModSettings.Save(this, settings);
            Redraw();
        }

        private void Redraw()
        {
            map.Rebuild(report.Buildings, texts, filter, settings.showMarkers, selectedLot);
            if (panel.IsOpen)
            {
                panel.Refresh();
            }
        }

        /// <summary>Game language changed: new culture and texts, no rescan needed.</summary>
        private void ApplyLanguage()
        {
            try
            {
                string language = GameTextSource.CurrentLanguage;
                formatter.SetLanguage(language);
                if (!string.IsNullOrEmpty(language) && !LanguageCatalog.IsSupported(language))
                {
                    LogWarning("No translation for " + language + ": using English.");
                }
                Redraw();
            }
            catch (Exception e) { LogError(e.ToString()); }
        }

        private static CityReport Empty()
        {
            return new CityAnalyzer(DiagnosisEngine.Default).Analyze(Enumerable.Empty<BuildingSnapshot>(),
                new CityState());
        }
    }

    /// <summary>Always-on component: reads the keys, runs the throttled scan and places the markers each frame.</summary>
    public class ServiceFinderRunner : MonoBehaviour
    {
        // A marker error stops only the markers. The keys and the panel keep working.
        private bool markersFailed;

        private void Update()
        {
            try { ServiceFinderMod.Instance?.Tick(); }
            catch (Exception e) { ServiceFinderMod.Instance?.LogError(e.ToString()); enabled = false; }
        }

        private void LateUpdate()
        {
            ServiceFinderMod mod = ServiceFinderMod.Instance;
            if (mod == null || markersFailed)
            {
                return;
            }

            try { mod.ProjectMarkers(Metropolis_Camera.cam); }
            catch (Exception e) { mod.LogError(e.ToString()); markersFailed = true; }
        }
    }
}
