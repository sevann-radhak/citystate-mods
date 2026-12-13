using System;
using System.IO;
using UnityEngine;

// Service Finder v2 for Citystate Metropolis.
// Markers on the map for every public service building (F6), and a panel (F9) with
// category cards, a list of problems with their causes and fixes, and a detail box.
// Only reads game data: no Harmony patch, no change to the city.
namespace ServiceFinder
{
    public class ServiceFinderMod : SGCodeMod
    {
        [Serializable]
        public class Settings
        {
            public int schema;               // 0 = v1 file. 2 = v2: labels on by default, new panel
            public bool showMarkers = true;
            public bool showLabels = true;
            public float markerScale = 1f;   // 0.6 .. 1.6
        }

        public static ServiceFinderMod Instance;
        public Settings settings;
        public SGModKey markersKey;   // Shows or hides the markers
        public SGModKey windowKey;    // Opens or closes the panel

        public readonly ServiceData data = new();
        public readonly MapMarkers map = new();
        public readonly ServicePanel panel = new();
        public Category filter;       // Set by a category card; null = all
        public Building selected;

        private bool cityReady;
        private bool dirty;
        private float lastScan = -100f;

        public override void OnLoad()
        {
            Instance = this;
            settings = SGModSettings.Load<Settings>(this);
            if (settings == null || settings.schema < 2)
            {
                // Old file from v1: labels were saved as off. Reset once, then save with schema 2.
                settings = new Settings { schema = 2 };
                SGModSettings.Save(this, settings);
            }
            settings.markerScale = Mathf.Clamp(settings.markerScale, 0.6f, 1.6f);
            markersKey = SGModAPI.RegisterKey(this, "markers", "Service Finder: markers", KeyCode.F6);
            windowKey = SGModAPI.RegisterKey(this, "window", "Service Finder: panel", KeyCode.F9);

            // Refresh when the city changes. The scan is throttled (see Tick).
            SGModAPI.PassCompleted += () => dirty = true;
            SGModAPI.LotBuilt += _ => dirty = true;
            SGModAPI.LotRemoved += _ => dirty = true;
        }

        public override void OnSceneReady()
        {
            cityReady = false;
            selected = null;
            filter = null;
            panel.Reset();
            map.Create(b => Select(b, true));   // Click on a marker: camera + the game's inspector
            GameObject host = new("Service Finder");
            _ = host.AddComponent<ServiceFinderRunner>();
            string iconPath = Path.Combine(Folder, "icon.png");
            Sprite icon = File.Exists(iconPath) ? SGModAPI.LoadSprite(iconPath) : null;
            _ = SGModAPI.AddToolButton(icon, "Service Finder: servicios públicos", TogglePanel);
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
            selected = null;
            filter = null;
        }

        public override void OnSettingsUI(SGModSettingsUI ui)
        {
            ui.AddHeader("Servicios públicos");
            _ = ui.AddToggle("Mostrar marcadores (F6)", settings.showMarkers, on => { settings.showMarkers = on; Changed(); });
            _ = ui.AddToggle("Mostrar nombres en el mapa", settings.showLabels, on => { settings.showLabels = on; Changed(); });
            _ = ui.AddSlider("Tamaño de marcadores", 0.6f, 1.6f, settings.markerScale, v => { settings.markerScale = v; Changed(); });
        }

        // Called every frame by the runner.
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
                SGModAPI.Notify(settings.showMarkers ? "Marcadores: ON" : "Marcadores: OFF");
            }
            if (windowKey.Down)
            {
                TogglePanel();
            }

            // At most one scan every 2 s: the scan reads all lots (about 10,000) once.
            if (dirty && Time.realtimeSinceStartup - lastScan > 2f)
            {
                dirty = false;
                lastScan = Time.realtimeSinceStartup;
                data.Scan();
                if (selected != null && !data.buildings.Contains(selected))
                {
                    selected = null;
                }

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

            data.Scan();
            panel.Open();
            Redraw();
        }

        // Card click or "Quitar filtro": same card again clears the filter.
        public void SetFilter(Category c)
        {
            filter = (c == null || filter == c) ? null : c;
            Redraw();
        }

        // From the list, the map or the "Ir" button. Fly = move the camera and open the game's inspector.
        public void Select(Building b, bool fly)
        {
            selected = b;
            if (b != null && fly)
            {
                Metropolis_Camera._?.MoveCameraTo(b.pos, keepZoom: true);
                Census._?.ShowLotData(b.lu);
            }
            Redraw();
        }

        private void Changed()
        {
            SGModSettings.Save(this, settings);
            Redraw();
        }

        public void Redraw()
        {
            map.Rebuild(data.buildings, filter, settings.showMarkers, selected);
            if (panel.IsOpen)
            {
                panel.Refresh();
            }
        }
    }

    // Always-on component: reads the keys, runs the throttled scan and places the markers each frame.
    public class ServiceFinderRunner : MonoBehaviour
    {
        private void Update()
        {
            try { ServiceFinderMod.Instance?.Tick(); }
            catch (Exception e) { ServiceFinderMod.Instance?.LogError(e.ToString()); enabled = false; }
        }

        private void LateUpdate()
        {
            ServiceFinderMod mod = ServiceFinderMod.Instance;
            if (mod == null)
            {
                return;
            }

            try { mod.map.Project(mod.settings, Metropolis_Camera.cam); }
            catch (Exception e) { mod.LogError(e.ToString()); enabled = false; }
        }
    }
}
