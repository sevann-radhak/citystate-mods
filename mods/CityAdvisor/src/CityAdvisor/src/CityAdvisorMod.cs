using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Migration;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Game;
using CityAdvisor.src.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// City Advisor for Citystate Metropolis: read-only advice about the city (public services for now).
// Composition root: creates the parts and wires them. The rules live in Core, the game access in Game,
// and the windows in UI. See docs/SPEC-v8-city-advisor-phase1.md.
namespace CityAdvisor.src
{
    public class CityAdvisorMod : SGCodeMod, IPanelHost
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
            public bool keepFilter;              // The panel's filter also applies to F6 with the panel closed.
            public List<int> keptCategories = new();   // That filter's categories (Category). Used only with keepFilter.
        }

        private const int SettingsSchema = 4;
        private const float DefaultRingStrength = 0.08f;
        private const float MinRingStrength = 0.02f;
        private const float MaxRingStrength = 0.30f;
        private const float RingStep = 0.01f;

        public static CityAdvisorMod Instance;

        public Settings settings;
        public SGModKey markersKey;   // Shows or hides the markers. Key names stay in English.
        public SGModKey windowKey;    // Opens or closes the panel

        private readonly GameReader reader = new();
        private readonly CityAnalyzer analyzer = new(DiagnosisEngine.Default);

        // The panel shows the cards of every advisor. A new domain (traffic, taxes, zoning) is one more entry.
        private readonly IReadOnlyList<IAdvisor> advisors = new IAdvisor[] { new ServicesAdvisor() };
        private IReadOnlyList<Advice> advice = new Advice[0];
        private string oldModId;         // Id of this mod under its old name, if it was installed. Null = never.
        private bool oldModInstalled;    // Its folder is still there: the game loads two copies
        private readonly MapMarkers map = new();
        private readonly ServicePanel panel = new();
        private readonly CoverageOverlay overlay = new();
        private ModButton button;
        private readonly UsageHistory history = new();
        private InsightTexts insight;
        private bool monthDue;     // A new month started: the next scan records one history sample
        private TextFormatter formatter;
        private ProblemTexts texts;
        private AdviceTexts adviceTexts;
        private PlanTexts planTexts;
        private CityReport report = Empty();
        private readonly HashSet<Category> filter = new();   // Chosen categories. Empty = all.
        private int selectedLot = -1;
        private bool catchmentHidden;   // F6 off hides the service area; the next selection or F6 on shows it again
        private Advice activePlan;      // The advice whose proposal is open on the map, if any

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
        IReadOnlyList<Advice> IPanelHost.Advice => advice;
        string IPanelHost.Notice => oldModInstalled ? formatter.Get(TextKeys.NoticeOldFolder, LegacyData.OldFolderName) : null;
        ViewFilter IPanelHost.View => CurrentView();
        IReadOnlyCollection<Category> IPanelHost.Filter => filter;
        bool IPanelHost.KeepsFilter => settings.keepFilter;
        IReadOnlyList<ServiceKind> IPanelHost.ChipKinds => VisibleChips();
        int IPanelHost.SelectedLot => selectedLot;
        ProblemTexts IPanelHost.Texts => texts;
        TextFormatter IPanelHost.Text => formatter;
        PlanTexts IPanelHost.Plans => planTexts;
        AdviceTexts IPanelHost.AdviceTexts => adviceTexts;
        Advice IPanelHost.ActivePlan => activePlan;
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
            if (filter.Count != 1)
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
            MigrateSettings();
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
            settings.language = LanguageCatalog.PickedOrNull(settings.language);
            settings.icon ??= new IconPlacement();
            button = new ModButton(settings.icon, TogglePanel, LogWarning, () => SGModSettings.Save(this, settings));
            markersKey = SGModAPI.RegisterKey(this, "markers", "City Advisor: markers", KeyCode.F6);
            windowKey = SGModAPI.RegisterKey(this, "window", "City Advisor: panel", KeyCode.F9);

            formatter = new TextFormatter(new GameTextSource(), key => LogWarning("Missing text key: " + key));
            texts = new ProblemTexts(formatter);
            adviceTexts = new AdviceTexts(formatter, texts, GameServices.NameOf);
            planTexts = new PlanTexts(formatter, GameServices.NameOf, GameServices.Money);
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
            RestoreFilter();
            activePlan = null;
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
            GameObject host = new("City Advisor");
            _ = host.AddComponent<CityAdvisorRunner>();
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
            if (loadedFromSave)
            {
                MigrateHistory();
            }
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
            RestoreFilter();
            activePlan = null;
            catchmentHidden = false;
            busy = false;
            uiHidden = false;
            // The history is kept until the scene unloads: a save loaded before the scene is ready keeps it.
            history.Clear();
        }

        /// <summary>
        /// One time, at load: takes the settings of the mod's old name when this one has none. Also finds out if
        /// the old folder is still installed.
        /// </summary>
        private void MigrateSettings()
        {
            try
            {
                string mods = Path.Combine(Application.persistentDataPath, "Mods");
                oldModId = LegacyData.FindOldId(mods, SettingsFolder);
                bool copied = LegacyData.CopySettings(SettingsFolder, oldModId);
                LogWarning("Migration: old id=" + (oldModId ?? "none") + " settings copied=" + copied);

                oldModInstalled = LegacyData.OldModInstalled(mods);
                if (oldModInstalled)
                {
                    LogWarning("Old folder found: " + Path.Combine(mods, LegacyData.OldFolderName) + ". Delete it to avoid two copies.");
                }
            }
            catch (Exception e) { LogError("Migration failed: " + e.Message); }
        }

        /// <summary>
        /// Reads the city's usage history saved under the mod's old name. The game calls OnLoadData only when the
        /// city already has data of this mod, so a city from before the rename is read here.
        /// </summary>
        private void MigrateHistory()
        {
            try
            {
                string save = DataManager._ != null ? DataManager._.saveFolder : null;
                string folder = LegacyData.OldCityFolder(save, LegacyData.IdOf(SettingsFolder), oldModId, HistoryStore.FileName);
                if (folder != null && history.Count == 0)
                {
                    HistoryStore.Load(folder, history);
                    LogWarning("Migration: history read from the old name, buildings=" + history.Count);
                }
            }
            catch (Exception e) { LogError("History not migrated: " + e.Message); }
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
            panel.Tick();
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
            if (!filter.Remove(category))
            {
                _ = filter.Add(category);
            }
            settings.subTypes = new List<int>();   // Chips belong to one category: a new choice starts with all
            Changed();
        }

        void IPanelHost.ClearFilter()
        {
            filter.Clear();
            settings.subTypes = new List<int>();
            Changed();
        }

        void IPanelHost.ToggleKeepFilter()
        {
            settings.keepFilter = !settings.keepFilter;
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

        /// <summary>"Plan": opens the proposal of an advice (the camera moves to the site), or closes it.
        /// Only one plan is open at a time.</summary>
        void IPanelHost.TogglePlan(Advice chosen)
        {
            if (chosen?.Plan == null)
            {
                return;
            }

            if (activePlan != null && activePlan.Id == chosen.Id)
            {
                ClosePlan();
                Redraw();
                return;
            }

            activePlan = chosen;
            GameServices.MoveTo(chosen.Plan.Site.X, chosen.Plan.Site.Y, chosen.Plan.Site.Z);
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
            filter.Clear();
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
        /// The chips of the chosen category, when only one is chosen. A chip shows only when the city has a building of its kind, or when it is
        /// chosen (a chosen chip stays). Fewer than two chips means none: one chip is no choice.
        /// </summary>
        private IReadOnlyList<ServiceKind> VisibleChips()
        {
            if (filter.Count != 1)
            {
                return new ServiceKind[0];
            }

            ViewFilter view = CurrentView();
            List<ServiceKind> shown = ServiceKinds.Of(filter.First())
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
            CitySnapshot snapshot = new(report, city, GameAdvice.Read());
            advice = advisors.SelectMany(a => a.Evaluate(snapshot)).ToList();
            if (activePlan != null)
            {
                // The open proposal follows the new numbers. When it is no longer good advice, it closes.
                activePlan = advice.FirstOrDefault(a => a.Id == activePlan.Id && a.Plan != null);
            }
        }

        private void ClosePlan()
        {
            activePlan = null;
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

        /// <summary>Starts with the categories kept for F6, or with none. Their sub-types are in the settings already.</summary>
        private void RestoreFilter()
        {
            filter.Clear();
            filter.UnionWith(MarkerSet.KeptCategories(settings.keepFilter, settings.keptCategories));
        }

        private void Changed()
        {
            // The kept filter follows the panel. Without a category there is nothing to keep.
            settings.keepFilter &= filter.Count > 0;
            settings.keptCategories = settings.keepFilter ? filter.Select(c => (int)c).ToList() : new List<int>();
            SGModSettings.Save(this, settings);
            Redraw();
        }

        private void Redraw()
        {
            ViewFilter view = CurrentView();
            map.Rebuild(report.Buildings, texts, MarkersView(), settings.showMarkers, selectedLot);
            RedrawOverlay();
            // The same number as the Problems tab without a filter: one card, one problem.
            button?.SetBadge(advice.Count(a => a.IsProblem));
            if (panel.IsOpen)
            {
                panel.Refresh();
            }
        }

        /// <summary>
        /// What the markers and rings show: the panel's filter while the panel is on screen, or always when the player
        /// keeps it for F6. Otherwise every building.
        /// </summary>
        private ViewFilter MarkersView()
        {
            return MarkerSet.For(CurrentView(), panel.IsOpen && panel.IsVisible, settings.keepFilter);
        }

        /// <summary>Service area, open plan (its lots and the plan's site) and rings, from the current report and filter.</summary>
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

            // The open proposal: its lots (red without service, gold with a full building), the site pin and a preview ring.
            if (activePlan != null && view.PassesAdvice(activePlan))
            {
                SitePlan plan = activePlan.Plan.Site;
                Vector3 site = new(plan.X, plan.Y, plan.Z);
                overlay.ShowGap(activePlan.Plan);
                map.SetSuggestion(true, site, planTexts.BuildHere(activePlan.Service.Value), Palette.ForCategory(activePlan.Category));
                overlay.ShowPlanPreview(true, site);
            }
            else
            {
                overlay.ClearGap();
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
            adviceTexts = new AdviceTexts(formatter, texts, GameServices.NameOf);
            planTexts = new PlanTexts(formatter, GameServices.NameOf, GameServices.Money);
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
                    Advice keepPlan = activePlan;
                    bool wasVisible = panel.IsVisible;
                    panel.Close();
                    panel.Open(this, formatter.Get(TextKeys.PanelTitle));
                    panel.SetVisible(wasVisible);
                    selectedLot = keepLot;
                    activePlan = keepPlan;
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
    public class CityAdvisorRunner : MonoBehaviour
    {
        // A marker error stops only the markers. The keys and the panel keep working.
        private bool markersFailed;
        private bool ringsFailed;

        private void Update()
        {
            try { CityAdvisorMod.Instance?.Tick(); }
            catch (Exception e) { CityAdvisorMod.Instance?.LogError(e.ToString()); enabled = false; }
        }

        private void LateUpdate()
        {
            CityAdvisorMod mod = CityAdvisorMod.Instance;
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
