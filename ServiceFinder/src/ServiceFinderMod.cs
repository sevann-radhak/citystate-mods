using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using ServiceFinder.src.Core.Rules;
using ServiceFinder.src.Game;
using ServiceFinder.src.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Service Finder v7 for Citystate Metropolis (v4 plus the fixes and the "Plan" proposal of SPEC-v7).
// Composition root: creates the parts and wires them. The rules live in Core, the game access in Game,
// and the windows in UI. See docs/SPEC-v7.md.
namespace ServiceFinder.src
{
    public class ServiceFinderMod : SGCodeMod, IPanelHost
    {
        [Serializable]
        public class Settings
        {
            public int schema;               // 0 = v1 file. 2 = v2. 3 = markers off by default. 4 = sub-type chips.
            public bool showMarkers;         // Off by default: the map starts clean.
            public bool showLabels = true;
            public float markerScale = 1f;   // 0.6 .. 1.6
            public bool showRings;           // 400 m reference rings. Off by default.
            public float ringOpacity;        // Ring strength (fill opacity), 0.02 .. 0.30. 0 = default 0.08.
            public IconPlacement icon = new();   // Floating icon position and dock choice
            public int sortKey;                  // Buildings tab sort (BuildingSort). 0 = usage.
            public int filterKey;                // Buildings tab status filter (BuildingFilter). 0 = all.
            public string language;              // The mod's language. Null = the game's language.
            public int levelKey;                 // v3 education level filter. Migrated to subTypes once, then 0.
            public List<int> subTypes = new();   // Chosen sub-types (ServiceKind) of the chosen category. Empty = all.
        }

        private const int SettingsSchema = 4;
        private const float DefaultRingStrength = 0.08f;
        private const float MinRingStrength = 0.02f;
        private const float MaxRingStrength = 0.30f;
        private const float RingStep = 0.01f;

        public static ServiceFinderMod Instance;

        public Settings settings;
        public SGModKey markersKey;   // Shows or hides the markers. Key names stay in English.
        public SGModKey windowKey;    // Opens or closes the panel

        private readonly GameReader reader = new();
        private readonly CityAnalyzer analyzer = new(DiagnosisEngine.Default);
        private readonly MapMarkers map = new();
        private readonly ServicePanel panel = new();
        private readonly CoverageOverlay overlay = new();
        private ModButton button;
        private readonly UsageHistory history = new();
        private InsightTexts insight;
        private bool monthDue;     // A new month started: the next scan records one history sample
        private TextFormatter formatter;
        private ProblemTexts texts;
        private CoverageTexts coverageTexts;
        private PlanTexts planTexts;
        private CityReport report = Empty();
        private Category? filter;
        private int selectedLot = -1;
        private bool catchmentHidden;   // F6 off hides the service area; the next selection or F6 on shows it again
        private PlanCard activePlan;    // The proposal open on the map, if any
        private ServiceCoverage planCoverage;   // Its coverage card: the lots drawn on the map

        private bool cityReady;
        private bool busy;        // Another game tool or menu is open
        private bool uiHidden;    // Panel, markers and drawings are hidden for that tool
        private bool inspectorOpen;   // The game's own building panel is open: ours steps aside
        private readonly SettingsPanel settingsPanel = new();
        private bool dirty;
        private float lastScan = -100f;
        private int ringsLogged = -1;   // Last building count written to the log (once per change)

        // IPanelHost
        CityReport IPanelHost.Report => report;
        ViewFilter IPanelHost.View => CurrentView();
        Category? IPanelHost.Filter => filter;
        IReadOnlyList<ServiceKind> IPanelHost.ChipKinds => VisibleChips();
        int IPanelHost.SelectedLot => selectedLot;
        ProblemTexts IPanelHost.Texts => texts;
        TextFormatter IPanelHost.Text => formatter;
        PlanTexts IPanelHost.Plans => planTexts;
        CoverageTexts IPanelHost.CoverageTexts => coverageTexts;
        PlanCard IPanelHost.ActivePlan => activePlan;
        bool IPanelHost.ShowRings => settings != null && settings.showRings;
        InsightTexts IPanelHost.Insight => insight;
        BuildingSort IPanelHost.Sort => (BuildingSort)Mathf.Clamp(settings.sortKey, 0, 3);
        BuildingFilter IPanelHost.StatusFilter => (BuildingFilter)Mathf.Clamp(settings.filterKey, 0, 3);

        bool IPanelHost.IsKindChosen(ServiceKind kind)
        {
            ViewFilter view = CurrentView();
            return !view.HasKindFilter || view.Kinds.Contains(kind);
        }

        /// <summary>A chip click. The chips of the category are all on at first; the last one off turns all on again.</summary>
        void IPanelHost.ToggleKind(ServiceKind kind)
        {
            if (!filter.HasValue)
            {
                return;
            }

            ViewFilter view = CurrentView();
            IReadOnlyList<ServiceKind> offered = VisibleChips();
            HashSet<ServiceKind> chosen = new(view.HasKindFilter ? view.Kinds : offered);
            if (!chosen.Remove(kind))
            {
                chosen.Add(kind);
            }

            settings.subTypes = chosen.Count == 0 || chosen.Count == offered.Count
                ? new List<int>()
                : chosen.Select(k => (int)k).ToList();
            Changed();
        }

        string IPanelHost.KindName(ServiceKind kind) => KindLabel(kind);

        // Education levels use short names of the mod ("Primary"); other sub-types keep the game names.
        private string KindLabel(ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Elementary: return formatter.Get(TextKeys.KindElementary);
                case ServiceKind.HighSchool: return formatter.Get(TextKeys.KindHighSchool);
                case ServiceKind.University: return formatter.Get(TextKeys.KindUniversity);
                default: return GameServices.NameOfKind(kind);
            }
        }

        string IPanelHost.KindChip(ServiceKind kind)
        {
            return formatter.Get(TextKeys.ChipCount, KindLabel(kind), BuildingsOfKind(kind));
        }

        Color IPanelHost.KindColour(ServiceKind kind) => Palette.ForBuilding(ServiceKinds.CategoryOf(kind), kind);

        string IPanelHost.Money(float value)
        {
            return GameServices.Money(value);
        }

        void IPanelHost.SetSort(BuildingSort sort)
        {
            settings.sortKey = (int)sort;
            Changed();
        }

        void IPanelHost.SetStatusFilter(BuildingFilter filter)
        {
            settings.filterKey = (int)filter;
            Changed();
        }

        Sprite IPanelHost.BuildingIcon(int nativeType)
        {
            return GameServices.BuildingIcon(nativeType);
        }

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

            bool changed = false;
            if (settings.schema < 3)
            {
                settings.showMarkers = false;   // v3: the map starts clean
                changed = true;
            }
            if (settings.schema < 4)
            {
                // v4 chips: the old single level (1 primary, 2 secondary, 3 higher) becomes one chip. Same numbers.
                if (settings.levelKey >= 1 && settings.levelKey <= 3)
                {
                    settings.subTypes = new List<int> { settings.levelKey };
                }
                settings.levelKey = 0;
                changed = true;
            }
            if (settings.schema != SettingsSchema)
            {
                settings.schema = SettingsSchema;
                changed = true;
            }
            if (changed)
            {
                SGModSettings.Save(this, settings);
            }

            settings.markerScale = Mathf.Clamp(settings.markerScale, 0.6f, 1.6f);
            settings.ringOpacity = settings.ringOpacity <= 0f ? DefaultRingStrength : Mathf.Clamp(settings.ringOpacity, MinRingStrength, MaxRingStrength);
            settings.subTypes ??= new List<int>();
            settings.icon ??= new IconPlacement();
            button = new ModButton(settings.icon, TogglePanel, LogWarning, () => SGModSettings.Save(this, settings));
            markersKey = SGModAPI.RegisterKey(this, "markers", "Service Finder: markers", KeyCode.F6);
            windowKey = SGModAPI.RegisterKey(this, "window", "Service Finder: panel", KeyCode.F9);

            formatter = new TextFormatter(new GameTextSource(), key => LogWarning("Missing text key: " + key));
            texts = new ProblemTexts(formatter);
            coverageTexts = new CoverageTexts(formatter, GameServices.NameOf);
            planTexts = new PlanTexts(formatter, GameServices.NameOf);
            insight = new InsightTexts(formatter);

            // The game raises this event when the player changes the language: texts refresh at once.
            Loc.OnLanguageChanged += ApplyLanguage;

            // Refresh when the city changes. The scan is throttled (see Tick).
            SGModAPI.PassCompleted += () => dirty = true;
            SGModAPI.LotBuilt += _ => dirty = true;
            SGModAPI.LotRemoved += _ => dirty = true;
            // A new month: one history sample per building at the next scan.
            SGModAPI.MonthStarted += () => { monthDue = true; dirty = true; };
        }

        public override void OnSceneReady()
        {
            cityReady = false;
            selectedLot = -1;
            filter = null;
            activePlan = null;
            planCoverage = null;
            catchmentHidden = false;
            busy = false;
            uiHidden = false;
            monthDue = false;
            // Trend arrows: Unicode when the game font has the glyphs (fallbacks included), plain signs otherwise.
            insight.Arrows = GameServices.HasArrowGlyphs() ? InsightTexts.ArrowSet.Unicode : InsightTexts.ArrowSet.Ascii;
            ApplyLanguage();
            GameServices.IconsFolder = Path.Combine(Folder, "Icons");
            map.Create(OnMarkerClicked, GameServices.IconFor, GameServices.BuildingIcon);
            map.TooltipOf = BuildingTooltip;
            overlay.Create();
            overlay.SetRingStrength(settings.ringOpacity);
            GameObject host = new("Service Finder");
            _ = host.AddComponent<ServiceFinderRunner>();
            string iconPath = Path.Combine(Folder, "icon.png");
            Sprite icon = File.Exists(iconPath) ? SGModAPI.LoadSprite(iconPath) : null;
            string tooltip = formatter.Get(TextKeys.ToolbarTooltip);
            // Our own floating icon first. The game's toolbar button is only the fallback.
            if (!button.Create(icon, tooltip))
            {
                _ = SGModAPI.AddToolButton(icon, tooltip, TogglePanel);
            }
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
            settingsPanel.Close();
            button.Destroy();
            map.Destroy();
            overlay.Destroy();
            selectedLot = -1;
            filter = null;
            activePlan = null;
            planCoverage = null;
            catchmentHidden = false;
            busy = false;
            uiHidden = false;
            // The history is kept until the scene unloads: a save loaded before the scene is ready keeps it.
            history.Clear();
        }

        /// <summary>Saves the usage history with the city.</summary>
        public override void OnSave(string folder)
        {
            try { HistoryStore.Save(folder, history); }
            catch (Exception e) { LogError("History not saved: " + e.Message); }
        }

        /// <summary>Loads the usage history of the city. A damaged file is ignored.</summary>
        public override void OnLoadData(string folder)
        {
            try { HistoryStore.Load(folder, history); }
            catch (Exception e) { LogError("History not loaded: " + e.Message); }
        }

        public override void OnSettingsUI(SGModSettingsUI ui)
        {
            ui.AddHeader(formatter.Get(TextKeys.SettingsHeader));
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsMarkers), settings.showMarkers, on => { settings.showMarkers = on; Changed(); });
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsLabels), settings.showLabels, on => { settings.showLabels = on; Changed(); });
            _ = ui.AddSlider(formatter.Get(TextKeys.SettingsMarkerSize), 0.6f, 1.6f, settings.markerScale, v => { settings.markerScale = v; Changed(); });
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsRings), settings.showRings, on => { settings.showRings = on; Changed(); });
            _ = ui.AddSlider(formatter.Get(TextKeys.SettingsRingStrength), MinRingStrength, MaxRingStrength, settings.ringOpacity, v =>
            {
                settings.ringOpacity = v;
                overlay.SetRingStrength(v);
                Changed();
            });
        }

        /// <summary>Called every frame by the runner: keys, then the throttled scan.</summary>
        public void Tick()
        {
            button.Tick();
            if (!cityReady)
            {
                return;
            }

            bool nowBusy = Game.GameBusy.IsBusy();
            if (nowBusy != busy)
            {
                busy = nowBusy;
                if (busy) { HideForTool(); } else { ShowAfterTool(); }
            }

            // The native info panel of a building: its marker steps aside while it is open.
            bool inspector = GameBusy.InspectorOpen();
            if (inspector != inspectorOpen)
            {
                inspectorOpen = inspector;
                map.SetInspectorOpen(inspector);
                RedrawOverlay();
            }

            // Escape or right click: first closes the open plan, then clears the selection (its area and rings go with it).
            if ((activePlan != null || selectedLot >= 0) && !busy && GameBusy.ClearRequested())
            {
                if (activePlan != null)
                {
                    ClosePlan();
                    Redraw();
                }
                else
                {
                    ClearSelection();
                }
            }

            if (markersKey.Down)
            {
                ToggleMarkers();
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

        /// <summary>F6: shows or hides the markers. No toast. ON always shows them: scan now if needed, and show the map.</summary>
        private void ToggleMarkers()
        {
            settings.showMarkers = !settings.showMarkers;
            catchmentHidden = !settings.showMarkers;
            if (settings.showMarkers)
            {
                if (report.Buildings.Count == 0)
                {
                    Scan();   // Ignores the 2 s throttle once: the last scan may have been before the city was ready
                }
                uiHidden = false;   // The player asked for the markers: a hidden map is shown again
                map.SetHidden(false);
            }
            Changed();
            LogWarning("F6: markers=" + settings.showMarkers + " buildings=" + report.Buildings.Count
                + " shown=" + map.ActiveCount + " hidden=" + uiHidden + " busy=" + GameBusy.Describe());
        }

        /// <summary>F9 and the toolbar button. An open panel that is shown closes; a hidden one (a game tool is
        /// open) is shown again and stays until the next change of the game tool state.</summary>
        public void TogglePanel()
        {
            if (panel.IsOpen && panel.IsVisible) { panel.Close(); return; }
            if (!cityReady)
            {
                return;
            }

            // Player intent wins: show everything now.
            uiHidden = false;
            map.SetHidden(false);
            Scan();
            if (panel.IsOpen)
            {
                panel.SetVisible(true);
            }
            else
            {
                panel.Open(this, formatter.Get(TextKeys.PanelTitle));
            }
            Redraw();
        }

        /// <summary>A game tool or menu opened: hide the panel, markers and drawings. Nothing is closed.</summary>
        private void HideForTool()
        {
            uiHidden = true;
            panel.SetVisible(false);
            map.SetHidden(true);
            RedrawOverlay();
        }

        /// <summary>The game tool closed: show what was visible before. A panel closed meanwhile stays closed.</summary>
        private void ShowAfterTool()
        {
            uiHidden = false;
            panel.SetVisible(true);
            map.SetHidden(false);
            Redraw();
        }

        // ---- IPanelHost ----

        void IPanelHost.ToggleFilter(Category category)
        {
            filter = filter == category ? null : category;
            settings.subTypes = new List<int>();   // Chips belong to one category: a new choice starts with all
            Changed();
        }

        void IPanelHost.ClearFilter()
        {
            filter = null;
            settings.subTypes = new List<int>();
            Changed();
        }

        /// <summary>From the list or the "Go" button. Fly = move the camera and open the game's inspector.
        /// The row that is already selected clears the selection; "Go" always flies.</summary>
        void IPanelHost.Select(int lotIndex, bool fly)
        {
            if (!fly && lotIndex == selectedLot)
            {
                ClearSelection();
                return;
            }

            Select(lotIndex, fly);
        }

        Catchment IPanelHost.CatchmentOf(BuildingReport report)
        {
            return CatchmentOf(report);
        }

        /// <summary>"Plan": opens the proposal of a coverage card (the camera moves to the site), or closes it.
        /// Only one plan is open at a time.</summary>
        void IPanelHost.TogglePlan(ServiceCoverage coverage)
        {
            if (coverage == null)
            {
                return;
            }

            if (activePlan != null && activePlan.Key == coverage.Key)
            {
                ClosePlan();
                Redraw();
                return;
            }

            activePlan = BuildPlan(coverage);
            planCoverage = coverage;
            if (activePlan.HasSite)
            {
                GameServices.MoveTo(activePlan.Site.X, activePlan.Site.Y, activePlan.Site.Z);
            }
            Redraw();
        }

        void IPanelHost.ToggleRings()
        {
            settings.showRings = !settings.showRings;
            Changed();
        }

        /// <summary>The panel is closed (by any way): forget the plan and the selection, and redraw once.</summary>
        void IPanelHost.PanelClosed()
        {
            ClosePlan();
            selectedLot = -1;
            Redraw();
        }

        void IPanelHost.OpenSettings()
        {
            // The gear toggles the options window: a second click closes it.
            settingsPanel.Toggle(formatter.Get(TextKeys.ConfigTitle), LanguageCatalog.Languages, settings?.language,
                SetLanguage, () => button?.ResetPosition(), ResetAllSettings, key => formatter.Get(key),
                () => formatter.Get(TextKeys.RingsStrength, Mathf.RoundToInt(settings.ringOpacity * 100f)),
                StepRingStrength);
        }

        /// <summary>Restores every saved setting to its default: rings, language, icon place, filters, sort, markers.</summary>
        private void ResetAllSettings()
        {
            var fresh = new Settings();
            settings.showMarkers = fresh.showMarkers;
            settings.showLabels = fresh.showLabels;
            settings.markerScale = fresh.markerScale;
            settings.showRings = fresh.showRings;
            settings.ringOpacity = DefaultRingStrength;
            settings.sortKey = fresh.sortKey;
            settings.filterKey = fresh.filterKey;
            settings.levelKey = fresh.levelKey;
            settings.subTypes = new List<int>();
            settings.language = null;
            filter = null;
            button?.ResetPosition();
            overlay.SetRingStrength(settings.ringOpacity);
            uiHidden = false;
            ApplyLanguage();     // Rebuilds the texts and the windows, then redraws
            Changed();
        }

        // ---- Internals ----

        /// <summary>Places the markers for this frame. Called from the runner's LateUpdate.</summary>
        public void ProjectMarkers(Camera cam)
        {
            map.Project(settings.showLabels, settings.markerScale, cam, panel.WindowRect);
        }

        /// <summary>Draws the rings for this frame. Called from the runner's LateUpdate.</summary>
        public void DrawOverlay(Camera cam)
        {
            overlay.DrawRings(cam);
            string drawn = overlay.TakeDrawLog();
            if (drawn != null)
            {
                LogWarning(drawn);
            }
        }

        /// <summary>Buildings of one sub-type in the city (not only the shown ones).</summary>
        private int BuildingsOfKind(ServiceKind kind)
        {
            return report.Buildings.Count(b => b.Snapshot.Kind == kind);
        }

        /// <summary>
        /// The chips of the chosen category. A chip shows only when the city has a building of its kind, or when it is
        /// chosen (a chosen chip stays). Fewer than two chips means none: one chip is no choice.
        /// </summary>
        private IReadOnlyList<ServiceKind> VisibleChips()
        {
            if (!filter.HasValue)
            {
                return new ServiceKind[0];
            }

            ViewFilter view = CurrentView();
            List<ServiceKind> shown = ServiceKinds.Of(filter.Value)
                .Where(k => BuildingsOfKind(k) > 0 || (view.HasKindFilter && view.Kinds.Contains(k)))
                .ToList();
            return shown.Count >= 2 ? shown : new ServiceKind[0];
        }

        /// <summary>The one filter of the panel, from the current choices.</summary>
        private ViewFilter CurrentView()
        {
            var kinds = settings.subTypes.Select(i => (ServiceKind)i);
            return new ViewFilter(filter, kinds, (BuildingFilter)Mathf.Clamp(settings.filterKey, 0, 3));
        }

        private void Scan()
        {
            CityState city = reader.ReadCity();
            IReadOnlyList<BuildingSnapshot> snapshots = reader.ReadBuildings();
            if (monthDue)
            {
                monthDue = false;
                history.RecordMonth(snapshots);
            }
            history.Fill(snapshots);
            report = analyzer.Analyze(snapshots, city, reader.ReadLotNeeds());
            if (selectedLot >= 0 && !report.Buildings.Any(b => b.Snapshot.LotIndex == selectedLot))
            {
                selectedLot = -1;
            }
            if (activePlan != null && (report.Coverage == null || !report.Coverage.Any(c => c.Key == activePlan.Key)))
            {
                ClosePlan();   // The card is gone from the city: so is its proposal
            }
        }

        /// <summary>The proposal of a coverage card: the best site, the building it needs and its monthly cost.</summary>
        private PlanCard BuildPlan(ServiceCoverage coverage)
        {
            List<(float X, float Y, float Z)> existing = report.Buildings
                .Where(b => b.Snapshot.IsBuilt && b.Snapshot.Service == coverage.Service)
                .Select(b => (b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z))
                .ToList();
            if (report.LotNeeds == null || !SitePlanner.TryPlan(report.LotNeeds, coverage.Service, existing, out SitePlan site))
            {
                return new PlanCard(coverage.Key, new string[0], default, false);
            }

            // Growing or unknown trend in this service's buildings: the larger growth factor.
            var trends = report.Buildings
                .Where(b => b.Snapshot.IsBuilt && b.Snapshot.Service == coverage.Service)
                .Select(b => b.Snapshot.Trend)
                .ToList();
            bool rising = !trends.Any(t => t.Known) || trends.Any(t => t.IsRising);
            float totalCost = report.Categories.Sum(c => c.Cost);
            BuildingAdvice advice = GameAdvice.For(coverage.Service, site.CoveredDemand, rising, totalCost);
            IReadOnlyList<string> lines = planTexts.Lines(coverage.Service, site, advice, GameServices.Money(advice.MonthlyCost));
            return new PlanCard(coverage.Key, lines, site, true);
        }

        private void ClosePlan()
        {
            activePlan = null;
            planCoverage = null;
        }

        private void Select(int lotIndex, bool fly)
        {
            selectedLot = lotIndex;
            catchmentHidden = false;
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

        private void ClearSelection()
        {
            selectedLot = -1;
            Redraw();
        }

        /// <summary>Map click: the selected marker clears the selection, another one selects it and flies there.</summary>
        private void OnMarkerClicked(int lotIndex)
        {
            // A click opens the game's panel at once, also on the building that Go already selected.
            // Escape or a right click clears the selection instead.
            if (lotIndex != selectedLot)
            {
                Select(lotIndex, true);
            }

            BuildingReport target = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == lotIndex);
            if (target != null)
            {
                GameServices.OpenInspector(target.Snapshot);   // Only our marker opens the game's panel
                panel.SetVisible(false);                        // Our F9 panel steps aside so it does not cover the info
            }
        }

        private void Changed()
        {
            SGModSettings.Save(this, settings);
            Redraw();
        }

        private void Redraw()
        {
            ViewFilter view = CurrentView();
            map.Rebuild(report.Buildings, texts, MarkersView(), settings.showMarkers, selectedLot);
            RedrawOverlay();
            button?.SetBadge(report.CriticalCount);
            if (panel.IsOpen)
            {
                panel.Refresh();
            }
        }

        /// <summary>
        /// What the markers show: the panel's filter while the panel is open and visible, otherwise every building.
        /// So F6 decides on its own once the panel is closed, and the filter narrows the map only while the panel is on screen.
        /// </summary>
        private ViewFilter MarkersView()
        {
            return panel.IsOpen && panel.IsVisible ? CurrentView() : MarkerSet.Unfiltered;
        }

        /// <summary>Service area, coverage card (its lots and the plan's site) and rings, from the current report and filter.</summary>
        private void RedrawOverlay()
        {
            if (uiHidden || inspectorOpen)
            {
                overlay.ClearCatchment();
                overlay.ClearGap();
                overlay.ClearRings();
                overlay.ShowPlanPreview(false, default);
                map.SetSuggestion(false, default, null, default);
                return;
            }

            ViewFilter view = MarkersView();
            BuildingReport selected = selectedLot >= 0
                ? report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == selectedLot)
                : null;
            if (selected != null && !catchmentHidden && selected.Snapshot.Service.HasValue && view.PassesBuilding(selected))
            {
                overlay.ShowCatchment(selected, CatchmentOf(selected));
            }
            else
            {
                overlay.ClearCatchment();
            }

            // The open proposal: its lots (red uncovered, gold far), the site pin and a preview ring.
            bool planShown = activePlan != null && planCoverage != null && view.PassesCoverage(planCoverage);
            if (planShown)
            {
                overlay.ShowGap(planCoverage);
            }
            else
            {
                overlay.ClearGap();
            }

            if (planShown && activePlan.HasSite)
            {
                Vector3 site = new(activePlan.Site.X, activePlan.Site.Y, activePlan.Site.Z);
                map.SetSuggestion(true, site, coverageTexts.BuildHere(planCoverage.Service), Palette.ForCategory(planCoverage.Category));
                overlay.ShowPlanPreview(true, site);
            }
            else
            {
                map.SetSuggestion(false, default, null, default);
                overlay.ShowPlanPreview(false, default);
            }

            // The 400 m rings follow the markers (F6): hidden when the markers are off.
            if (settings.showRings && settings.showMarkers)
            {
                var shown = report.Buildings.Where(b => b.Snapshot.IsBuilt && b.IsOpen
                    && b.Snapshot.Service.HasValue && view.PassesBuilding(b)).ToList();
                overlay.ShowRings(shown);
                if (shown.Count != ringsLogged)
                {
                    ringsLogged = shown.Count;
                    LogWarning("Rings: fill=" + settings.ringOpacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + " edge=" + overlay.EdgeOpacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + " buildings=" + shown.Count);
                }
            }
            else
            {
                overlay.ClearRings();
                ringsLogged = -1;
            }
        }

        private Catchment CatchmentOf(BuildingReport building)
        {
            return !building.Snapshot.Service.HasValue
                ? null
                : Catchment.Of(report.LotNeeds, building.Snapshot.LotIndex, building.Snapshot.Service.Value);
        }

        /// <summary>Marker tooltip: name, usage, status and the first fix sentence.</summary>
        private string BuildingTooltip(BuildingReport b)
        {
            return formatter.Get(TextKeys.MarkerTooltip, texts.BuildingName(b), Rounding.Whole(b.Usage * 100f),
                texts.Status(b.Diagnosis), texts.Fix(b.Diagnosis));
        }

        private void StepRingStrength(int direction)
        {
            settings.ringOpacity = Mathf.Clamp(settings.ringOpacity + direction * RingStep, MinRingStrength, MaxRingStrength);
            overlay.SetRingStrength(settings.ringOpacity);
            SGModSettings.Save(this, settings);
            RedrawOverlay();
        }

        /// <summary>From the options window: the language is applied at once.</summary>
        private void SetLanguage(string language)
        {
            settings.language = language;
            SGModSettings.Save(this, settings);
            ApplyLanguage();
        }

        /// <summary>The mod's own language file when the player picked one; the game's texts otherwise.</summary>
        private void ReplaceTextSource()
        {
            string language = settings?.language;
            FileTextSource file = null;
            ITextSource source;
            if (language != null)
            {
                file = new FileTextSource(Path.Combine(Folder, "Loc", language + ".json"), language, new GameTextSource());
                source = file;
            }
            else
            {
                source = new GameTextSource();
            }

            var arrows = insight?.Arrows;
            formatter = new TextFormatter(source, key => LogWarning("Missing text key: " + key));
            texts = new ProblemTexts(formatter);
            coverageTexts = new CoverageTexts(formatter, GameServices.NameOf);
            planTexts = new PlanTexts(formatter, GameServices.NameOf);
            insight = new InsightTexts(formatter);
            if (arrows.HasValue)
            {
                insight.Arrows = arrows.Value;
            }

            // Diagnostic for the language bug: one line per apply, so the log shows which source was used.
            LogWarning("Language: mod=" + (language ?? "(game)") + " game=" + (GameTextSource.CurrentLanguage ?? "?")
                + " file=" + (file != null ? file.Path : "-") + " exists=" + (file != null && file.FileExists)
                + " entries=" + (file != null ? file.Count : 0)
                + " gameCopy=" + (file != null && file.UsedGameCopy)
                + " title=" + formatter.Get(TextKeys.PanelTitle));
            if (file != null && file.Problem != null)
            {
                LogWarning("Language file: " + file.Problem);
            }
        }

        /// <summary>Game or mod language changed: new culture and texts, both windows rebuilt, no rescan needed.</summary>
        private void ApplyLanguage()
        {
            try
            {
                string language = settings?.language ?? GameTextSource.CurrentLanguage;
                ReplaceTextSource();
                formatter.SetLanguage(language);
                button?.SetTooltip(formatter.Get(TextKeys.ToolbarTooltip));
                if (panel.IsOpen)
                {
                    // The panel is built with its texts: rebuild it in the new language, also when it is hidden.
                    // Closing the window clears the selection and the plan: keep them across the rebuild.
                    int keepLot = selectedLot;
                    PlanCard keepPlan = activePlan;
                    ServiceCoverage keepCoverage = planCoverage;
                    bool wasVisible = panel.IsVisible;
                    panel.Close();
                    panel.Open(this, formatter.Get(TextKeys.PanelTitle));
                    panel.SetVisible(wasVisible);
                    selectedLot = keepLot;
                    activePlan = keepPlan;
                    planCoverage = keepCoverage;
                }
                if (settingsPanel.IsOpen)
                {
                    // The options window stayed in the old language: rebuild it.
                    settingsPanel.Close();
                    ((IPanelHost)this).OpenSettings();
                }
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

    /// <summary>Always-on component: reads the keys, runs the throttled scan and places the markers and rings each frame.</summary>
    public class ServiceFinderRunner : MonoBehaviour
    {
        // A marker error stops only the markers. The keys and the panel keep working.
        private bool markersFailed;
        private bool ringsFailed;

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

            if (!ringsFailed)
            {
                try { mod.DrawOverlay(Metropolis_Camera.cam); }
                catch (Exception e) { mod.LogError(e.ToString()); ringsFailed = true; }
            }

            if (!markersFailed)
            {
                try { mod.ProjectMarkers(Metropolis_Camera.cam); }
                catch (Exception e) { mod.LogError(e.ToString()); markersFailed = true; }
            }
        }
    }
}
