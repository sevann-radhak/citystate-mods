using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Outside;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Layout;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Settings;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Zoning;
using CityAdvisor.src.Game;
using CityAdvisor.src.Game.Fleet;
using CityAdvisor.src.Game.Transit;
using CityAdvisor.src.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

// City Advisor for Citystate Metropolis: read-only advice about the city (public services for now).
// Composition root: creates the parts and wires them. The rules live in Core, the game access in Game,
// and the windows in UI.
namespace CityAdvisor.src
{
    public class CityAdvisorMod : SGCodeMod, IPanelHost
    {
        private const int SettingsSchema = 7;
        private readonly SaveDebounce settingsSave = new();   // R-08: settings.json is written 0.5 s after the last change

        private const float VehicleSeconds = 0.25f;   // Vehicles are read at most 4 times per second
        private const float DefaultRingStrength = 0.08f;
        private const float MinRingStrength = 0.02f;
        private const float MaxRingStrength = 0.30f;
        private const float RingStep = 0.01f;
        private const float DefaultTextScale = 1f;
        private const float MinTextScale = 0.8f;
        private const float MaxTextScale = 1.5f;
        private const float TextScaleStep = 0.1f;
        private const float WelcomeDelay = 3f;       // Seconds after the city is ready before the welcome tour opens

        public static CityAdvisorMod Instance;

        public CityAdvisorSettings settings;
        /// <summary>True when settings.json could not be read: the defaults are used, and the file is written again only after a setting changes.</summary>
        private bool settingsDamaged;
        /// <summary>The player changed something since the load (SaveSettings): a damaged file may be replaced, after a copy to .bak.</summary>
        private bool settingsEdited;
        public SGModKey markersKey;   // Shows or hides the markers. Key names stay in English.
        public SGModKey windowKey;    // Opens or closes the panel
        private IReadOnlyList<OtherModBuilding> otherModBuildings = Array.Empty<OtherModBuilding>();   // Design 2.4, from the last scan
        private IReadOnlyList<CityAdvisor.src.Core.Domain.PrivateSchool> privateSchools = Array.Empty<CityAdvisor.src.Core.Domain.PrivateSchool>();   // 2.1.0

        private readonly GameReader reader = new();

        // 1.8.0: what other mods publish about lots (a fire). Made when the mod starts; logs go to the game's log.
        private LotEvents lotEvents = new();

        // The panel shows the cards of every advisor (AnalysisPipeline). A new domain (traffic, taxes, zoning) is one more entry.
        private readonly NetworkHistory networkHistory = new();   // Monthly network loads, for the "critical soon" forecast
        private IReadOnlyList<Advice> advice = new Advice[0];
        private readonly MapMarkers map = new();
        private readonly ServicePanel panel = new();
        private readonly CoverageOverlay overlay = new();
        private ModButton button;
        private readonly UsageHistory history = new();
        private readonly CityTrendHistory cityTrends = new();

        /// <summary>1.6.0 §3.2: the follow-ups of the changes ("before → after") and the cards the panel shows.</summary>
        private readonly ResultTracker resultTracker = new();

        /// <summary>1.6.0 §3.8: the four histories as one file, and what keeps that file safe between a load and the saves.</summary>
        private readonly CityHistory savedHistory;
        private readonly HistoryVault vault = new();
        private const int HistoryRetryMax = 24;          // 1.7.0 A1: 24 tries, 5 s apart: 2 minutes
        private const float HistoryRetryEvery = 5f;
        private int historyRetries;
        private float nextHistoryRetry;
        private IReadOnlyList<ResultCard> resultCards = new ResultCard[0];
        private readonly FleetIdleTracker fleetIdle = new();   // Scans in a row with no bus of a depot in use
        private InsightTexts insight;
        private bool monthDue;     // A new month started: the next scan records one history sample
        private TextFormatter formatter;
        private ProblemTexts texts;
        private AdviceTexts adviceTexts;
        private PlanTexts planTexts;
        private CityReport report = Empty();
        private ZoneGuide zoneGuide;   // 1.6.0 §4.3: where to zone for jobs, from the last scan. Null when not known
        private readonly HashSet<Category> filter = new();   // Chosen categories. Empty = all.
        // What the bottom box shows (SPEC v8.5): one building or one problem card, never both.
        private readonly PanelSelection selection = new();

        /// <summary>The selected building; -1 when none. Setting it replaces a selected problem.</summary>
        private int selectedLot
        {
            get => selection.Kind == SelectionKind.Building ? selection.Lot : -1;
            set
            {
                if (value >= 0)
                {
                    selection.ChooseBuilding(value);
                }
                else if (selection.Kind == SelectionKind.Building)
                {
                    selection.Clear();
                }
            }
        }

        private bool routeShown;        // "Show route" of the vehicle card is on
        private string routeShownKey;   // The route on the map now: path and fleet
        private string routeLoggedKey;  // The last route written to Player.log ("Route: ...")
        private float routeRetryAt;     // A route without points is read again after this time
        private Vector3? destinationFocus;   // "Go to destination": the ring "Destination" on the end of the route (SPEC v8.8, 2)
        private int destinationFocusPath = -1;   // The route of that ring: a new route takes the ring away
        private string destinationKey;       // The route whose destination lot and name are known: path and its length
        private int destinationLot = -1;     // The lot at the end of that route; -1 when none was found
        private string destinationName;      // Its name or lot type; null when unknown
        private bool catchmentHidden;   // F6 off hides the service area; the next selection or F6 on shows it again
        private Advice activePlan;      // The advice whose proposal is open on the map, if any

        private bool cityReady;
        private bool busy;        // Another game tool or menu is open
        private int lastBusyFrame;   // 2.2.1: the last frame a game tool or menu was open (see RightClickRules.AfterToolFrames)
        private bool uiOff;       // 1.9.0 D: the game's UI was hidden (key U) at the last tick
        private bool focusAll;   // The focus shows the homes of all the city alerts
        private int focusAllCount;
        private readonly AlertSlots alertSlots = new(Palette.AlertColours.Length);   // 2.1.0: a card keeps its colour while the focus "all" is open
        private const string FocusAllId = "focus|all";
        // 2.3.0 §4.3: the bus guide of the chosen card, from the moment a game tool opens until the mod is shown again.
        private Advice guideCard;                 // The card the guide belongs to. Null when no guide runs
        private CityAdvisor.src.Core.Transit.GuideInfo guideInfo;
        private Vector2Int[] guideRoute;          // The game's own route list when the guide started (the game puts a new list when a stop moves)
        private IReadOnlyList<CongestedRoad> guideRoads;   // The card's streets: kept, a later scan may drop the card
        private bool guideConnected;              // Lanes: the lanes were connected when the guide started
        private bool guideExit;                   // Lanes: the link is an exit (its fix is the exit one)
        private string guideShown;                // The step and line the guide last drew: only a change redraws
        private float nextGuideCheck;             // The game is read 4 times a second, not every frame
        private const float GuideCheckSeconds = 0.25f;
        private const float RoadLift = 0.5f;      // Metres over the road, for a ring on a junction
        private bool focusOnly;  // A card's homes are the only layer on the map ("Show homes"): nothing saved, nothing else changed
        private bool uiHidden;    // Panel, markers and drawings are hidden for that tool
        private bool tourHidesMap;   // The welcome tour or the news window is open: markers and map drawings step aside
        private bool loadingNow;     // The game's loading screen is up: nothing of the mod is drawn

        /// <summary>True when the map drawings (markers, rings, layers, vehicles, jam bands) must not show: a game tool, the tour or the news window.</summary>
        private bool MapSuppressed => uiHidden || tourHidesMap || loadingNow;

        /// <summary>True while the game's loading screen is up (read by the runner: it draws nothing then).</summary>
        internal bool IsLoading => loadingNow;
        private bool inspectorOpen;   // The game's own building panel is open: ours steps aside
        private readonly SettingsPanel settingsPanel = new();
        private readonly NewspaperPanel newspaper = new();   // 2.5.0: the yearly paper
        private bool paperTried;                             // The edition of the last year was tried once in this city (old saves)
        private int paperWaits;                              // Scans after a load that found the game's table not ready
        private const int PaperTries = 20;
        private readonly WelcomePanel welcome = new();   // The welcome tour (SPEC welcome-tour)
        private float cityReadyAt;                        // Time of OnCityReady: the tour waits WelcomeDelay after it
        private float startupWaited;                      // 1.7.0 A5: seconds the tour waited for another open window (see StartupMayOpen)
        private bool startupClear;                        // R7: the gate has opened in this city: the window search stops
        private bool canvasesLogged;                      // 1.7.0 A4 step 1: the canvases of this city are in the log
        private UnityEngine.UI.Button toolButton;         // 1.7.0 A4: the game's toolbar button of the mod (AddToolButton), when it was made

        // Transit and nature map layers (v8.2). One source per transit mode.
        private readonly IReadOnlyList<ITransitSource> transitSources = new ITransitSource[] { new BusTransitSource() };
        private readonly MapLayers layers = new();
        private IReadOnlyList<TransitLine> transitLines = new TransitLine[0];
        private bool trafficSettling;   // 1.6.0 §1.9.3: the traffic is still measured (before the first 20 passes), with bus lines
        private IReadOnlyList<NatureSource> natureSources = new NatureSource[0];
        private bool transitShown;          // The transit layer is on the map now
        private bool natureShown;           // The nature layer is on the map now
        private bool healthShown;           // The homes at risk are on the map now
        private string focusId;             // The card whose homes have pulsing rings ("Go to the home" / "Show homes")

        // 1.6.0 §1.4: a focus on a line card (streets, junction, detour) keeps its card while the line settles after an edit.
        private Advice focusKept;                                   // The last card of the focus that is a line card (null when none)
        private IReadOnlyList<CongestedRoad> focusKeptRoads = Array.Empty<CongestedRoad>();
        private bool focusReading;                                  // The focus waits while its line settles ("Reading the line again")
        private string focusNotice;                                 // The notice of a focus that closed: the line is done, or the advice is no longer needed
        private double focusBusLaneStart;                           // The bus lane metres of the focused line when the focus started
        private int focusLineNumber;                                // The number of the focused line, for the notice
        // Vehicles on the map (v8.4)
        private readonly FleetReader fleetReader = new();
        private readonly VehicleMarkers vehicleMarkers = new();
        private readonly VehicleFollow follow = new();   // The clicked vehicle (its card) and the camera follow (v8.5)
        private readonly VehicleCard card = new();
        private FleetTexts fleetTexts;
        private FleetSummary fleetSummary = FleetSummary.Empty;
        private List<VehicleSnapshot> vehicles = new();            // 1.8.0: the game's vehicles and the other mods' vehicles, drawn and followed
        private List<VehicleSnapshot> gameVehicles = new();        // 1.8.0: the game's own vehicles (the checks and the log use these)
        private List<VehicleSnapshot> outsideVehicles = new();     // 1.8.0: vehicles of another mod (fire trucks), read by ReadOutside
        private OutsideFleet outsideFleet = new();                  // 1.8.0: set when the mod starts (it logs through LogWarning)
        private OutsideTransit outsideTransit = new();              // The ferry lines of another mod (citystate.transit.v1). Set again when the mod starts
        private OutsideStatus outsideStatus = new();                // 2.7.0 C1: the status rows of another mod (citystate.status.v1). Set again when the mod starts
        private IReadOnlyList<CityAdvisor.src.Core.Outside.StatusRow> cityStatus = Array.Empty<CityAdvisor.src.Core.Outside.StatusRow>();   // 2.7.0: of the last scan
        private IReadOnlyList<OutsideLine> ferries = Array.Empty<OutsideLine>();   // Of the last scan. Empty without that mod: nothing about ferries shows
        private FerryText ferryText;
        private readonly AlertSignal alertSignal = new();           // 2.4.0: official alert counts for other mods (citystate.advisor.alerts.v1)
        private readonly FollowRelease followRelease = new();       // 1.8.0: a click on another button stops the camera follow
        private float lastOutside = -100f;
        private bool outsideParkedSeen;   // 1.8.0: a parked truck of another mod was read in this city (shows the "parked" option)
        private Dictionary<int, TransitLine> linesById = new();
        private readonly PositionCheckGate positionCheck = new();   // Vehicle position check: failed = markers hidden, retried every 30 s
        private float lastVehicles = -100f;
        private readonly System.Diagnostics.Stopwatch fleetClock = new();
        private double readMs, drawMs, readMaxMs, drawMaxMs;
        private int readCount, drawCount;
        private bool frameTimeLogged;
        private int highlightLine = -1;
        private int hoverFrame;
        private bool dirty;
        private float lastFerryCheck = -100f;   // CD3i: when the names of the other mod's lines were last compared
        private const float FerryCheckPause = 2f;
        private float lastScan = -100f;   // When the last scan started (the throttle). float.NegativeInfinity: the next one starts at once.

        // ---- The scan (design 1.4 and 1.5): read over several frames, analysed on a worker thread, applied on the main thread ----
        private const double ReadBudgetMs = 2.0;       // Time of the game read in one frame
        private const float PanelOpenMaxAge = 2f;      // F9 and F6 open with the last report; an older one starts a new scan
        private readonly RoadReader roadReader = new();
        private readonly PipelineMemory memory = new();
        private ScanJob scanJob;                       // Made in OnLoad
        private readonly LaneGraphReader laneGraphReader = new();   // 1.5.0 P5: the game's lane graph, copied now and then
        private readonly CityAdvisor.src.Core.Transit.TransitFallback transitFallback = new();   // 1.7.0 A2
        private readonly CityAdvisor.src.Core.Robustness.LogLimiter transitLog = new();          // 1.7.0 A2
        private readonly CityAdvisor.src.Game.Transit.WideningReader wideningReader = new();     // 1.7.0 B5.5: the corridor's buildings in the way
        // 2.6.0 C: "Where to zone". One class at a time; the reader works in small steps, like the widening reader.
        private readonly CityAdvisor.src.Game.ZoneMapReader zoneReader = new();
        private TaxClass? zoneOpen;                                  // The class whose places are open. Null: none
        private ZoneAnswer zoneAnswer;                               // Its answer; the last one stays while a new read runs
        private IReadOnlyList<ZoneHome> zoneHomes = Array.Empty<ZoneHome>();
        private IReadOnlyList<RoadSnapshot> zoneRoads = Array.Empty<RoadSnapshot>();
        private bool zoneDrawn;                                      // The map shows the zone streets and their numbers
        private readonly System.Diagnostics.Stopwatch widenClock = new();
        private int widenRoads, widenFrames;
        private double widenMaxMs;
        private bool widenBlockLogged;             // 1.7.0 B6 diagnostics: the pause of this read is logged once
        private string widenLine = string.Empty;   // 1.7.0 B6: the line of the card and the pins of the last read that ended
        private readonly List<(Vector3 At, Category? Category, int NativeType)> widenPins = new();
        private bool widenDrawn;                   // False until the first result of this focus is drawn
        private bool transitUnreadNow;                                                            // 1.7.0 A2: the last transit read had a failed line
        private System.Threading.Tasks.Task<AnalysisOutput> pending;   // The analysis on the worker; one at a time
        private PendingScan pendingScan;
        private bool forceFull;                        // The next analysis runs in full (a new month, a new language)
        private bool redrawAfterApply;                 // Apply never redraws in its own frame (F2): the next frame does
        private float lastApplied = -100f;             // Time of the last applied result
        private long heapAtScanStart;
        private double lastWorkerMs;
        private bool lastReused;
        private int lastFrames;
        private double lastReadMs, lastReadMaxMs;
        private TransitAdviceResult busResult;         // The bus advice of the last applied scan (roads and homes to draw)
        private IReadOnlyList<LotPoint> busLots = Array.Empty<LotPoint>();   // The lots its UncoveredHomeLots point into

        /// <summary>What the host keeps of a scan while its analysis runs on the worker thread.</summary>
        private sealed class PendingScan
        {
            public ScanResult Read;
            public AnalysisInput Input;
            public ulong Fingerprint;
            public bool Reused;
            public bool NewMonth;   // 2.5.0: this scan made the sample of a month
        }
        private int ringsLogged = -1;   // Last building count written to the log (once per change)

        // IPanelHost
        CityReport IPanelHost.Report => report;
        IReadOnlyList<TransitLine> IPanelHost.TransitLines => transitLines;
        IReadOnlyList<OutsideLine> IPanelHost.Ferries => ferries;
        IReadOnlyList<CityAdvisor.src.Core.Outside.StatusRow> IPanelHost.CityStatus => cityStatus;   // 2.7.0 C1
        FerryText IPanelHost.FerryText => FerryWords();
        bool IPanelHost.TrafficSettling => trafficSettling;
        int IPanelHost.HighlightLine => highlightLine;

        void IPanelHost.ShowStop(MapPoint at)
        {
            // 2.7.0 rev 1: a row without a height (City Challenges 1.7.0 sends no y) gets the terrain's height, or no move at all.
            float y = at.Y;
            if (float.IsNaN(y))
            {
                try
                {
                    y = Raycaster._.GetTerrainHeightAt(new Vector3(at.X, 0f, at.Z));
                }
                catch (Exception)
                {
                    return;
                }
                if (float.IsNaN(y))
                {
                    return;
                }
            }
            GameServices.GoTo(at.X, y, at.Z, panel.ScreenRect());   // 2.5.1: the line stays chosen
        }

        void IPanelHost.FocusLine(int lineId)
        {
            if (highlightLine == lineId)
            {
                highlightLine = -1;
            }
            else
            {
                ClearVehicle();   // The camera goes to the line
                highlightLine = lineId;
                TransitLine line = MapLine(lineId);
                IReadOnlyList<MapPoint> points = line?.Points.Count > 1 ? line.Points : line?.Stops;   // A ferry line with no route: its piers
                if (points != null && points.Count > 1)
                {
                    // 1.5.0: the whole line on screen, beside the panel.
                    GameServices.Frame(points.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(), panel.ScreenRect());
                }
                else if (line?.Centre is MapPoint centre)
                {
                    GameServices.MoveTo(centre.X, centre.Y, centre.Z);
                }
            }
            Redraw();
        }
        IReadOnlyList<Advice> IPanelHost.Advice => advice;
        CityAdvisor.src.Core.City.CoachInputs IPanelHost.CoachInputs => coachInputs;

        // The version check of the game (F8): what is off, and the text of the notice. Contract first, then the scan notice.
        private CityAdvisor.src.Core.Robustness.ContractState contract = CityAdvisor.src.Core.Robustness.ContractState.Ok;
        private string scanNotice;

        CityAdvisor.src.Core.Robustness.ContractState IPanelHost.Contract => contract;

        // 1.7.0 A3: a read failure shows before a layer failure.
        string IPanelHost.Notice => ContractNotice() ?? scanNotice ?? LayerNotice();

        (string Markers, string Panel) IPanelHost.KeyLabels => (KeyLabel(markersKey), KeyLabel(windowKey));
        IReadOnlyList<OtherModBuilding> IPanelHost.OtherModBuildings => otherModBuildings;
        IReadOnlyList<CityAdvisor.src.Core.Domain.PrivateSchool> IPanelHost.PrivateSchools => privateSchools;
        IReadOnlyList<CityAdvisor.src.Core.City.CitySample> IPanelHost.CitySamples => cityTrends.Samples;
        int? IPanelHost.CitySamplesMonth => savedHistory?.LastMonth;

        /// <summary>1.8.1: the keys of City Advisor that another mod also uses. Null when the game's list cannot be read.</summary>
        private List<(SGModKey Key, string Owner)> KeyClashes()
        {
            try
            {
                var clashes = new List<(SGModKey Key, string Owner)>();
                var keys = SGModAPI.Keys
                    .Select(k => (Owner: k.mod?.Mod?.Title ?? k.mod?.Name, Key: (int)k.key, Self: ReferenceEquals(k, markersKey) || ReferenceEquals(k, windowKey)))
                    .ToList();
                foreach (SGModKey mine in new[] { markersKey, windowKey })
                {
                    foreach (string owner in CityAdvisor.src.Core.Robustness.KeyClash.OwnersOf((int)mine.key, keys))
                    {
                        clashes.Add((mine, owner));
                    }
                }
                return clashes;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Design 2.5: one line per City Advisor key that another mod also uses. Empty when none does. A failure gives no lines.</summary>
        private List<string> KeyClashTexts()
        {
            return (KeyClashes() ?? new List<(SGModKey Key, string Owner)>())
                .Select(c => formatter.Get(TextKeys.ConfigKeyClash, KeyLabel(c.Key), c.Owner))
                .ToList();
        }

        /// <summary>The short name of the key the player set for an action (the game's own binding).</summary>
        private static string KeyLabel(SGModKey key)
        {
            try
            {
                return CityAdvisor.src.Core.Robustness.KeyNames.Short(key?.key.ToString());
            }
            catch (Exception)
            {
                return "\u2014";
            }
        }

        /// <summary>The notice of the game check: what is off. Null when everything matches.</summary>
        private string ContractNotice()
        {
            IReadOnlyList<string> off = contract.OffKeys();
            return off.Count == 0
                ? null
                : formatter.Get(TextKeys.NoticeUpdate, string.Join(", ", off.Select(k => formatter.Get(k))));
        }

        ViewFilter IPanelHost.View => CurrentView();
        IReadOnlyCollection<Category> IPanelHost.Filter => filter;
        bool IPanelHost.KeepsFilter => settings.keepFilter;
        IReadOnlyList<ServiceKind> IPanelHost.ChipKinds => VisibleChips();
        int IPanelHost.SelectedLot => selectedLot;
        string IPanelHost.SelectedProblem => selection.Kind == SelectionKind.Problem ? selection.ProblemId : null;
        bool IPanelHost.IconsShown => settings != null && settings.showMarkers;

        void IPanelHost.ToggleIcons()
        {
            ToggleMarkers();   // The same as F6
        }

        void IPanelHost.SelectProblem(string adviceId)
        {
            // 2.3.0: a click on the text of the card that is on the map opens or closes the card only: its line and pins stay.
            if (!focusOnly || focusAll || focusId != adviceId)
            {
                ClosePlan();
            }
            ClearVehicle();
            if (selection.Kind == SelectionKind.Problem && selection.ProblemId == adviceId)
            {
                selection.Clear();
            }
            else
            {
                selection.ChooseProblem(adviceId);
            }
            Redraw();
        }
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

            ClosePlan();
            ClearVehicle();
            selection.Clear();   // A new sub-type view: the detail closes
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

        string IPanelHost.MoneyCents(float value)
        {
            return GameServices.MoneyCents(value);
        }

        string IPanelHost.GameText(string key)
        {
            return GameServices.GameText(key) ?? key;
        }

        void IPanelHost.SetSort(BuildingSort sort)
        {
            settings.sortKey = (int)sort;
            Changed();
        }

        void IPanelHost.SetStatusFilter(BuildingFilter filter)
        {
            ClosePlan();
            selection.Clear();   // A new status view: the detail closes (a new sort does not)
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

        Sprite IPanelHost.IconFor(Category category, ServiceKind kind)
        {
            return GameServices.IconFor(category, kind);
        }

        public CityAdvisorMod()
        {
            savedHistory = new CityHistory(history, cityTrends, networkHistory, resultTracker.Follow);
        }

        public override void OnLoad()
        {
            Instance = this;
            Log(Scrub("City Advisor " + typeof(CityAdvisorMod).Assembly.GetName().Version.ToString(3) + " loaded."));
            settings = new CityAdvisorSettings();
            SettingsStore.LoadResult loaded = SettingsStore.Load(SettingsFolder, settings);
            settingsDamaged = loaded == SettingsStore.LoadResult.Damaged;
            if (settingsDamaged)
            {
                LogWarning("settings.json cannot be read: the defaults are used. The file is written again only after a setting changes.");
            }
            if (settings.schema < 2)
            {
                // R-08: an old file is replaced by the defaults (a missing file is not a reset). Say so in the log first.
                if (loaded == SettingsStore.LoadResult.Loaded)
                {
                    LogWarning("settings.json has schema " + settings.schema + " (older than 2): the settings are reset to the defaults.");
                }
                settings = new CityAdvisorSettings();
            }
            settings.theme = SettingsStore.StartTheme(loaded, settings.theme);   // 2.0.0: dark for a new player only

            GameServices.Diagnostics = settings.diagnostics;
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
            if (settings.schema < 5)
            {
                // v5 map layers: every layer on. The other choices of the file stay as they were.
                settings.transitLayers = new List<TransitLayerSettings>();
                settings.showNatureSources = true;
                settings.showLowNature = true;
                changed = true;
            }
            if (settings.schema < 6)
            {
                // v6 vehicles: buses and garbage trucks on, the other fleets off. Other choices stay.
                settings.fleetLayers = new List<FleetLayerSettings>();
                changed = true;
            }
            if (settings.schema < 7)
            {
                // v7: school buses, ambulances and police cars are on in their filters, as buses and garbage trucks.
                settings.fleetLayers ??= new List<FleetLayerSettings>();
                foreach (FleetKind kind in FleetKinds.All)
                {
                    FleetLayerSettings.For(settings.fleetLayers, kind).showVehicles = true;
                }
                changed = true;
            }
            if (settings.schema != SettingsSchema)
            {
                settings.schema = SettingsSchema;
                changed = true;
            }
            if (changed && !settingsDamaged)
            {
                WriteSettings();
            }

            settings.markerScale = Mathf.Clamp(settings.markerScale, 0.6f, 1.6f);
            settings.ringOpacity = settings.ringOpacity <= 0f ? DefaultRingStrength : Mathf.Clamp(settings.ringOpacity, MinRingStrength, MaxRingStrength);
            settings.textScale = TextScaleOf(settings.textScale);
            ServicePanel.TextScale = settings.textScale;
            settings.subTypes ??= new List<int>();
            settings.transitLayers ??= new List<TransitLayerSettings>();
            foreach (ITransitSource source in transitSources)
            {
                _ = TransitLayerSettings.For(settings.transitLayers, source.Mode);
            }
            settings.fleetLayers ??= new List<FleetLayerSettings>();
            foreach (FleetKind kind in FleetKinds.All)
            {
                _ = FleetLayerSettings.For(settings.fleetLayers, kind);
            }
            settings.language = LanguageCatalog.PickedOrNull(settings.language);
            settings.seenNew ??= new List<string>();
            Palette.SetTheme((UiTheme)settings.theme);   // Before any window exists: nothing to rebuild yet
            Palette.ThemeChanged += OnThemeChanged;
            settings.icon ??= new IconPlacement();
            button = new ModButton(settings.icon, TogglePanel, LogWarning, SaveSettings);
            markersKey = SGModAPI.RegisterKey(this, "markers", "City Advisor: markers", KeyCode.F6);
            windowKey = SGModAPI.RegisterKey(this, "window", "City Advisor: panel", KeyCode.F9);

            lotEvents = new LotEvents(null, LogWarning);   // 1.8.0
            outsideFleet = new OutsideFleet(null, LogWarning);
            outsideTransit = new OutsideTransit(null, LogWarning);
            outsideStatus = new OutsideStatus(null, LogWarning);   // 2.7.0 C1
            SignalStep("publish", alertSignal.Publish);   // 2.4.0
            reader.HeldLots = lot => lotEvents.IsHeld(lot);   // 1.8.0: burned lots are not free land
            formatter = new TextFormatter(new GameTextSource(), key => LogWarning("Missing text key: " + key));
            texts = new ProblemTexts(formatter, GameServices.Money);
            adviceTexts = new AdviceTexts(formatter, texts, GameServices.NameOf, GameServices.Money, k => GameServices.GameText(k) ?? k, GameServices.MoneyCents);
            planTexts = new PlanTexts(formatter, GameServices.NameOf, GameServices.Money);
            insight = new InsightTexts(formatter);
            fleetTexts = new FleetTexts(formatter);

            // The last change before the game closes is written too (R-08).
            Application.quitting += FlushSettings;

            // The game raises this event when the player changes the language: texts refresh at once.
            Loc.OnLanguageChanged += ApplyLanguage;

            // Refresh when the city changes. The scan is throttled (see Tick).
            SGModAPI.PassCompleted += () => { dirty = true; CheckLotQueue(); };
            // A lot built or removed while the read runs over several frames: the job drops the removed ones and asks for a new scan.
            scanJob = new ScanJob(reader, ReadTransit, roadReader.Read, LanesFor, () => transitUnreadNow);
            SGModAPI.LotBuilt += _ => { scanJob.NoteLotBuilt(); dirty = true; };
            SGModAPI.LotRemoved += lot => { scanJob.NoteLotRemoved(LotIndexOf(lot)); dirty = true; };
            // Road edits can move a bus route: its cached shape is sampled again at the next scan, and the roads are read again.
            SGModAPI.RoadNetworkChanged += () =>
            {
                foreach (ITransitSource source in transitSources) { source.Invalidate(); }
                roadReader.Invalidate();
                dirty = true;
            };
            // The vehicles of the map are copied here, the only moment the traffic jobs do not write them (CodeMods.md, Traffic).
            SGModAPI.TrafficUpdated += () => fleetReader.CopyAgents();
            SGModAPI.TrafficUpdated += () => homeNow.Copy();   // 2.2.0: the "Now" line of the story, read at the same moment
            // A new month: one history sample per building at the next scan.
            SGModAPI.MonthStarted += () => { monthDue = true; dirty = true; CityAdvisor.src.Game.CityOverviewReader.BalanceConfirmed = true; };
            // Escape: the mod clears its selection first; the game opens its menu only when the mod used nothing.
            SGModAPI.EscapeHandlers.Add(() => Instance != null && Instance.ConsumeEscape());
        }

        public override void OnSceneReady()
        {
            cityReady = false;
            diagScans = 0;
            selection.Clear();
            RestoreFilter();
            activePlan = null;
            catchmentHidden = false;
            busy = false;
            uiHidden = false;
            uiOff = false;
            monthDue = false;
            CityAdvisor.src.Game.CityOverviewReader.BalanceConfirmed = false;   // 1.3.0: provisional until the first new month
            // Trend arrows: Unicode when the game font has the glyphs (fallbacks included), plain signs otherwise.
            insight.Arrows = GameServices.HasArrowGlyphs() ? InsightTexts.ArrowSet.Unicode : InsightTexts.ArrowSet.Ascii;
            ApplyLanguage();
            GameServices.IconsFolder = Path.Combine(Folder, "Icons");
            tourHidesMap = false;
            map.Create(OnMarkerClicked, GameServices.IconFor, GameServices.BuildingIcon);
            map.ForceHidden = loadingNow;   // A city that opens behind the loading screen starts with nothing on the map
            map.TooltipOf = BuildingTooltip;
            vehicleMarkers.Create(map, OnVehicleClicked);
            follow.Clear();
            card.Create(map.VehicleCardRect, ToggleFollow, ClearVehicle, GoToDestination, ToggleRoute);   // 1.8.1: its own canvas
            homeCard.Create(map.CardRect, FoldHomeCard, HideHomeCard, OpenCityClass, UnfoldHomeCard, ShowHomeStory, StepHousehold, GoToStoryLot);   // 1.7.0 A6: its own canvas, at the windows' order (1.9.0 A: fold, unfold)
            homeCardLot = homeCardClosedLot = homeCardForcedLot = -1;
            lotQueueContradictions = lotRuleContradictions = lotWorkContradictions = lotBrakeContradictions = 0;
            lotHeldLot = -1;
            ForgetLotList();
            lotListFailed = false;
            overlay.Create();
            overlay.SetRingStrength(settings.ringOpacity);
            layers.Create();
            map.StopPinsCleared += layers.ClearGuides;   // The guide lines of the stop proposals go with their pins
            highlightLine = -1;
            GameObject host = new("City Advisor");
            _ = host.AddComponent<CityAdvisorRunner>();
            string iconPath = Path.Combine(Folder, "icon.png");
            Sprite icon = File.Exists(iconPath) ? SGModAPI.LoadSprite(iconPath) : null;
            modIcon = icon;   // 1.9.0 A: the folded home card shows it
            string tooltip = formatter.Get(TextKeys.ToolbarTooltip);
            // Our own floating icon, and (1.9.0 C) the game's toolbar button too, always: it hides with the game's windows (Tick).
            _ = button.Create(icon, tooltip);
            toolButton = SGModAPI.AddToolButton(icon, tooltip, TogglePanel);   // 1.7.0 A4: hidden while the game is busy
        }

        public override void OnCityReady(bool loadedFromSave)
        {
            contractChecked = false;   // The game check runs at the first Tick of this city
            keyNoticeChecked = false;   // 1.8.1
            ResetPipeline();           // A result of the city before is dropped
            SignalStep("clear", alertSignal.Clear);   // 2.4.0: the new city's first scan is its base
            cityReady = true;
            cityReadyAt = Time.realtimeSinceStartup;
            startupWaited = 0f;   // 1.7.0 A5: the wait for the startup window starts again in each city
            startupClear = false;  // R7: searched again in this city
            canvasesLogged = false;   // 1.7.0 A4 step 1: logged again in this city
            Guard(() => overlay.GroundChanged());   // 2.2.1: a new city, new ground
            dirty = true;
            if (settings.newCityLoads < WhatsNew.ChipCityLoads)
            {
                settings.newCityLoads++;   // The NEW chips go away after three loads
                settingsSave.Request(Time.unscaledTime);   // Not a choice of the player: it does not replace a damaged file
            }
        }

        public override void OnSceneUnloading()
        {
            FlushSettings();
            cityReady = false;
            diagScans = 0;
            contractChecked = false;
            contract = CityAdvisor.src.Core.Robustness.ContractState.Ok;
            expensesCheck = new CityAdvisor.src.Core.Robustness.SelfCheck();
            crimeCheck = new CityAdvisor.src.Core.Robustness.SelfCheck();
            wealthCheck = new CityAdvisor.src.Core.Robustness.SelfCheck();
            classCheck = new CityAdvisor.src.Core.Robustness.SelfCheck();
            wealthRound = 0;
            pulseChecked = false;
            toolPlan = false;
            scanNotice = null;
            toolButton = null;   // S2: the button of the city that closes is not used again
            markersLayerFailing = false;   // R3: a layer notice of this city does not reach the next one
            ringsLayerFailing = false;
            layerNoticeShown = false;
            panel.Close();
            settingsPanel.Close();
            welcome.Close();   // Not marked as done: the tour comes back in the next city while it is not finished
            newspaper.Close();   // 2.5.0: its editions belong to the city that closes
            paperTried = false;
            paperWaits = 0;
            keyNoticeOpen = false;   // 1.8.1
            newsSession.Reset();   // The news were marked when they were shown: they do not come back in the next city
            welcomeResume = 0;
            button.Destroy();
            follow.Clear();
            card.Destroy();
            GameServices.KeepTooltipAlive(map.CanvasRect);   // Before our objects with a tooltip go
            homeCard.Destroy();
            vehicleMarkers.Destroy();
            map.Destroy();
            overlay.Destroy();
            layers.Destroy();
            transitLines = new TransitLine[0];
            natureSources = new NatureSource[0];
            foreach (ITransitSource source in transitSources)
            {
                source.Invalidate();
            }
            transitShown = false;
            natureShown = false;
            highlightLine = -1;
            vehicles = new List<VehicleSnapshot>();
            fleetSummary = FleetSummary.Empty;
            positionCheck.Reset();   // A new city is checked again
            linesById = new Dictionary<int, TransitLine>();
            ResetPipeline();
            selection.Clear();
            RestoreFilter();
            ClosePlan();   // The focus and its notice belong to the city that closes
            EndGuide();    // 2.3.0 §4.3: the guide belongs to the city that closes too
            trafficSettling = false;
            catchmentHidden = false;
            busy = false;
            uiHidden = false;
            uiOff = false;
            // The next city starts clean: F6 before its first scan must not draw the old city (audit B-01).
            report = Empty();
            zoneGuide = null;
            advice = new Advice[0];
            SignalStep("clear", alertSignal.Clear);   // 2.4.0
            dirty = true;
            scanFailures = 0;
            scanPause = ScanPause;
            // The history is kept until the scene unloads: a save loaded before the scene is ready keeps it.
            savedHistory.Clear();
            vault.Clear();
            monthDue = false;
            resultTracker.Clear();   // 1.6.0 §6 rule 4: a new city starts with no follow-ups
            resultCards = new ResultCard[0];
            fleetIdle.Clear();
        }

        /// <summary>Saves the usage history with the city.</summary>
        public override void OnSave(string folder)
        {
            FlushSettings();
            // It never throws: an exception here could cancel the save of the whole city (HistoryVault).
            LogHistory("saved", vault.Save(new HistoryFolder(folder), savedHistory));
        }

        /// <summary>One line for the log. A problem is always written; a good load or save only with the diagnostics on.</summary>
        private void LogHistory(string what, HistoryReport done)
        {
            switch (done.Outcome)
            {
                case HistoryOutcome.Damaged:
                    LogWarning("History damaged (" + done.Bytes + " bytes): the next save keeps it as " + HistoryVault.BackupName + " and starts a new one.");
                    break;
                case HistoryOutcome.Newer when what == "loaded":
                    LogWarning("History is of a newer mod version (" + done.Bytes + " bytes): kept as it is, and no history is recorded in this session.");
                    break;
                case HistoryOutcome.Unreadable:
                case HistoryOutcome.Failed:
                    LogError("History not " + what + ": " + done.Error);
                    break;
            }
            Diag("History " + what + ": " + done.Outcome + ", " + cityTrends.Samples.Count + " months, " + resultTracker.Follow.Items.Count
                + " follow-ups, " + history.Count + " buildings, last month " + (savedHistory.LastMonth?.ToString() ?? "-") + ", " + done.Bytes + " bytes");
        }

        /// <summary>Loads the histories of the city.</summary>
        public override void OnLoadData(string folder)
        {
            historyRetries = 0;
            nextHistoryRetry = Time.unscaledTime + HistoryRetryEvery;   // R5: the first retry comes 5 s after the load
            LogHistory("loaded", vault.Load(new HistoryFolder(folder), savedHistory));
        }

        /// <summary>
        /// 1.7.0 A5: the tour and the news wait while another window is open, 30 s at most. The wait is counted only in the frames
        /// where the startup window would otherwise open (no game tool open).
        /// </summary>
        private bool StartupMayOpen()
        {
            if (startupClear)
            {
                return true;   // R7: the gate opened once in this city: no more window search
            }
            Transform[] own = { panel.WindowRect, settingsPanel.WindowRect, welcome.WindowRect, newspaper.WindowRect };
            bool otherOpen = Game.GameBusy.OtherWindowOpen(own);
            if (CityAdvisor.src.Core.Robustness.StartupGate.MayOpen(otherOpen, startupWaited))
            {
                startupClear = true;
                return true;
            }
            startupWaited += Time.unscaledDeltaTime;
            return false;
        }

        /// <summary>
        /// 1.7.0 A4 step 1 (diagnostics only): the name, layer and order of the three canvases that decide what covers what: the
        /// game's alerts, the canvas of the mod's windows (its root canvas), and the mod's map overlay. Read them in the log.
        /// </summary>
        private void DiagCanvases()
        {
            try
            {
                Canvas alerts = MainInterface._?.alertCanvas;
                Transform windowParent = SGModUIResources._?.parent;
                Canvas windows = windowParent != null ? windowParent.GetComponentInParent<Canvas>() : null;
                Canvas overlay = Resources.FindObjectsOfTypeAll<Canvas>().FirstOrDefault(c => c != null && c.name == "City Advisor Overlay");
                Diag("Canvases: " + DescribeCanvas("alerts", alerts) + "; " + DescribeCanvas("windows", windows) + "; "
                    + DescribeCanvas("mod overlay", overlay));
                // S5: every active root canvas that is not world space, for the map of what covers what. One line per city.
                IEnumerable<string> roots = Resources.FindObjectsOfTypeAll<Canvas>()
                    .Where(c => c != null && c.isActiveAndEnabled && c.transform.parent == null && c.renderMode != RenderMode.WorldSpace)
                    .Select(c => c.name + " (" + c.renderMode + ", layer " + c.sortingLayerName + ", order " + c.sortingOrder + ")");
                Diag("Root canvases: " + string.Join("; ", roots));
            }
            catch (Exception e)
            {
                Diag("Canvases not read: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string DescribeCanvas(string what, Canvas canvas)
        {
            if (canvas == null)
            {
                return what + "=none";
            }
            string root = canvas.rootCanvas != null ? canvas.rootCanvas.name : "-";
            return what + "=" + canvas.name + " (layer " + canvas.sortingLayerName + " id " + canvas.sortingLayerID + ", order "
                + canvas.sortingOrder + ", root " + root + ")";
        }

        /// <summary>1.7.0 A1: while the history file is in use, one try every 5 s, 24 at most. After that only the save tries.</summary>
        private void RetryHistory()
        {
            if (!vault.Reading || historyRetries >= HistoryRetryMax || Time.unscaledTime < nextHistoryRetry)
            {
                return;
            }
            historyRetries++;
            nextHistoryRetry = Time.unscaledTime + HistoryRetryEvery;
            HistoryReport done = vault.Retry(savedHistory);
            if (done.Outcome != HistoryOutcome.Unreadable || historyRetries >= HistoryRetryMax)
            {
                LogHistory("loaded", done);
            }
        }

        public override void OnSettingsUI(SGModSettingsUI ui)
        {
            ui.AddHeader(formatter.Get(TextKeys.SettingsHeader));
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsMarkers, KeyLabel(markersKey)), settings.showMarkers, on => { settings.showMarkers = on; Changed(); });
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsLabels), settings.showLabels, on => { settings.showLabels = on; Changed(); });
            _ = ui.AddSlider(formatter.Get(TextKeys.SettingsMarkerSize), 0.6f, 1.6f, settings.markerScale, v => { settings.markerScale = v; Changed(); });
            _ = ui.AddToggle(formatter.Get(TextKeys.SettingsRings), settings.showRings, on => { settings.showRings = on; Changed(); });
            _ = ui.AddSlider(formatter.Get(TextKeys.SettingsRingStrength), MinRingStrength, MaxRingStrength, settings.ringOpacity, v =>
            {
                settings.ringOpacity = v;
                overlay.SetRingStrength(v);
                Changed();
            });
            foreach (SettingsPanel.LayerToggle layer in LayerToggles())
            {
                if (layer.Available)
                {
                    _ = ui.AddToggle(layer.Group != null ? layer.Group + ": " + layer.Label : layer.Label, layer.IsOn(), layer.Set);
                }
            }
        }

        /// <summary>Called every frame by the runner: keys, then the throttled scan.</summary>
        public void Tick()
        {
            if (settings != null && settings.diagnostics)
            {
                GameServices.FrameCheck(Time.unscaledTime);
            }

            if (settingsSave.IsDue(Time.unscaledTime))
            {
                FlushSettings();
            }
            RetryHistory();
            // 1.7.0 A4: the toolbar button hides while the game is busy, as the windows do.
            if (toolButton != null && toolButton.gameObject.activeSelf == busy)
            {
                toolButton.gameObject.SetActive(!busy);
                if (!busy)
                {
                    // The game's ShowModButtons turns the mod's button off when no tool button is active, which is the case after a tool switch
                    // made while busy. Calling it again shows the button (PC2 test of 1.9.0: the button stayed hidden until the bar was reopened).
                    try
                    {
                        ToolManager._.ShowModButtons();
                    }
                    catch (System.Exception)
                    {
                        // No tool manager in this city: the button stays as the game set it.
                    }
                }
            }
            TickWidening();   // 1.7.0 B5.5: one step a frame while the corridor card is the focus
            TickZone();       // 2.6.0 C: one step a frame while a class is open
            // 1.7.0 A4 step 1: the canvases are logged once per city, with diagnostics on, when the map has had time to build them.
            if (cityReady && !canvasesLogged && settings != null && settings.diagnostics && Time.realtimeSinceStartup - cityReadyAt > 10f)
            {
                canvasesLogged = true;
                DiagCanvases();
            }
            button.Tick();
            panel.Tick();
            PollPendingPanel();
            bool redrawNow = redrawAfterApply;   // Set by an Apply of an earlier frame (F2)
            PollAnalysis();
            PollLoading();
            if (!cityReady)
            {
                return;
            }
            if (redrawNow)
            {
                RedrawAfterApply();
            }

            // The game version check, once per city load (R-01).
            if (!contractChecked)
            {
                contractChecked = true;
                RunContractChecks();
                CheckGameFingerprint();
            }

            // A game tool or menu, or the game UI hidden by the player (key U): the mod hides too.
            bool gameUiOff = Game.GameBusy.GameUiHidden();
            bool nowBusy = Game.GameBusy.IsBusy() || gameUiOff;
            if (nowBusy)
            {
                lastBusyFrame = Time.frameCount;
            }
            // 1.9.0 D: U pressed while a menu is already open: busy does not change, so the mod hides here too.
            bool uiJustOff = gameUiOff && !uiOff;
            uiOff = gameUiOff;
            if (nowBusy != busy)
            {
                busy = nowBusy;
                // A game build tool alone keeps the plan pin on the map; any menu, loading or confirmation hides it too.
                if (busy) { HideForTool(Game.GameBusy.ToolOnly() && activePlan?.Plan?.Site != null); } else { ShowAfterTool(); }
            }
            else if (uiJustOff)
            {
                HideForTool(false);
            }
            if (busy && toolPlan)
            {
                map.SetPlanHidden(!Game.GameBusy.ToolOnly());
            }
            if (guideCard != null)
            {
                try
                {
                    UpdateGuide();   // 2.3.0 §4.3: the guide of the chosen card, while the game tool is open
                }
                catch (Exception e)
                {
                    LogWarning("The bus guide stopped: " + e.Message);
                    EndGuide();   // Once: the rest of the mod goes on without the guide
                }
            }

            // The welcome tour (new players) or "What's new" (after an update): once, a few seconds after the city is ready,
            // when no game tool is open. A game tool closes it; the tour and the news come back at the same step, twice at most.
            // The news mark their version the moment they are shown (see NewsSession), so they never come back after a restart.
            if (newsSession.Paused && !panel.IsOpen && !newspaper.IsOpen)
            {
                newsSession.Resume();   // The player closed the panel after Show: the news continue at the next card
            }
            if (!welcome.IsOpen && !newspaper.IsOpen && !busy && Time.realtimeSinceStartup - cityReadyAt >= WelcomeDelay && StartupMayOpen())
            {
                StartupWindow startup = newsSession.Decide(settings.welcomeDone, settings.lastSeenVersion, out IReadOnlyList<WhatsNewCard> startCards, out string markSeen);
                if (startup == StartupWindow.Tour && welcomeInterrupts <= WhatsNew.MaxInterrupts)
                {
                    OpenWelcome(welcomeResume);
                }
                else if (startup == StartupWindow.News)
                {
                    OpenNews(startCards, welcomeResume);
                    // 1.7.1 fix: the version is stored only when the window is really on screen. OpenNews does nothing when the game's UI
                    // kit is not ready or another window of the mod is open; the mark used to be stored anyway, and the news never came back.
                    if (newsSession.TakeMark(welcome.IsOpen) != null)
                    {
                        settings.lastSeenVersion = WhatsNew.CurrentVersion;
                        settings.newCityLoads = 0;   // The NEW chips count three city loads from here
                        SaveSettings();
                        FlushSettings();             // Now, not half a second later: the player may close the game right away
                        UnityEngine.Debug.Log("City Advisor: What's new " + WhatsNew.CurrentVersion + " shown; version stored as seen.");
                    }
                    else if (!newsLogPending)
                    {
                        newsLogPending = true;
                        UnityEngine.Debug.Log("City Advisor: What's new " + WhatsNew.CurrentVersion + " not shown yet (game UI not ready or another window of the mod open); version not stored.");
                    }
                }
                else if (startup == StartupWindow.None && !keyNoticeChecked && !newsSession.Paused && !panel.IsOpen)
                {
                    TryKeyNotice();   // 1.8.1: after the tour and the news
                }
            }

            PollTourHidesMap();

            // The native info panel of a building: its marker steps aside while it is open.
            bool inspector = GameBusy.InspectorOpen();
            if (inspector != inspectorOpen)
            {
                inspectorOpen = inspector;
                if (inspector)
                {
                    ClearVehicle();   // Another building was chosen in the game: the vehicle card and its follow go
                }
                map.SetInspectorOpen(inspector);
                RedrawOverlay();
            }

            // Right click: the same steps as Escape (see ConsumeEscape), then the window (2.2.1, RightClickRules). Only on the map,
            // a map icon or this window; a card, the game's interface or another mod's window ignores it.
            if (GameBusy.SecondaryClick(out bool isClick) && RightClickCounts())
            {
                bool stepDone = ClearOneStep();
                if (RightClickRules.ClosesWindow(stepDone, isClick, Time.frameCount - lastBusyFrame, panel.IsOpen && panel.IsVisible,
                    settingsPanel.IsOpen || welcome.IsOpen || newspaper.IsOpen))
                {
                    panel.Close();   // The same as F9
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

            // The scan in four steps, none of which blocks the frame: the read advances 2 ms per frame (ScanJob), the analysis runs on a
            // worker thread (polled here), the result is applied on this thread, and the next frame redraws (F2).
            // A scan starts at most every 2 s, and only when no other one is in flight. A failed scan does not stop the keys
            // or the panel; the next one is tried after a longer pause.
            // With nothing of the mod on screen (panel closed, F6 off) a scan only keeps the badge current: every 10 s.
            bool onScreen = (panel.IsOpen && panel.IsVisible) || settings.showMarkers;
            PumpRead();
            // While the plan pin waits for a build tool, a scan every 5 s sees the new building.
            float pause = Mathf.Max(scanPause, toolPlan ? ToolPlanScanPause : (onScreen ? ScanPause : IdleScanPause));
            // CD3i: a new name of another mod's line does not mark the city dirty, so it waited for the next scan (28 to 48 s).
            // The names are read every 2 s here: a cheap read of the other mod's list, and a change starts the scan.
            if (!dirty && pending == null && !scanJob.IsRunning && Time.realtimeSinceStartup - lastFerryCheck > FerryCheckPause)
            {
                lastFerryCheck = Time.realtimeSinceStartup;
                if (CityAdvisor.src.Core.Transit.OutsideSignature.Names(ReadFerries()) != CityAdvisor.src.Core.Transit.OutsideSignature.Names(ferries))
                {
                    dirty = true;
                }
            }
            if (dirty && pending == null && !scanJob.IsRunning && Time.realtimeSinceStartup - lastScan > pause)
            {
                StartScan();
            }
        }

        /// <summary>
        /// The game's loading screen (a new game, a load, the city closing): every marker and drawing of the mod is cleared and hidden,
        /// each frame while it is up, whatever else the mod thinks is open. Runs before the city-ready check, so it also covers the
        /// frames between a city closing and the next one being ready.
        /// </summary>
        private void PollLoading()
        {
            bool loading = GameBusy.LoadingScreenOpen();
            if (loading && !loadingNow)
            {
                loadingNow = true;
                map.ForceHidden = true;
                HideAllDrawings();
            }
            else if (!loading && loadingNow)
            {
                loadingNow = false;
                map.ForceHidden = tourHidesMap;
                if (cityReady && !busy)
                {
                    Redraw();
                }
            }
            else if (loadingNow)
            {
                map.ForceHidden = true;   // A map made again by the next city starts hidden too
            }
        }

        /// <summary>Clears and hides everything the mod draws on the map: markers, rings, layers, vehicles, the card, focus rings.</summary>
        private void HideAllDrawings()
        {
            Guard(() => map.SetSuggestion(false, default, null, default));
            Guard(() => map.ClearFocus());
            Guard(() => vehicleMarkers.Clear());
            Guard(() => card.Hide());
            Guard(() => homeCard.Hide());
            Guard(() => overlay.ClearCatchment());
            Guard(() => overlay.ClearGap());
            Guard(() => overlay.ClearRings());
            Guard(() => overlay.ShowPlanPreview(false, default));
            Guard(() => layers.ClearTransit());
            Guard(() => layers.ClearNature());
            Guard(() => layers.ClearHealth());
            Guard(() => layers.ClearJams());
            Guard(() => layers.ClearRoute());
            transitShown = false;
            natureShown = false;
            healthShown = false;
        }

        private void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                LogWarning("Hide failed: " + e.Message);
            }
        }

        /// <summary>
        /// The welcome tour and the news window sit over the map: while one is open the markers, rings, layers, vehicles and jam
        /// bands are cleared and hidden; they come back when it closes.
        /// </summary>
        private void PollTourHidesMap()
        {
            bool open = welcome.IsOpen || newspaper.IsOpen;   // 2.5.0: the paper is a window over the map too
            if (open != tourHidesMap)
            {
                tourHidesMap = open;
                map.ForceHidden = open || loadingNow;
                if (open)
                {
                    ClearVehicle();
                    HideAllDrawings();
                }
                Redraw();   // Rebuilds the drawings (suppressed while the tour is open) or restores them
            }
        }

        /// <summary>Starts the read of a new scan (the first of its frames runs in the same call).</summary>
        private void StartScan()
        {
            dirty = false;
            lastScan = Time.realtimeSinceStartup;
            heapAtScanStart = settings.diagnostics ? GC.GetTotalMemory(false) : 0L;
            try
            {
                // The nature sources are many: they are read only while the Nature card is shown.
                scanJob.Start(MarkersView().Categories.Contains(Category.Nature));
                PumpRead();
            }
            catch (Exception e)
            {
                OnScanError(e);
            }
        }

        /// <summary>One frame of the read: up to <see cref="ReadBudgetMs"/> of work. When the read is done, the analysis starts on the worker.</summary>
        private void PumpRead()
        {
            if (!scanJob.IsRunning)
            {
                return;
            }

            try
            {
                if (scanJob.Step(ReadBudgetMs))
                {
                    LaunchAnalysis(scanJob.TakeResult());
                }
            }
            catch (Exception e)
            {
                OnScanError(e);
            }
        }

        private static int LotIndexOf(LotUnit lot)
        {
            try { return lot != null && lot.data != null ? lot.data.lotIndex : -1; }
            catch (Exception) { return -1; }
        }

        /// <summary>A new city or the end of one: nothing in flight survives, and the next scan runs in full.</summary>
        private void ResetPipeline()
        {
            ClearVehicle();   // 1.8.0: a new city or an unload: the card, the follow and the lists of vehicles start empty
            outsideFleet.Reset();
            outsideTransit.Reset();
            outsideStatus.Reset();   // 2.7.0 C1
            ferries = Array.Empty<OutsideLine>();
            schoolsShown = null;   // 2.7.0 I2: no hover card of the last city
            cityStatus = Array.Empty<CityAdvisor.src.Core.Outside.StatusRow>();   // 2.7.0 rev 1: the last city's achievements do not stay
            hoverPiers.Clear();
            lotEvents.Reset();
            followRelease.Clear();
            gameVehicles = new List<VehicleSnapshot>();
            outsideVehicles = new List<VehicleSnapshot>();
            vehicles = new List<VehicleSnapshot>();
            lastOutside = -100f;
            outsideParkedSeen = false;
            destinationKey = null;   // A lot number means another lot in the next city
            scanJob?.Abort();
            memory.Reset();
            redrawAfterApply = false;
            forceFull = true;
            wideningReader.Cancel();   // 1.7.0 B5.5
            CloseZone();              // 2.6.0 C
            widenDrawn = false;
            busResult = null;
            busLots = Array.Empty<LotPoint>();
            roadReader.Invalidate();
            fleetReader.Clear();
            homeNow.Clear();   // 2.2.0
            homeHold.Release();   // 2.2.0 C1
        }

        /// <summary>1.6.0 §3.2: the game's month now, or -1 before the world is ready.</summary>
        private static int GameMonthNow()
        {
            return World._ != null ? World._.totalMonths : -1;
        }

        /// <summary>1.6.0 §3.2: users / places of the open buildings of a service, in %. NaN without places: no follow-up then.</summary>
        private static double UsageOfService(IEnumerable<BuildingSnapshot> buildings, CoverageService service)
        {
            double users = 0.0, places = 0.0;
            foreach (BuildingSnapshot b in buildings)
            {
                if (b.Service == service && b.IsOpen)
                {
                    users += b.Users;
                    places += b.Capacity;
                }
            }
            return places > 0.0 ? users / places * 100.0 : double.NaN;
        }

        /// <summary>1.6.0 §3.2: a line has a card that makes its bus lane a result: slow, or a missed lane (M1), or it uses a street of the corridor card.</summary>
        private bool HasLineCard(int lineId)
        {
            string prefix = "transit|" + nameof(TransitMode.Bus) + "|" + lineId + "|";
            return advice.Any(a => a.Id == prefix + "slow" || a.Id == prefix + "missedLane")
                || (busResult?.CorridorLines.Contains(lineId) ?? false);
        }

        /// <summary>1.6.0 §3.2: the follow-ups of this scan (lines, taxes, services) and the cards that show now.</summary>
        private void UpdateResults(ScanResult read)
        {
            try
            {
                ReadResults(read);
            }
            catch (Exception e)
            {
                // The result cards are an extra: their failure must not stop the scan.
                resultCards = new ResultCard[0];
                Diag("Results not updated: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private void ReadResults(ScanResult read)
        {
            // 1.7.0 A1: a history that is still unread is restored later, and that would replace the follow-ups opened now.
            if (vault.Reading)
            {
                return;
            }
            int month = GameMonthNow();
            if (month < 0)
            {
                resultCards = new ResultCard[0];
                return;
            }

            CityAdvisor.src.Core.City.FinanceSnapshot finance = read.City?.Overview?.Finance;
            // A line whose route was not read stays in the list with no speed (NaN): it is not a deleted line.
            // 1.7.0 A2: with a failed line the lines are unread (null): no follow-up is closed or moved by them.
            List<LineSample> lines = read.TransitUnread ? null : (read.TransitLines ?? Array.Empty<TransitLine>())
                .Select(l => new LineSample(l.Id, l.Number, l.Stops?.Count ?? 0, l.Loss?.Meters ?? 0.0, l.Loss?.BusLaneMeters ?? 0.0,
                    l.Loss != null && l.Loss.RealTime > 0.0 ? l.Loss.LiveSpeed * 100.0 : double.NaN, HasLineCard(l.Id))
                {
                    // 2.1.0: the money of the line. While the game warms up the riders are 0: no reading.
                    Riders = l.Stats == null || read.City?.Overview?.WarmingUp == true ? -1 : l.Stats.Users,
                    Free = l.Stats?.FreeTickets ?? false,
                    Balance = l.Stats != null ? l.Stats.Balance : double.NaN,
                    TicketsIfPaid = l.Stats?.TicketsIfPaid ?? 0.0,
                })
                .ToList();

            // The star's residential tax goal, met or not: a player who reached it followed the plan (rule 8).
            double? goal = read.City?.Overview?.Milestones?.Goals?.FirstOrDefault(g => g.LabelKey == CityAdvisor.src.Core.City.FinanceMath.TaxGoalKey)?.Target;
            List<TaxSample> taxes = new();
            if (finance?.Taxes != null)
            {
                // The monthly balance is the cash flow (Budget.monthlyCashFlow). Budget.balance is the cash. Not confirmed yet after a load: NaN.
                double balance = finance.Provisional ? double.NaN : finance.MonthlyCashFlow;
                foreach (CityAdvisor.src.Core.City.TaxLine t in finance.Taxes)
                {
                    taxes.Add(new TaxSample(t.Class.ToString(), t.Rate, balance, finance.TaxRevenue, IsResidentialTax(t.Class.ToString()) ? goal : null));
                }
            }

            // The buildings are only needed while a service is followed.
            List<ServiceSite> sites = null;
            if (read.Buildings != null && read.Buildings.Count > 0 && resultTracker.Follow.Items.Any(f => f.Kind == FollowUpKind.Service))
            {
                Dictionary<CoverageService, double> use = read.Buildings.Where(b => b.Service.HasValue).Select(b => b.Service.Value).Distinct()
                    .ToDictionary(s => s, s => UsageOfService(read.Buildings, s));
                sites = read.Buildings
                    .Where(b => b.Service.HasValue)
                    .Select(b => new ServiceSite(b.Service.Value.ToString(), b.X, b.Z, b.IsOpen, (int)b.Workers, (int)b.Jobs, use[b.Service.Value]))
                    .ToList();
            }
            resultTracker.Tick(month, read.CongestionPasses, lines, taxes, sites);

            var context = new ResultContext(NameOfResult, f => IsResidentialTax(f.Key) ? goal : null, finance?.TaxRevenue ?? 0.0);
            resultCards = resultTracker.Cards(month, context).ToArray();
        }

        private static bool IsResidentialTax(string taxClass)
        {
            return taxClass == "LowIncome" || taxClass == "MiddleIncome" || taxClass == "HighIncome";
        }

        /// <summary>1.6.0 §3.4: the name a card shows: the line's number, the service's game name, or the tax class's text.</summary>
        private string NameOfResult(FollowUp f)
        {
            switch (f.Kind)
            {
                case FollowUpKind.BusLane:
                case FollowUpKind.FreeTickets:
                    return formatter.Get("cityadvisor.legend.line", resultTracker.LineNumberOf(f));
                case FollowUpKind.Service:
                    return FollowUpKeys.TryParseService(f.Key, out string service, out _, out _) && Enum.TryParse(service, out CoverageService s)
                        ? GameServices.NameOf(s)
                        : f.Key;
                default:
                    if (!Enum.TryParse(f.Key, out CityAdvisor.src.Core.City.TaxClass tax))
                    {
                        return f.Key;
                    }
                    string name = tax.ToString();
                    return formatter.Get("cityadvisor.city.tax." + char.ToLowerInvariant(name[0]) + name.Substring(1));
            }
        }

        /// <summary>1.6.0 §3.2: the result cards of the panel. A card closed by the player is not shown again.</summary>
        IReadOnlyList<ResultCard> IPanelHost.Results => resultCards;

        void IPanelHost.DismissResult(FollowUpKind kind, string key)
        {
            resultTracker.Dismiss(kind, key);
            resultCards = resultCards.Where(c => !(c.Kind == kind && c.Key == key)).ToArray();
            Redraw();
        }

        /// <summary>
        /// The read is done: the parts that live on the main thread (the histories, the tool plan, the month) are filled, the input is
        /// made, and the analysis starts on a worker thread. After this nothing in the input is touched here. An unchanged city
        /// (same fingerprint) does not run the advisors again: its report and cards are kept and only the transit and bus parts run.
        /// </summary>
        private void LaunchAnalysis(ScanResult read)
        {
            CityState city = read.City;
            city.Contract = contract;
#if PROBE
            CityAdvisor.src.Game.ZoneParkProbe.Remember(CityAdvisor.src.Core.Zoning.ZoneHomes.From(city.Homes, city.WealthHomes, read.LotNeeds), read.Roads);
#endif
            lastPopulation = city.Population ?? 0;
            List<BuildingSnapshot> snapshots = read.Buildings;
            otherModBuildings = read.OtherBuildings ?? new List<OtherModBuilding>();
            privateSchools = read.PrivateSchools ?? new List<CityAdvisor.src.Core.Domain.PrivateSchool>();
            (float X, float Z)? built = toolPlan && toolService.HasValue
                ? CityAdvisor.src.Core.Planning.PlanTracker.BuiltAt(
                    snapshots.Where(b => b.Service.HasValue).Select(b => (b.LotIndex, b.Service.Value, b.X, b.Z)),
                    toolLotsBefore, toolService.Value, toolSite.X, toolSite.Z, PlanBuiltRadius)
                : null;
            if (built.HasValue)
            {
                // The player built the service near the pin: the plan is done. 1.6.0 §3.2: its follow-up starts at the building (it can be
                // up to PlanBuiltRadius from the pin). "Before" = the use now: the new building is not open yet, so it does not count.
                _ = resultTracker.ServiceBuilt(toolService.Value.ToString(), built.Value.X, built.Value.Z, GameMonthNow(),
                    UsageOfService(snapshots.Where(b => toolLotsBefore.Contains(b.LotIndex)), toolService.Value));
                toolPlan = false;
                ClosePlan();
                map.SetPlanHidden(true);
            }

            // Just after a load the networks and the use still read 0: the sample of the month waits for the game's own warm-up.
            bool newMonth = monthDue && !vault.Reading && city.Overview?.WarmingUp != true;   // R6: the month waits for the history read
            if (newMonth)
            {
                monthDue = false;
                if (!vault.Locked)
                {
                    _ = savedHistory.RecordMonth(GameMonthNow(), snapshots, city);
                    WatchCity(read);   // 2.5.0
                }
            }
            city.NetworkMonths = networkHistory.MonthsToCritical();
            history.Fill(snapshots);
            fleetIdle.Fill(snapshots);
            UpdateResults(read);
            if (read.RoadError != null)
            {
                Diag("Roads not read: " + read.RoadError);
            }

            ferries = ReadFerries();
            cityStatus = ReadCityStatus();   // 2.7.0 C1
            if (city.Overview?.Finance != null)
            {
                // 2.7.0 C4 rev 1: the money of the other mods, from their status rows (no game read)
                city.Overview = city.Overview with { Finance = city.Overview.Finance with { OtherModsIncome = CityAdvisor.src.Core.Outside.OutsideIncome.Of(cityStatus) } };
            }
            AnalysisInput input = new()
            {
                Buildings = snapshots,
                City = city,
                LotNeeds = read.LotNeeds,
                Services = read.Services,
                TransitLines = read.TransitLines,
                PreviousTransitCounts = memory.TransitCounts,
                Ferries = ferries,
                PreviousFerryMonths = memory.FerryMonths,
                GameMonth = World._ != null ? World._.totalMonths : -1,
                Trends = cityTrends.Of(city.PopulationChange30),
                BusAdvice = new TransitAdviceInput
                {
                    Roads = read.Roads,
                    Lines = read.TransitLines,
                    Lots = read.Points,
                    Flows = read.Flows,
                    LaneToolName = GameServices.GameText("laneeditor") ?? "Edit Lane Connections",   // 1.6.0: the game's name of the tool
                    RoadMenuName = GameServices.GameText("roadtt") ?? "Transport",   // 2.3.0: the menu that holds the lane editor
                    BusListName = GameServices.GameText("mantrans") ?? "Manage Transit Lines",   // 2.3.0: the bus line list
                    ReachMeters = read.ReachMeters,
                    MaxWalkingMeters = read.MaxWalkingMeters,
                    CongestionPasses = read.CongestionPasses,
                    GameSeconds = Time.time,   // 1.8.0: the slow-line hold counts game time (pauses stop it)
                    WageIndex = read.WageIndex,
                    Population = city.Population ?? 0,
                    PopulationThreshold = CityAdvisor.src.Core.Planning.CityStage.BusAdviceFrom,
                    State = memory.BusState,
                    Lanes = read.Lanes,   // 1.5.0 P5
                },
                Generation = memory.Generation,
                Sequence = memory.NextSequence(),
            };
            ulong fingerprint = ScanFingerprint.Of(input);
            bool reuse = memory.CanReuse(fingerprint, forceFull || newMonth);
            forceFull = false;
            AnalysisOutput previous = memory.LastOutput;
            pendingScan = new PendingScan { Read = read, Input = input, Fingerprint = fingerprint, Reused = reuse, NewMonth = newMonth };
            pending = System.Threading.Tasks.Task.Run(() => reuse ? AnalysisPipeline.Refresh(input, previous) : AnalysisPipeline.Run(input));
            if (read.LotsChanged)
            {
                dirty = true;   // The lots changed while the read ran: another scan follows the pause
            }
        }

        /// <summary>Takes the result of the worker when it is done (every frame). A result of another city is dropped; an error keeps the last report.</summary>
        private void PollAnalysis()
        {
            if (pending == null || !pending.IsCompleted)
            {
                return;
            }

            System.Threading.Tasks.Task<AnalysisOutput> task = pending;
            PendingScan scan = pendingScan;
            pending = null;
            pendingScan = null;
            if (!cityReady)
            {
                return;
            }

            try
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    OnScanError(task.Exception?.GetBaseException() ?? new OperationCanceledException());
                    return;
                }

                AnalysisOutput output = task.Result;
                if (!memory.Accepts(output))
                {
                    return;   // The city unloaded or changed language while it ran
                }

                if (output.Failed)
                {
                    OnScanError(output.Exception);
                    return;
                }

                Apply(scan, output);
            }
            catch (Exception e)
            {
                OnScanError(e);
            }
        }

        // ---------- 2.5.0: the yearly paper ----------

        /// <summary>The mark and the strip stay this many months after the end of the year, or until the player reads the paper.</summary>
        private const int PaperNewMonths = 6;   // About 140 seconds at the highest game speed

        /// <summary>One look of the event watch, in the scan that makes the sample of the month. Its failure must not stop the scan.</summary>
        private void WatchCity(ScanResult read)
        {
            try
            {
                CityAdvisor.src.Core.City.FinanceSnapshot money = read.City?.Overview?.Finance;
                savedHistory.Watch.Look(new CityAdvisor.src.Core.Yearly.WatchInput
                {
                    Month = GameMonthNow(),
                    Buildings = read.Buildings?.Where(b => b.NativeType >= 0)
                        .Select(b => new CityAdvisor.src.Core.Yearly.WatchedBuilding(b.LotIndex, b.NativeType, b.Floors, b.IsConstructing || b.IsUpgrading || !b.IsBuilt,
                            b.X, b.Z, BuiltMonthOf(b.LotIndex))).ToList(),
                    Lines = read.TransitUnread ? null : read.TransitLines?.Where(l => l.Mode == TransitMode.Bus).Select(l => (l.Id, l.Number)).ToList(),
                    Ferries = NewestFerries(),
                    FerrySource = outsideTransit.Source,   // 2.5.1: read by NewestFerries just before
                    FerryPlaces = newestFerryPlaces,   // 2.7.0 CA-5: the same read
                    Residents = read.City?.Population,
                    Flow = money == null || money.Provisional ? (double?)null : money.MonthlyCashFlow,
                    Debt = money?.DebtTotal,
                    Bankrupt = read.City?.IsBankrupt == true,
                });
            }
            catch (Exception e)
            {
                Diag("Yearly paper: events not read: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>The ferry lines for the event watch. Null without a ferry mod, or when it did not answer.</summary>
        private IReadOnlyList<CityAdvisor.src.Core.Yearly.WatchedLine> newestFerryPlaces;   // 2.7.0 CA-5: written by NewestFerries

        private IReadOnlyList<(string Key, int Number, string Name, TransitMode Mode)> NewestFerries()
        {
            IReadOnlyList<OutsideLine> lines = ReadFerries();
            newestFerryPlaces = lines.Select(l => new CityAdvisor.src.Core.Yearly.WatchedLine(l.Key, l.Shape.Mode, l.Closing,
                l.Stops.Select(s => ((int)Math.Round(s.At.X), (int)Math.Round(s.At.Z))).ToList())).ToList();
            return outsideTransit.Complete ? lines.Select(l => (l.Key, l.Shape.Number, l.Name, l.Shape.Mode)).ToList() : null;
        }

        /// <summary>The month when the work of a lot ended. An expansion does not change it. Null when it cannot be read.</summary>
        private static int? BuiltMonthOf(int lot)
        {
            LotUnit unit = LotManager.lots != null && lot >= 0 && lot < LotManager.lots.Length ? LotManager.lots[lot] : null;
            return unit?.data != null ? (int?)unit.data.builtMonth : null;
        }

        /// <summary>The levels of the month, and the edition of the year that ended. Tried each month, and one time after a load, also in pause: the year that ended needs no warm-up.</summary>
        private void UpdatePaper(PendingScan scan)
        {
            if (vault.Reading || vault.Locked || (!scan.NewMonth && paperTried))
            {
                return;
            }
            try
            {
                int month = GameMonthNow();
                if (scan.NewMonth)
                {
                    cityTrends.SetLevels(month, CityAdvisor.src.Core.Yearly.ServiceLevels.Of(advice));
                }
                if (savedHistory.Papers.Due(month) is int year)
                {
                    CityAdvisor.src.Core.Yearly.GameYear game = CityAdvisor.src.Game.YearHistoryReader.Read(year, month,
                        scan.Read.City?.Overview?.Milestones?.Cheated == true, Diag);
                    if (game == null && !scan.NewMonth && ++paperWaits < PaperTries)
                    {
                        return;   // Just after a load the game's table may not be ready: the next scan tries again
                    }
                    int first = (year * 12) + 1;
                    CityAdvisor.src.Core.Yearly.YearEdition edition = CityAdvisor.src.Core.Yearly.YearBuilder.Build(year, game, cityTrends.Samples,
                        savedHistory.Watch.Events.Concat(CityAdvisor.src.Core.Yearly.OutsideEvents.Read(first, first + 11, log: Diag)), scan.Read.City?.IsBankrupt == true,
                        CityAdvisor.src.Core.Outside.OutsideYear.Read(first, first + 11, log: Diag));   // 2.7.0: the year figures of other mods
                    if (edition != null)
                    {
                        savedHistory.Papers.Add(edition);
                    }
                    Diag("Yearly paper: year " + year + (edition != null ? ", " + edition.Values.Count + " scores, " + edition.Events.Count + " events" : " has not enough data"));
                }
                paperTried = true;
            }
            catch (Exception e)
            {
                paperTried = true;
                Diag("Yearly paper not made: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private bool PaperIsNew()
        {
            CityAdvisor.src.Core.Yearly.YearEdition last = savedHistory.Papers.Latest;
            return settings.newspaper && last != null && !last.Read && GameMonthNow() - last.EndMonth < PaperNewMonths;
        }

        private CityAdvisor.src.Core.Yearly.Paper WritePaper(CityAdvisor.src.Core.Yearly.YearEdition edition) =>
            new CityAdvisor.src.Core.Yearly.PaperTexts(formatter, ((IPanelHost)this).Money, CityAdvisor.src.Game.YearHistoryReader.BuildingName)
                .Write(edition, CityAdvisor.src.Game.YearHistoryReader.CityName());

        string IPanelHost.NewPaperHeadline => PaperIsNew() ? WritePaper(savedHistory.Papers.Latest).Headline : null;

        bool IPanelHost.PaperOn => settings.newspaper;

        void IPanelHost.OpenPaper()
        {
            if (!cityReady)
            {
                return;
            }
            newspaper.Open(new NewspaperPanel.Source
            {
                Editions = () => savedHistory.Papers.Editions,
                Write = WritePaper,
                YearName = e => CityAdvisor.src.Game.YearHistoryReader.YearText(e.StartMonth),
                Text = key => formatter.Get(key),
                Culture = formatter.Culture,
                OnShown = e =>
                {
                    if (!e.Read)
                    {
                        e.Read = true;   // Saved with the city
                        Redraw();
                    }
                },
                FirstProblem = () => advice.Any(a => a.IsProblem) ? ShowFirstProblem : (Action)null,
                Panel = () => panel.IsOpen && panel.IsVisible ? panel.WindowRect as RectTransform : null,
            });
        }

        /// <summary>The panel, open on the Problems tab with no filter: the first card is the first problem.</summary>
        private void ShowFirstProblem()
        {
            ClosePlan();
            ClearVehicle();
            selection.FilterChanged();
            filter.Clear();
            settings.subTypes = new List<int>();
            uiHidden = false;
            map.SetHidden(false);
            if (panel.IsOpen)
            {
                panel.Close();   // A new opening: Services mode and the Problems tab
            }
            panel.Open(this, formatter.Get(TextKeys.PanelTitle));
            Changed();
        }

        /// <summary>
        /// The result goes live on the main thread: report, cards, lines, the bus drawings and the checks. It does not redraw: that
        /// happens in the next frame (F2), so the panel is never rebuilt in the frame that made its data.
        /// </summary>
        private void Apply(PendingScan scan, AnalysisOutput output)
        {
            ScanResult read = scan.Read;
            memory.Remember(output, scan.Fingerprint);
            report = output.Report;
            zoneGuide = output.Zone;
            advice = CardContract.Apply(output.Advice, contract);   // Without the cards of a formula that no longer matches
            SignalStep("update", () => alertSignal.Update(advice, Time.realtimeSinceStartup));   // 2.4.0
            UpdatePaper(scan);   // 2.5.0
            busResult = output.BusResult;
            foreach (CityAdvisor.src.Core.Transit.LineDetour d in busResult?.Detours ?? Array.Empty<CityAdvisor.src.Core.Transit.LineDetour>())
            {
                // 1.5.0 P5: one line per detour suggestion.
                CityAdvisor.src.Core.Transit.DetourSuggestion s = d.Suggestion;
                Diag("Detour: line " + d.LineNumber + " stops " + s.FromStop + " to " + s.ToStop + ", now " + s.CurrentSeconds.ToString("F0")
                    + " s, fast way " + s.FastSeconds.ToString("F0") + " s, with a stop on road " + s.NewRoad + " (" + s.NewRoadMeters.ToString("F0")
                    + " m) " + s.PredictedSeconds.ToString("F0") + " s, saves " + s.SavedSeconds.ToString("F0") + " s (" + (s.SavedShare * 100.0).ToString("F0")
                    + "%); old roads " + string.Join("+", s.OldRoads) + ", new roads " + string.Join("+", s.NewRoads));
            }
            busLots = read.Points;
            zoneHomes = CityAdvisor.src.Core.Zoning.ZoneHomes.From(read.City.Homes, read.City.WealthHomes, read.LotNeeds);
            zoneRoads = (IReadOnlyList<RoadSnapshot>)read.Roads ?? Array.Empty<RoadSnapshot>();
            // CD3k: a class whose demand fell below 1 closes with its places and streets. It does not open again by itself.
            if (zoneOpen is TaxClass openClass && !ZoneDemandOk(openClass))
            {
                CloseZone();
                panelStale = true;   // CD3m: the block goes at once, not in 12 s
            }
            // CD3m: a new name of another mod's line or stop is drawn at once.
            int names = CityAdvisor.src.Core.Transit.OutsideSignature.Names(ferries);
            if (names != outsideNamesSeen)
            {
                outsideNamesSeen = names;
                panelStale = true;
            }
            if (zoneOpen is TaxClass zoneClass)
            {
                if (zoneReader.InWork(zoneClass))
                {
                    zoneReadAgain = true;   // 2.7.0 CA-1: the read in work ends first
                }
                else
                {
                    StartZoneRead();   // 2.6.0 C: the places follow the new scan
                }
            }
            StartWidening();   // 1.7.0 B5.5: the streets of the focused card may have changed with this scan
            map.FleetLevel = report.FleetLevel;   // A depot's marker colour follows the bus fleet of the city
            DiagExpenses(read.City);
            transitLines = read.TransitLines;
            trafficSettling = read.CongestionPasses < TransitAdvisor.MinCongestionPasses && transitLines != null && transitLines.Count > 0;   // 1.6.0 §1.9.3
            stopPlaces = StopPlaces.Of(transitLines);
            reachCache.Clear();
            linesById = new Dictionary<int, TransitLine>();
            foreach (TransitLine line in transitLines)
            {
                if (!linesById.ContainsKey(line.Id))
                {
                    linesById[line.Id] = line;
                }
            }
            if (read.NatureSources != null)
            {
                natureSources = read.NatureSources;
            }
            else if (!MarkersView().Categories.Contains(Category.Nature))
            {
                natureSources = new NatureSource[0];
            }
            if (highlightLine >= 0 && MapLine(highlightLine) == null)
            {
                highlightLine = -1;
            }
            coachInputs = new CityAdvisor.src.Core.City.CoachInputs(report.Overview?.Finance, report.Overview?.Economy, report.Overview?.Pulse, report);
            coachInputs = coachInputs with { Cards = advice, Homes = read.City?.WealthHomes, WealthRules = contract.Wealth };   // "Do this" takes its costs from the cards; 1.5.0 P1: the homes' wealth

            if (settings.diagnostics)
            {
                DiagCrime(read.City, output.AdvisorsMs);
                DiagBusTrips(read);
            }
            if (activePlan != null && !toolPlan)
            {
                // The open proposal follows the new numbers (the pin stays fixed while a game tool is open). When it is no longer good advice, it closes.
                Advice open = null;
                foreach (Advice a in advice)
                {
                    if (a.Id == activePlan.Id && a.Plan != null)
                    {
                        open = a;
                        break;
                    }
                }
                activePlan = open;
            }
            ValidateSelection();

            lastApplied = Time.realtimeSinceStartup;
            lastWorkerMs = output.TotalMs;
            lastReused = output.Reused;
            lastFrames = read.Frames;
            lastReadMs = read.TotalMs;
            lastReadMaxMs = read.MaxFrameMs;
            scanFailures = 0;
            scanPause = ScanPause;
            scanNotice = null;   // A good scan clears the notice
            if (namesPending)
            {
                // The numbers of this scan can be the same as before: without this the panel kept the old names for 30 s, or until the pause ended.
                namesPending = false;
                panelForced = true;
            }
            redrawAfterApply = true;
        }

        /// <summary>The frame after Apply: draws the new report. With the diagnostics on, writes the cost line of the whole scan.</summary>
        private void RedrawAfterApply()
        {
            redrawAfterApply = false;
            System.Diagnostics.Stopwatch clock = settings.diagnostics ? System.Diagnostics.Stopwatch.StartNew() : null;
            try
            {
                Redraw(fromScan: true);
            }
            catch (Exception e)
            {
                OnScanError(e);
                return;
            }
            if (clock != null)
            {
                bool onScreen = (panel.IsOpen && panel.IsVisible) || settings.showMarkers;
                LogScanTime(clock.Elapsed.TotalMilliseconds, GC.GetTotalMemory(false) - heapAtScanStart, onScreen);
            }
        }

        /// <summary>
        /// A scan failed (the Tick, F9 or F6): longer pauses, the first errors in the log, and from the third one a toast and a
        /// notice at the top of the panel. The panel keeps the last report.
        /// </summary>
        private void OnScanError(Exception e)
        {
            scanFailures++;
            scanPause = Mathf.Min(ScanPause * (1 << Mathf.Min(scanFailures, 4)), 30f);
            dirty = true;   // Try again after the pause
            if (scanFailures <= 3)
            {
                LogError("Scan failed (" + scanFailures + "): " + e);
            }
            if (scanFailures == 3)
            {
                NotifySafe(formatter.Get(TextKeys.ScanFailedNotice));
            }
            if (scanFailures >= 1)
            {
                scanNotice = formatter.Get(TextKeys.ScanFailedNotice);
            }
        }

        private readonly CityAdvisor.src.Core.Robustness.LogLimiter vehicleLog = new();

        private const float ScanPause = 2f;
        private const float ToolPlanScanPause = 5f;
        private const float IdleScanPause = 10f;
        private int lastPopulation;
        private float scanPause = ScanPause;
        private int scanFailures;

        /// <summary>Escape, from SGModAPI.EscapeHandlers: true when the mod used the key, so the game does not
        /// also pause and open its menu.</summary>
        internal bool ConsumeEscape()
        {
            return cityReady && ClearOneStep();
        }

        /// <summary>
        /// 2.2.1: where a right click counts: on the map, on a map icon (it has a WheelThrough), or on this mod's window.
        /// Over anything else (a card, the game's interface, another mod's window) it does not. Called only when a click happened.
        /// </summary>
        private bool RightClickCounts()
        {
            bool overUi;
            try
            {
                overUi = Raycaster.overUI;
            }
            catch (Exception)
            {
                return !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            }
            if (!overUi)
            {
                return true;
            }

            try
            {
                var pointer = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                if (hits.Count == 0)
                {
                    return false;
                }
                GameObject first = hits[0].gameObject;
                return first.GetComponent<WheelThrough>() != null
                    || (panel.WindowRect != null && first.transform.IsChildOf(panel.WindowRect))
                    || (newspaper.WindowRect != null && first.transform.IsChildOf(newspaper.WindowRect));   // 2.5.0
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Escape or right click: first closes the open plan, then the vehicle card (its follow stops),
        /// then clears the selection (its area and rings go with it). False when there was nothing to clear.</summary>
        private bool ClearOneStep()
        {
            if (homeHold.Active)
            {
                homeHold.Release();   // 2.2.0 C1: Esc or a right click closes the held card first
                return true;
            }
            if (newspaper.IsOpen)
            {
                newspaper.Close();   // 2.5.0: the window on top closes first
                return true;
            }
            if (busy || (activePlan == null && !follow.HasVehicle && selection.IsEmpty))
            {
                return false;
            }
            if (activePlan != null)
            {
                ClosePlan();
                Redraw();
            }
            else if (follow.HasVehicle)
            {
                ClearVehicle();
            }
            else
            {
                ClearSelection();
            }
            return true;
        }

        /// <summary>
        /// Diagnostics only: one line per scan with its cost, for performance logs of long sessions.
        /// "Scan: read 18.2 ms in 11 frames (max 2.1 ms per frame), analysis 41.2 ms (worker), redraw 6.1 ms, alloc 3.4 MB, lots 9120,
        /// buildings 310, population 120000, at risk 120, advice 9, lines 12, on screen True, fps 48". "analysis ... reused" when the city
        /// had not changed and the advisors did not run.
        /// </summary>
        private void LogScanTime(double redrawMs, long allocated, bool onScreen)
        {
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            int lots = LotManager.lots != null ? LotManager.lots.Length : 0;
            // Unscaled: the game speed (x2, x3) scales deltaTime and would show a false low frame rate.
            float fps = Time.unscaledDeltaTime > 0f ? 1f / Time.unscaledDeltaTime : 0f;
            Diag("Scan: read " + lastReadMs.ToString("0.0", inv) + " ms in " + lastFrames + " frames (max " + lastReadMaxMs.ToString("0.0", inv) + " ms per frame)"
                + ", analysis " + lastWorkerMs.ToString("0.0", inv) + " ms (worker" + (lastReused ? ", unchanged city: advisors skipped" : string.Empty) + ")"
                + ", redraw " + redrawMs.ToString("0.0", inv) + " ms"
                + ", alloc " + (allocated / 1048576d).ToString("0.0", inv) + " MB"
                + ", lots " + lots + ", buildings " + report.Buildings.Count + ", population " + lastPopulation
                + ", at risk " + report.Health.Homes.Count + ", advice " + advice.Count + ", lines " + transitLines.Count
                + ", on screen " + onScreen + ", fps " + fps.ToString("0", inv)
                // 1.3.0 check: the monthly balance the cards use (report) and the one the game holds now (Budget.monthlyCashFlow,
                // set at load, at each month and by the budget panel; the bar of the game shows it only after a load or a spend).
                + ", balance report " + (report.Overview?.Finance != null ? report.Overview.Finance.MonthlyCashFlow.ToString("0", inv) : "-")
                + " game " + (Budget._ != null ? Budget._.monthlyCashFlow.ToString("0", inv) : "-"));
        }

        /// <summary>1.4.2 B6: the trips read and the workers each line can carry, once per scan (diagnostics only).</summary>
        private void DiagBusTrips(ScanResult read)
        {
            if (read?.Flows == null)
            {
                Diag("Bus trips: not read");
                return;
            }
            int workers = 0, byBus = 0;
            foreach (CityAdvisor.src.Core.Transit.CommuteFlow f in read.Flows)
            {
                workers += f.Workers;
                byBus += f.ByBus ? f.Workers : 0;
            }
            IReadOnlyDictionary<int, int> ready = CityAdvisor.src.Core.Transit.BusTrips.ByLine(read.TransitLines, read.Flows, read.ReachMeters);
            Diag("Bus trips: households " + read.Flows.Count + ", workers " + workers + ", by bus " + byBus + ", can ride: "
                + string.Join(", ", ready.Select(p => "line " + p.Key + " = " + p.Value)) + ", stale stop roads " + BusTransitSource.StaleStopRoads);
            foreach (CityAdvisor.src.Core.Transit.TransitLine l in read.TransitLines ?? Array.Empty<CityAdvisor.src.Core.Transit.TransitLine>())
            {
                CityAdvisor.src.Core.Transit.LineTimeLoss t = l.Loss;
                if (t == null)
                {
                    continue;
                }
                Diag("Line time: line " + l.Number + " game speed " + (l.Stats != null ? (l.Stats.Speed * 100f).ToString("F0") : "?") + "%, real " + t.RealTime.ToString("F0")
                    + " s, free " + t.FreeTime.ToString("F0") + " s, route " + t.Meters.ToString("F0") + " m, bus lane " + t.BusLaneMeters.ToString("F0") + " m, old traffic " + t.FrozenLost.ToString("F0") + " s, live speed " + (t.LiveSpeed * 100.0).ToString("F0") + "%, top "
                    + string.Join(" / ", t.Top.Select(r => "road " + r.Road + " lost " + r.Lost.ToString("F0") + " s")));
                if (t.Missed.Count > 0)
                {
                    Diag("Missed bus lane: line " + l.Number + " " + string.Join(", ", t.Missed.Select(m => "road " + m.Road + " " + m.Meters.ToString("F0") + " m lost "
                        + m.Lost.ToString("F0") + " s, next " + m.NextRoad + ", " + m.Reason)));
                }
                if (t.Top.Count > 0 && l.Route != null)
                {
                    // 1.5.0: the lanes of the worst street (slot:commute, 0 car, 1 walk, 2 bus) and the slots the line drives on it.
                    int worst = t.Top[0].Road;
                    TrafficNode[] all = TrafficManager.allNodes;
                    List<string> slots = new();
                    for (int slot = 0; slot < 20 && all != null; slot++)
                    {
                        int n = worst * 20 + slot;
                        if (n < all.Length && all[n].exists)
                        {
                            slots.Add(slot + ":" + all[n].commute);
                        }
                    }
                    CityAdvisor.src.Core.Transit.RoadSnapshot snap = (read.Roads ?? Array.Empty<CityAdvisor.src.Core.Transit.RoadSnapshot>()).FirstOrDefault(r => r.Index == worst);
                    Diag("Road check: line " + l.Number + " road " + worst + " car lanes " + (snap?.CarLanes ?? -1) + " bus lane " + (snap?.HasBusLane ?? false)
                        + ", nodes " + string.Join(" ", slots) + ", line drives slots " + string.Join(" ", l.Route.Where(n => n.Node / 20 == worst).Select(n => (n.Node % 20).ToString())));
                    // The nodes just before and after each visit of the worst street, with the targets of the node before (lane links).
                    int[] es = TrafficNetwork.edgeStart;
                    int[] et = TrafficNetwork.edgeTarget;
                    List<string> around = new();
                    for (int k = 1; k + 1 < l.Route.Count && es != null && et != null; k++)
                    {
                        int here = l.Route[k].Node;
                        int before = l.Route[k - 1].Node;
                        if (here / 20 != worst || before / 20 == worst)
                        {
                            continue;
                        }
                        List<string> links = new();
                        for (int j = es[before]; j < es[before + 1]; j++)
                        {
                            links.Add(et[j] / 20 + "." + et[j] % 20);
                        }
                        around.Add("from " + before / 20 + "." + before % 20 + " (commute " + all[before].commute + ") into " + worst + "." + here % 20 + ", from links " + string.Join(" ", links));
                    }
                    // The links of every lane end of the worst street, and the node the line takes after each visit.
                    List<string> ends = new();
                    for (int slot = 0; slot < 20 && es != null; slot++)
                    {
                        int n = worst * 20 + slot;
                        if (n + 1 < es.Length && all != null && n < all.Length && all[n].exists && all[n].commute != 1)
                        {
                            List<string> links = new();
                            for (int j = es[n]; j < es[n + 1]; j++)
                            {
                                links.Add(et[j] / 20 + "." + et[j] % 20);
                            }
                            ends.Add(slot + "->" + string.Join(",", links));
                        }
                    }
                    List<string> after = new();
                    for (int k = 0; k + 1 < l.Route.Count; k++)
                    {
                        if (l.Route[k].Node / 20 == worst && l.Route[k + 1].Node / 20 != worst)
                        {
                            after.Add(worst + "." + l.Route[k].Node % 20 + " to " + l.Route[k + 1].Node / 20 + "." + l.Route[k + 1].Node % 20);
                        }
                    }
                    Diag("Road entry: line " + l.Number + " " + string.Join(" | ", around) + "; exits " + string.Join(" | ", after) + "; lane links " + string.Join(" ", ends)
                        + "; stops on road " + (l.Route.Any(n => n.Stop && n.Node / 20 == worst)));
                }
            }
            // 1.5.0 P4: the bus lane corridor plan of the same lines.
            CityAdvisor.src.Core.Transit.BusCorridorPlan plan = CityAdvisor.src.Core.Transit.BusCorridorPlanner.Plan(
                (read.TransitLines ?? Array.Empty<CityAdvisor.src.Core.Transit.TransitLine>())
                    .Where(l => l.Loss != null).Select(l => new CityAdvisor.src.Core.Transit.CorridorLine(l.Number, l.Loss)).ToList(),
                (read.Roads ?? Array.Empty<CityAdvisor.src.Core.Transit.RoadSnapshot>()).GroupBy(r => r.Index).ToDictionary(g => g.Key, g => (double)g.First().LengthMeters));
            Diag("Bus corridor: " + plan.Roads.Count + " roads, " + plan.Meters.ToString("F0") + " m, shared " + plan.SharedRoads + ", roads "
                + string.Join(", ", plan.Roads.Select(r => r.Road + " (" + r.Meters.ToString("F0") + " m, lines " + string.Join("+", r.Lines) + ")"))
                + "; " + string.Join(", ", plan.Lines.Select(l => "line " + l.Number + " " + (l.Before * 100.0).ToString("F0") + "% -> " + (l.After * 100.0).ToString("F0") + "%")));
            Diag("Detour check: lane graph " + (read.Lanes == null ? "none" : read.Lanes.NodeCount + " nodes") + ", route stops " + string.Join("/", (read.TransitLines ?? Array.Empty<CityAdvisor.src.Core.Transit.TransitLine>()).Select(l => l.Route?.Count(n => n.Stop) ?? -1)) + "; "
                + string.Join("; ", CityAdvisor.src.Core.Transit.TransitAdvisor.DetourReports.OrderBy(p => p.Key).Select(p => "line " + p.Key + " " + p.Value)));
            // 1.5.0: the car traffic of the whole city and of the bus lane streets, to compare before and after a change.
            List<CityAdvisor.src.Core.Transit.RoadSnapshot> carRoads = (read.Roads ?? Array.Empty<CityAdvisor.src.Core.Transit.RoadSnapshot>())
                .Where(r => r != null && !r.IsPedestrian && r.CarLanes > 0 && r.LengthMeters > 0f).GroupBy(r => r.Index).Select(g => g.First()).ToList();
            if (carRoads.Count > 0)
            {
                static string Pct(double v) => (v * 100.0).ToString("F0") + "%";
                double laneMeters = carRoads.Sum(r => (double)r.LengthMeters * r.CarLanes);
                double cityFlow = carRoads.Sum(r => (double)r.Flow * r.LengthMeters * r.CarLanes) / laneMeters;
                List<CityAdvisor.src.Core.Transit.RoadSnapshot> slowRoads = carRoads.Where(r => r.Flow < 0.5f).ToList();
                List<CityAdvisor.src.Core.Transit.RoadSnapshot> busRoads = carRoads.Where(r => r.HasBusLane).ToList();
                double busMeters = busRoads.Sum(r => (double)r.LengthMeters);
                double busFlow = busMeters > 0 ? busRoads.Sum(r => (double)r.Flow * r.LengthMeters) / busMeters : 1.0;
                Diag("Traffic: roads " + carRoads.Count + ", car speed " + Pct(cityFlow) + " (by lane metre), under 50%: " + slowRoads.Count + " roads "
                    + slowRoads.Sum(r => r.LengthMeters).ToString("F0") + " m; bus lane roads " + busRoads.Count + " (" + busMeters.ToString("F0") + " m) car speed "
                    + Pct(busFlow) + ": " + string.Join(" ", busRoads.OrderBy(r => r.Index).Select(r => r.Index + "=" + Pct(r.Flow)))
                    + "; worst " + string.Join(", ", carRoads.OrderBy(r => r.Flow).ThenByDescending(r => r.LengthMeters).Take(6)
                        .Select(r => r.Index + " " + Pct(r.Flow) + " " + r.LengthMeters.ToString("F0") + " m " + r.CarLanes + " lanes" + (r.HasBusLane ? " +bus" : ""))));
            }
        }

        /// <summary>A developer log line: written only with "diagnostics": true in settings.json.</summary>
        private void Diag(string text)
        {
            if (settings != null && settings.diagnostics)
            {
                Log(Scrub(text));
            }
        }

        // Every line of the log goes through the scrubber: the Windows user name never reaches the log (S-01).
        private static string homeFolder;
        private static bool homeRead;

        private static string Scrub(string text)
        {
            if (!homeRead)
            {
                homeRead = true;
                try { homeFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
                catch (Exception) { homeFolder = null; }
            }
            return CityAdvisor.src.Core.Robustness.PathScrub.Clean(text, homeFolder);
        }

        public new void LogError(string text)
        {
            base.LogError(Scrub(text));
        }

        public new void LogWarning(string text)
        {
            base.LogWarning(Scrub(text));
        }

        private static void NotifySafe(string text)
        {
            try { SGModAPI.Notify(text, 6f); } catch (Exception) { }
        }

        /// <summary>F6: shows or hides the markers. No toast. ON always shows them: scan now if needed, and show the map.</summary>
        private void ToggleMarkers()
        {
            if (focusOnly)
            {
                ExitFocus();   // The first F6 leaves the focus: the markers stay as the player had them
                return;
            }

            settings.showMarkers = !settings.showMarkers;
            catchmentHidden = !settings.showMarkers;
            if (settings.showMarkers)
            {
                // F1: no scan here. The markers show the last report; an old or empty one starts a scan that begins in the next frame.
                AskForFreshReport(report.Buildings.Count == 0 || dirty);
                uiHidden = false;   // The player asked for the markers: a hidden map is shown again
                map.SetHidden(false);
            }
            else
            {
                // OFF hides everything: the selected marker, its area and the open proposal go too.
                // ON shows only what the filters and "Keep on the map" give (Redraw below).
                ClosePlan();
                ClearVehicle();
                selectedLot = -1;
            }
            Changed();
            // After the redraw, so the numbers are the ones on the map now.
            Diag("F6: markers=" + settings.showMarkers + " buildings=" + report.Buildings.Count
                + " shown=" + map.ActiveCount + " rings=" + overlay.RingCount + " plan=" + (activePlan != null)
                + " transit=" + transitShown + " nature=" + natureShown + " health=" + healthShown
                + " hidden=" + uiHidden + " busy=" + GameBusy.Describe());
        }

        /// <summary>
        /// F6, F9 and the toolbar button never scan: they show the last report. When it is older than <see cref="PanelOpenMaxAge"/> (or
        /// <paramref name="force"/>), the scan is marked as due and its throttle cleared, so the read starts in the next frame. Nothing
        /// is done while a scan is already in flight: its result is on the way.
        /// </summary>
        private void AskForFreshReport(bool force)
        {
            bool old = Time.realtimeSinceStartup - lastApplied > PanelOpenMaxAge;
            if (old || force)
            {
                panelStale = true;   // What is drawn now is old: the result that comes refreshes the panel at once
            }
            if (pending != null || scanJob.IsRunning)
            {
                return;
            }

            if (old || force)
            {
                dirty = true;
                lastScan = float.NegativeInfinity;
            }
        }

        /// <summary>F9 and the toolbar button. An open panel that is shown closes; a hidden one (a game tool is
        /// open) is shown again and stays until the next change of the game tool state.</summary>
        public void TogglePanel()
        {
            if (panel.IsOpen && panel.IsVisible)
            {
                ClearVehicle();   // The vehicle card and its follow close with the panel
                panel.Close();
                return;
            }
            if (!cityReady)
            {
                return;
            }

            // Player intent wins: show everything now.
            uiHidden = false;
            map.SetHidden(false);
            // F1: the panel opens with the last report, always (R-02). A report older than 2 s starts a scan in the next frame.
            AskForFreshReport(false);
            if (panel.IsOpen)
            {
                panel.SetVisible(true);
            }
            else
            {
                panel.Open(this, formatter.Get(TextKeys.PanelTitle));
            }
            newspaper.Place();   // 2.5.0: it was open: beside the panel, not under it
            Redraw();
        }

        // The plan pin while a game build tool is open (the plan is not closed by the tool).
        private bool toolPlan;
        private SitePlan toolSite;
        private CoverageService? toolService;
        private HashSet<int> toolLotsBefore = new();
        private const float PlanBuiltRadius = 200f;

        // The welcome tour comes back at the step it was on; after two interruptions by game tools it stays closed this session.
        private int welcomeResume;
        private int welcomeInterrupts;
        private readonly NewsSession newsSession = new();   // The "What's new" window of this session: marked when shown, reopened after a game tool
        private bool newsLogPending;                        // 1.7.1: the "not shown yet" line of the log is written once per run
        private const int KeyNoticeLines = 2;               // 1.8.1: more shared keys are in the mod's options
        private bool keyNoticeOpen;                         // The welcome window shows the key notice now
        private bool keyNoticeChecked;                      // Looked at once per city; again after a game tool closed it
        private int keyNoticeInterrupts;
        private string keyNoticeSignature;

        /// <summary>
        /// A game tool or menu opened: hide the panel, markers and drawings. The open proposal is closed, except when only a
        /// game build tool is open: then its pin and ring stay (keepPlan) until a building of the service appears near it.
        /// </summary>
        private void HideForTool(bool keepPlan)
        {
            StartGuide();   // 2.3.0 §4.3: before the plan closes below, so the chosen card is still known
            uiHidden = true;
            if (keepPlan && activePlan?.Plan?.Site != null && activePlan.Service.HasValue)
            {
                toolPlan = true;
                toolSite = activePlan.Plan.Site;
                toolService = activePlan.Service;
                toolLotsBefore = new HashSet<int>(report.Buildings.Where(b => b.Snapshot.Service == toolService).Select(b => b.Snapshot.LotIndex));
            }
            else
            {
                toolPlan = false;
                ClosePlan();   // A game tool or menu: the proposal ring does not come back after it
            }
            map.SetHidden(true);   // First: whatever fails below, the map is hidden
            ClearVehicle();
            panel.SetVisible(false);
            newspaper.Close();   // 2.5.0: it stays in the City tab
            if (welcome.IsOpen)
            {
                if (keyNoticeOpen)
                {
                    keyNoticeOpen = false;
                    keyNoticeInterrupts++;
                    keyNoticeChecked = false;   // 1.8.1: it comes back when the tool closes
                }
                else
                {
                    welcomeResume = welcome.Step;
                    if (welcome.IsNews)
                    {
                        newsSession.Interrupted();
                    }
                    else
                    {
                        welcomeInterrupts++;
                    }
                }
                welcome.Close();   // Not marked as done: the trigger opens it again at the same step
            }
            RedrawOverlay();
        }

        /// <summary>
        /// 2.3.0 §4.3: starts the guide when a game tool opens over a chosen card with a guide, and only the card's homes are shown.
        /// Keeps the card, its route and, for lanes, whether they were connected already. Called before the plan closes.
        /// </summary>
        private void StartGuide()
        {
            if (guideCard != null)
            {
                return;   // It runs already: the player hid the game's UI (key U) with the tool open. The guide comes back with the UI
            }
            if (toolPlan || !focusOnly || focusId == null)
            {
                return;
            }
            Advice card = CardById(focusId);
            if (card?.Guide == null)
            {
                return;
            }
            var info = card.Guide;
            guideCard = card;
            guideInfo = info;
            guideRoads = FocusRoads(card.Id);
            guideRoute = CityAdvisor.src.Game.Transit.BusGuideReader.RouteOf(info.LineId);
            // An exit card names its Exit fix; an entry card does not. Only lanes guides test connections.
            guideExit = card.FixKey == BusAdviceKeys.MissedFixExit;
            guideConnected = info.Kind == CityAdvisor.src.Core.Transit.GuideKind.Lanes && card.Lanes != null
                && CityAdvisor.src.Game.Transit.BusGuideReader.Connected(card.Lanes, guideExit);
            guideShown = null;
            nextGuideCheck = 0f;
        }

        /// <summary>2.3.0 §4.3: ends the guide and takes its ring and card off the map. Safe when no guide runs.</summary>
        private void EndGuide()
        {
            if (guideCard == null)
            {
                return;
            }
            guideCard = null;
            guideInfo = null;
            guideRoute = null;
            guideRoads = null;
            guideConnected = false;
            guideShown = null;
            HideGuide();
        }

        /// <summary>Takes the step card, the ring and the pins of the guide off the map.</summary>
        private void HideGuide()
        {
            map.HideGuideCard();
            map.SetGuideRing(null, null);
            map.SetLanePins(null);
            map.SetGuideStopPins(null);
        }

        /// <summary>
        /// 2.3.0 §4.3: while a game tool is open, reads the guide 4 times a second. The guide steps aside while a menu is open.
        /// A lanes guide that connects takes the route as its start. The map is redrawn only when the step or the open tool changes.
        /// </summary>
        private void UpdateGuide()
        {
            if (!GameBusy.ToolOnly())
            {
                if (guideShown != null)
                {
                    guideShown = null;   // Redrawn when the tool is shown again
                    HideGuide();
                    layers.ClearTransit();   // The line and the streets too: a menu is open over the map
                    layers.ClearJams();
                    transitShown = false;
                    nextGuideCheck = 0f;   // Back at once when the menu closes
                }
                return;
            }
            if (Time.realtimeSinceStartup < nextGuideCheck)
            {
                return;
            }
            nextGuideCheck = Time.realtimeSinceStartup + GuideCheckSeconds;
            if (!guideConnected && guideInfo.Kind == CityAdvisor.src.Core.Transit.GuideKind.Lanes && guideCard.Lanes != null
                && CityAdvisor.src.Game.Transit.BusGuideReader.Connected(guideCard.Lanes, guideExit))
            {
                guideConnected = true;
                guideRoute = CityAdvisor.src.Game.Transit.BusGuideReader.RouteOf(guideInfo.LineId);   // The new route counts from here
            }
            // The open tool is part of the key: the drawing changes with it, also when the step does not (see DrawGuide).
            string key = GuideStep() + (CityAdvisor.src.Game.Transit.BusGuideReader.LaneEditorOn() ? "|lanes" : "")
                + (CityAdvisor.src.Game.Transit.BusGuideReader.BusListOn() ? "|list" : "");
            if (key != guideShown)
            {
                guideShown = key;
                RedrawOverlay();
            }
        }

        /// <summary>2.3.0 §4.4: the step now, from the game and the line. Reads only; the connections are read by UpdateGuide.</summary>
        private CityAdvisor.src.Core.Transit.GuideText GuideStep()
        {
            bool routeChanged = CityAdvisor.src.Core.Transit.BusGuide.RouteChanged(guideRoute, CityAdvisor.src.Game.Transit.BusGuideReader.RouteOf(guideInfo.LineId));
            bool usesTarget = guideInfo.TargetRoad >= 0 && CityAdvisor.src.Game.Transit.BusGuideReader.RouteUses(guideInfo.LineId, guideInfo.TargetRoad);
            return CityAdvisor.src.Core.Transit.BusGuide.Step(guideInfo.Kind, CityAdvisor.src.Game.Transit.BusGuideReader.LaneEditorOn(),
                CityAdvisor.src.Game.Transit.BusGuideReader.BusListOn(), guideConnected, routeChanged, usesTarget);
        }

        /// <summary>
        /// 2.3.0 §4.3 table, with the map suppressed by the game tool. Lane editor: the line thin, a ring, "Line N" and the pins 1 and 2,
        /// no street bands (they would cover the lanes). Bus list: the step card only, plus the bands of a detour. Other tool: the line,
        /// a ring and "Line N", and the bands of a detour.
        /// </summary>
        private void DrawGuide()
        {
            HideGuide();
            if (guideCard == null || !GameBusy.ToolOnly())
            {
                return;
            }

            CityAdvisor.src.Core.Transit.GuideText step = GuideStep();
            string line = formatter.Get(TextKeys.LegendLine, guideInfo.LineNumber);
            string list = GameServices.GameText("mantrans") ?? "Manage Transit Lines";
            map.ShowGuideCard(line, adviceTexts.GuideStep(step, guideCard, list));

            bool laneEditor = CityAdvisor.src.Game.Transit.BusGuideReader.LaneEditorOn();
            bool busList = CityAdvisor.src.Game.Transit.BusGuideReader.BusListOn() && !laneEditor;
            TransitLine lineNow = transitLines?.FirstOrDefault(l => l.Id == guideInfo.LineId);
            bool detour = guideInfo.Kind == CityAdvisor.src.Core.Transit.GuideKind.Detour;
            // 2.3.0 §6.3: the bus list shows the detour's two numbered stops (on guideHost: the map's own pins are hidden with the map)
            if (detour && busList && guideCard.StopPins != null && guideCard.StopPins.Count == 2)
            {
                Vector3 tip = CityAdvisor.src.Game.Transit.BusGuideReader.StopIconOffset();   // The pins go over the game's icons
                map.SetGuideStopPins(new[]
                {
                    (new Vector3(guideCard.StopPins[0].X, guideCard.StopPins[0].Y, guideCard.StopPins[0].Z) + tip, Convert.ToString(guideCard.Args[1], System.Globalization.CultureInfo.InvariantCulture)),
                    (new Vector3(guideCard.StopPins[1].X, guideCard.StopPins[1].Y, guideCard.StopPins[1].Z) + tip, Convert.ToString(guideCard.Args[2], System.Globalization.CultureInfo.InvariantCulture)),
                });
            }

            if (laneEditor)
            {
                map.SetLanePins(guideCard.Lanes);
            }
            if (!busList && guideCard.Target != null)
            {
                map.SetGuideRing(new Vector3(guideCard.Target.X, guideCard.Target.Y + RoadLift, guideCard.Target.Z), line);   // The junction of the card
            }

            if (lineNow != null && !busList)
            {
                layers.ShowLines(new[] { lineNow }, mode => TransitLayerSettings.For(settings.transitLayers, mode), lineNow.Id,
                    force: true, thin: laneEditor);
                transitShown = true;
            }
            if (detour && !laneEditor)
            {
                layers.ShowJams(guideRoads ?? new List<CongestedRoad>());   // The red and green streets of the detour
            }
        }

        /// <summary>Opens the welcome tour at a step. Finishing it (Start playing, Skip or X) marks it as done.</summary>
        private void OpenWelcome(int step)
        {
            welcome.Open(WelcomeText, FinishWelcome, step, Path.Combine(Folder, "icon.png"));
        }

        /// <summary>The text of a tour key. Two steps name the keys the player set (the game's own bindings).</summary>
        private string WelcomeText(string key)
        {
            return key == TextKeys.WelcomeStep2Body ? formatter.Get(key, KeyLabel(windowKey))
                : key == TextKeys.WelcomeStep5Body ? formatter.Get(key, KeyLabel(markersKey))
                : formatter.Get(key);
        }

        private void FinishWelcome()
        {
            welcomeResume = 0;
            welcomeInterrupts = 0;
            var after = WhatsNew.AfterTour(settings.welcomeDone, settings.lastSeenVersion);
            if (!settings.welcomeDone)
            {
                // A new player saw the tour, which already covers the functions of this version: no news window, no NEW chips.
                settings.lastSeenVersion = after.LastSeenVersion;
                foreach (string id in WhatsNew.ChipIds)
                {
                    if (!settings.seenNew.Contains(id))
                    {
                        settings.seenNew.Add(id);
                    }
                }
            }
            settings.welcomeDone = true;
            SaveSettings();
        }

        /// <summary>Opens "What's new" at a card. The version was marked as seen when the window was first shown (see Tick).</summary>
        private void OpenNews(IReadOnlyList<WhatsNewCard> cards, int card)
        {
            newsCards = cards;
            welcome.OpenNews(WelcomeText, formatter.Get(TextKeys.WhatsNewTitle, WhatsNew.CurrentVersion), cards, FinishNews, OnNewsAction, card);
        }

        private IReadOnlyList<WhatsNewCard> newsCards = Array.Empty<WhatsNewCard>();   // The cards of the news window now (or the last one)

        private void FinishNews()
        {
            // The version is marked already. Closing the window (Close, the X, Escape, a button that leaves) only ends the session state.
            welcomeResume = 0;
            welcomeInterrupts = 0;
            newsSession.Finished();
        }

        /// <summary>1.8.1: opens the notice of a key that another mod also uses. Once per set of shared keys (see KeyNotice).</summary>
        private void TryKeyNotice()
        {
            List<(SGModKey Key, string Owner)> clashes = KeyClashes();
            if (clashes == null)
            {
                keyNoticeChecked = true;
                return;
            }

            string signature = KeyNotice.Signature(clashes.Select(c => (KeyLabel(c.Key), c.Owner)));
            if (signature == null && !string.IsNullOrEmpty(settings.keyNoticeSeen))
            {
                settings.keyNoticeSeen = null;   // No key is shared now: if it comes back, the player sees it again
                settingsSave.Request(Time.unscaledTime);
            }
            if (!KeyNotice.ShouldShow(signature, settings.keyNoticeSeen, keyNoticeInterrupts))
            {
                keyNoticeChecked = true;
                return;
            }

            keyNoticeSignature = signature;
            OpenKeyNotice();
            if (keyNoticeOpen)
            {
                keyNoticeChecked = true;   // Not open (the game's UI is not ready): tried again at the next frame
                UnityEngine.Debug.Log("City Advisor: shared key notice shown: " + signature);
            }
        }

        private void OpenKeyNotice()
        {
            string body = string.Join("\n", KeyClashTexts().Take(KeyNoticeLines));
            var cards = new[] { new WhatsNewCard(WhatsNew.CurrentVersion, TextKeys.KeyNoticeTitle, TextKeys.ConfigKeyClash, WhatsNewAction.None) };
            welcome.OpenNews(key => key == TextKeys.ConfigKeyClash ? body : formatter.Get(key), formatter.Get(TextKeys.PanelTitle), cards,
                FinishKeyNotice, null, 0);
            keyNoticeOpen = welcome.IsOpen;
        }

        /// <summary>The player closed the notice (Close or the X): this set of shared keys is not shown again.</summary>
        private void FinishKeyNotice()
        {
            keyNoticeOpen = false;
            settings.keyNoticeSeen = keyNoticeSignature;
            SaveSettings();
            FlushSettings();
        }

        /// <summary>A button of a news card. Returns true when the window must close.</summary>
        private bool OnNewsAction(WhatsNewAction action)
        {
            switch (action)
            {
                case WhatsNewAction.ShowBusAdvice:
                    {
                        // The window hides the map, so it steps aside while the player looks at the panel. It is not finished:
                        // when the panel closes, it opens again at the next card. On the last card there is nothing left: it closes.
                        int next = welcome.Step + 1;
                        if (next >= newsCards.Count)
                        {
                            ShowTransportPanel();
                            return true;
                        }

                        welcomeResume = next;
                        newsSession.Pause();
                        welcome.Close();
                        ShowTransportPanel();
                        return false;
                    }
                case WhatsNewAction.ShowNewspaper:
                    {
                        // 2.5.0: like the bus advice: the news step aside, and come back at the next card when the paper closes.
                        int next = welcome.Step + 1;
                        if (next < newsCards.Count)
                        {
                            welcomeResume = next;
                            newsSession.Pause();
                            welcome.Close();
                            ((IPanelHost)this).OpenPaper();
                            return false;
                        }
                        welcome.Close();
                        FinishNews();
                        ((IPanelHost)this).OpenPaper();
                        return false;
                    }
                case WhatsNewAction.TryDarkTheme:
                    // A toggle: dark from light, light from dark. The window is built again in the new theme, at the same card.
                    SetTheme(Palette.IsDark ? (int)UiTheme.Light : (int)UiTheme.Dark);
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>The panel, open on the Transport category (Services mode, Problems tab).</summary>
        private void ShowTransportPanel()
        {
            if (!cityReady)
            {
                return;
            }

            ClosePlan();
            ClearVehicle();
            selection.FilterChanged();
            filter.Clear();
            _ = filter.Add(Category.Transport);
            settings.subTypes = new List<int>();
            uiHidden = false;
            map.SetHidden(false);
            if (panel.IsOpen)
            {
                panel.Close();   // A new opening: Services mode and the Problems tab
            }
            panel.Open(this, formatter.Get(TextKeys.PanelTitle));
            Changed();
        }

        /// <summary>Light (0) or dark (1). Saved; the open windows are built again by <see cref="OnThemeChanged"/>.</summary>
        private void SetTheme(int theme)
        {
            settings.theme = Mathf.Clamp(theme, 0, 1);
            SaveSettings();
            Palette.SetTheme((UiTheme)settings.theme);
        }

        /// <summary>The theme changed: every open window of the mod is built again in the new colours.</summary>
        private void OnThemeChanged()
        {
            try
            {
                RebuildOpenWindows();
                Redraw();
            }
            catch (Exception e)
            {
                LogError("Theme change failed: " + e.Message);
            }
        }

        /// <summary>
        /// Builds the open windows again (new language or new theme): the panel keeps its selection and plan, the options window,
        /// the tour or the news come back where they were. The vehicle card builds itself again at its next update.
        /// </summary>
        private void RebuildOpenWindows()
        {
            newspaper.Rebuild();   // 2.5.0: the same page, with the new texts and colours
            if (panel.IsOpen)
            {
                // The panel is built with its texts and colours. Closing the window clears the selection and the plan: keep them.
                int keepLot = selectedLot;
                Advice keepPlan = activePlan;
                TaxClass? keepZone = zoneOpen;   // CD3m: the new theme keeps the open class
                ZoneAnswer keepZoneAnswer = zoneAnswer;
                bool wasVisible = panel.IsVisible;
                Vector2? keepAt = AnchorOf(panel.WindowRect);   // 1.7.0 A7: the window keeps its place
                panel.Close();
                panel.Open(this, formatter.Get(TextKeys.PanelTitle));
                panel.SetVisible(wasVisible);
                PlaceBack(panel.WindowRect, keepAt);
                selectedLot = keepLot;
                activePlan = keepPlan;
                if (keepZone is TaxClass openAgain)
                {
                    zoneOpen = openAgain;
                    zoneAnswer = keepZoneAnswer;
                    StartZoneRead();   // The places are read again for the same class
                }
            }
            if (settingsPanel.IsOpen)
            {
                Vector2? keepAt = AnchorOf(settingsPanel.WindowRect);   // 1.7.0 A7
                settingsPanel.Close();
                ((IPanelHost)this).OpenSettings();
                PlaceBack(settingsPanel.WindowRect, keepAt);
            }
            if (welcome.IsOpen)
            {
                // The tour or the news, at the step or card it was on.
                int step = welcome.Step;
                bool news = welcome.IsNews;
                welcome.Close();
                if (keyNoticeOpen)
                {
                    OpenKeyNotice();   // 1.8.1
                }
                else if (news)
                {
                    OpenNews(newsCards, step);
                }
                else
                {
                    OpenWelcome(step);
                }
            }
        }

        /// <summary>1.7.0 A7: the place of an open window, or null.</summary>
        private static Vector2? AnchorOf(RectTransform rect) => rect != null ? rect.anchoredPosition : (Vector2?)null;

        /// <summary>
        /// 1.7.0 A7: puts a rebuilt window back where it was, then moves it inside the screen when it is out (a smaller
        /// language or theme can change the size). Never throws.
        /// </summary>
        private void PlaceBack(RectTransform rect, Vector2? at)
        {
            if (rect == null || at == null)
            {
                return;
            }
            try
            {
                rect.anchoredPosition = at.Value;
                // R8: the root canvas, as ServicePanel.ScreenRect does. Without one the window stays where it was placed.
                Canvas canvas = rect.GetComponentInParent<Canvas>();
                RectTransform root = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.transform as RectTransform : null;
                if (root == null)
                {
                    LogError("Window place not kept: no root canvas");
                    return;
                }
                Vector3[] window = new Vector3[4];
                Vector3[] screen = new Vector3[4];
                rect.GetWorldCorners(window);   // 0: bottom left, 2: top right
                root.GetWorldCorners(screen);
                float dx = Mathf.Max(0f, screen[0].x - window[0].x) + Mathf.Min(0f, screen[2].x - window[2].x);
                float dy = Mathf.Max(0f, screen[0].y - window[0].y) + Mathf.Min(0f, screen[2].y - window[2].y);
                rect.position += new Vector3(dx, dy, 0f);
            }
            catch (Exception e)
            {
                LogError("Window place not kept: " + e.Message);
            }
        }

        bool IPanelHost.IsNewChipVisible(string id)
        {
            return WhatsNew.ChipShown(id, settings.seenNew, settings.newCityLoads);
        }

        void IPanelHost.DismissNewChip(string id)
        {
            if (id != null && !settings.seenNew.Contains(id))
            {
                settings.seenNew.Add(id);
                SaveSettings();
            }
        }

        /// <summary>The options window: "Show the welcome tour again" opens the tour at its first step.</summary>
        private void ShowWelcomeAgain()
        {
            welcomeResume = 0;
            welcomeInterrupts = 0;
            OpenWelcome(0);
        }

        /// <summary>The game tool closed: show what was visible before. A panel closed meanwhile stays closed.</summary>
        private void ShowAfterTool()
        {
            EndGuide();   // 2.3.0 §4.3: the guide ends when the mod is shown again; the card stays chosen, as before
            toolPlan = false;
            map.SetPlanHidden(false);
            uiHidden = false;
            panel.SetVisible(true);
            map.SetHidden(false);
            Guard(() => overlay.GroundChanged());   // 2.2.1: the player may have moved earth
            Redraw();
        }

        // ---- IPanelHost ----

        void IPanelHost.ToggleFilter(Category category)
        {
            ClosePlan();   // The proposal belongs to the view it was opened in
            ClearVehicle();
            selection.FilterChanged();   // SPEC v8.5: a new filter shows its summary, not an old choice
            if (!filter.Remove(category))
            {
                _ = filter.Add(category);
                if (category == Category.Nature)
                {
                    dirty = true;   // The next scan reads the nature sources
                }
            }
            settings.subTypes = new List<int>();   // Chips belong to one category: a new choice starts with all
            Changed();
        }

        void IPanelHost.ClearFilter()
        {
            ClosePlan();
            ClearVehicle();
            selection.FilterChanged();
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
        void IPanelHost.ClosePlan()
        {
            if (activePlan != null)
            {
                ClosePlan();
                Redraw();
            }
        }

        /// <summary>The panel changed what it shows (mode, tab): the detail and the open proposal close, and the panel is drawn again.</summary>
        void IPanelHost.ClearSelection()
        {
            ClosePlan();
            ClearSelection();   // Clears the selection and redraws
        }

        /// <summary>
        /// "Show homes" / "Go to the home": the category of the card becomes the filter, the markers come on (its
        /// homes are a map layer of that filter) and the camera moves to the place, or to the one place.
        /// </summary>
        void IPanelHost.ShowPlaces(Advice chosen)
        {
            IReadOnlyList<MapTarget> own = chosen == null ? null : FocusPlaces.PlacesOf(chosen);
            if (own == null || own.Count == 0)
            {
                return;
            }

            if (focusOnly && focusId == chosen.Id)
            {
                ExitFocus();   // The button toggles
                return;
            }
            // From the focus "all", a click on an alert switches to that one alert (no toggle off).

            // Focus mode: only the homes of this card are drawn. The filter and the settings are not touched,
            // so leaving the focus gives back exactly the map the player had.
            if (activePlan != null && activePlan.Id != chosen.Id)
            {
                ClosePlan();
            }
            ClearVehicle();
            vehicleMarkers.Clear();
            uiHidden = false;
            map.SetHidden(false);
            MapTarget at = own.Count == 1 ? own[0]
                : chosen.Target ?? (chosen.Places.Count > 0 ? chosen.Places[0] : new MapTarget(own.Average(p => p.X), own.Average(p => p.Y), own.Average(p => p.Z)));
            GameServices.GoTo(at.X, at.Y, at.Z, panel.ScreenRect());
            focusOnly = true;
            focusAll = false;
            focusId = chosen.Id;
            StartFocusKeep(chosen);
            StartWidening();   // 1.7.0 B5.5
            Redraw();
        }

        void IPanelHost.FocusAllAlerts()
        {
            if (focusAll)
            {
                ExitFocus();   // The button toggles
                return;
            }

            IReadOnlyList<Advice> cards = FocusPlaces.Cards(advice);
            List<(int Card, MapTarget At)> places = FocusPlaces.Union(cards, MapMarkers.MaxFocus);
            if (places.Count == 0)
            {
                return;
            }

            ClosePlan();
            ClearVehicle();
            vehicleMarkers.Clear();
            uiHidden = false;
            map.SetHidden(false);
            GameServices.GoTo(places.Average(p => p.At.X), places.Average(p => p.At.Y), places.Average(p => p.At.Z), panel.ScreenRect());
            alertSlots.Clear();
            focusOnly = true;
            focusAll = true;
            focusId = FocusAllId;
            ClearFocusKeep();
            Redraw();
        }

        bool IPanelHost.FocusIsAll => focusOnly && focusAll;

        int IPanelHost.FocusAllCount => focusAllCount;

        int IPanelHost.AlertColour(string cardId) => alertSlots.Of(cardId);

        /// <summary>Leaves the focus mode: every layer comes back as it was (nothing was changed to hide them).</summary>
        private void ExitFocus()
        {
            focusOnly = false;
            focusAll = false;
            focusId = null;
            ClearFocusKeep();
            map.ClearFocus();
            Redraw();
        }

        ZoneGuide IPanelHost.Zone => contract.LotCheck ? zoneGuide : null;

        // ---- Where to zone (2.6.0 C) ----

        ZoneAnswer IPanelHost.ZoneOf(TaxClass c) => zoneOpen == c ? zoneAnswer : null;

        TaxClass? IPanelHost.OpenZone => zoneOpen;

        void IPanelHost.ToggleZone(TaxClass c)
        {
            if (zoneOpen == c)
            {
                CloseZone();
            }
            else
            {
                TurnMarkersOn();   // CD3i: the places are drawn with the markers (F6)
                zoneOpen = c;   // One class at a time: this one replaces the open one
                zoneAnswer = null;
                StartZoneRead();
            }
            Redraw();
        }

        void IPanelHost.ShowMarkers() => TurnMarkersOn();

        // CD3m: the zone read waits for the game's vegetation sweeps, which only the running simulation adds.
        bool IPanelHost.ZoneWaitsForGame => zoneReader.Running && zoneSource != null && (zoneSource.WarmingUp || zoneSource.VegetationSweeps == 0);

        private CityAdvisor.src.Game.GameZoneMapSource zoneSource;

        /// <summary>
        /// CD3i: the markers go on when the panel shows something drawn with them, as the vehicle follow does. Silent: no toast.
        /// F6 turns them off again.
        /// </summary>
        private void TurnMarkersOn()
        {
            if (settings.showMarkers)
            {
                return;
            }

            settings.showMarkers = true;
            catchmentHidden = false;
            AskForFreshReport(report.Buildings.Count == 0 || dirty);
            uiHidden = false;
            map.SetHidden(false);
            Changed();
        }

        void IPanelHost.GoToZone(int place)
        {
            IReadOnlyList<ZonePlace> places = zoneAnswer?.Places;
            if (zoneAnswer == null || zoneAnswer.State != ZoneAnswerState.Places || places == null || place < 1 || place > places.Count)
            {
                return;
            }
            ZoneSide side = places[place - 1].Side;
            GameServices.GoTo((float)side.At.X, side.Y, (float)side.At.Z, panel.ScreenRect());
        }

        /// <summary>Starts the read of the open class. The last answer stays until the new one ends, so the order of its places is kept.</summary>
        private void StartZoneRead()
        {
            zoneReadAgain = false;
            if (zoneOpen is not TaxClass c)
            {
                return;
            }
            try
            {
                zoneSource = new CityAdvisor.src.Game.GameZoneMapSource(zoneHomes, zoneRoads);
                zoneReader.Start(zoneSource, c);
            }
            catch (System.Exception e)
            {
                zoneAnswer = new ZoneAnswer { Class = c, State = ZoneAnswerState.Failed };
                LogError("Zone: " + e.Message);
            }
        }

        /// <summary>Cancels the read and closes the class: the block and the streets go.</summary>
        /// <summary>CD3k: a class has places to show with a demand of 1 or more. No line of the class: nothing closes it.</summary>
        private bool ZoneDemandOk(TaxClass c) => CityAdvisor.src.Core.City.ZoneDemandRule.Keeps(report?.Overview?.Demand?.Lines, c);

        private bool zoneReadAgain;   // 2.7.0 CA-1: a scan came while the zone read was in work

        private int outsideNamesSeen;   // CD3m: the names of the other mods' lines at the last result

        private void CloseZone()
        {
            zoneReader.Cancel();
            zoneOpen = null;
            zoneAnswer = null;
        }

        /// <summary>One step of the zone read a frame. When it ends, the new answer keeps the order of the places on the screen.</summary>
        private void TickZone()
        {
            if (zoneOpen == null || !zoneReader.Running || !zoneReader.Step())
            {
                return;
            }
            if (zoneReader.FirstError != null)
            {
                zoneAnswer = new ZoneAnswer { Class = zoneOpen.Value, State = ZoneAnswerState.Failed };
                LogError("Zone: " + zoneReader.FirstError);
            }
            else if (zoneReader.Answer != null)
            {
                ZoneAnswer next = zoneReader.Answer;
                if (zoneAnswer != null && zoneAnswer.State == ZoneAnswerState.Places && next.State == ZoneAnswerState.Places)
                {
                    next.Places = ZoneRank.KeepOrder(zoneAnswer.Places, next.Places);
                }
                zoneAnswer = next;
            }
            if (zoneReadAgain)
            {
                StartZoneRead();   // 2.7.0 CA-1: now with the data of the last scan; the answer stays on the screen
            }
            Redraw();
        }

        /// <summary>2.6.0 C: what the zone block and its streets show, for the panel signature.</summary>
        private int ZoneSignature()
        {
            unchecked
            {
                int hash = zoneOpen == null ? 0 : (int)zoneOpen.Value + 1;
                if (zoneAnswer == null)
                {
                    return hash;
                }
                hash = (hash * 31) + (int)zoneAnswer.State;
                hash = (hash * 31) + zoneAnswer.EmptyLots;
                hash = (hash * 31) + (int)zoneAnswer.Cause;
                foreach (ZonePlace p in zoneAnswer.Places)
                {
                    hash = (hash * 31) + p.Side.StreetId;
                    hash = (hash * 31) + (p.Side.Left ? 1 : 0);
                    hash = (hash * 31) + (p.Against != null && p.Against.Count > 0 ? 1 : 0);
                }
                return hash;
            }
        }

        /// <summary>The streets of the open class's places in green, with their numbers 1 to 5 on the map (the bus guide's pins). Not in a focus, nor with the map hidden.</summary>
        private void DrawZoneMap()
        {
            bool show = zoneOpen != null && zoneAnswer != null && zoneAnswer.State == ZoneAnswerState.Places
                && focusId == null && !focusOnly && !MapSuppressed && settings.showMarkers;   // CD3i: F6 hides the streets and the numbers too
            if (!show)
            {
                if (zoneDrawn)
                {
                    layers.ClearJams();
                    map.SetZonePins(null);
                    zoneDrawn = false;
                }
                return;
            }
            var roads = new List<CongestedRoad>();
            var pins = new List<(Vector3 At, string Label)>();
            for (int i = 0; i < zoneAnswer.Places.Count; i++)
            {
                ZoneSide side = zoneAnswer.Places[i].Side;
                RoadSnapshot road = zoneRoads.FirstOrDefault(r => r.Index == side.StreetId);
                if (road != null)
                {
                    roads.Add(new CongestedRoad(road.Index, new[] { road.Start, road.Mid, road.End }, Severity.Ok, 0f, 0));
                }
            }
            foreach (CityAdvisor.src.Core.Zoning.ZonePin pin in CityAdvisor.src.Core.Zoning.ZonePinModel.Of(zoneAnswer))
            {
                pins.Add((new Vector3(pin.X, pin.Y, pin.Z), pin.Label));
            }
            layers.ShowJams(roads);
            map.SetZonePins(pins);   // 2.6.0 C: its own pins, not the bus guide's
            zoneDrawn = true;
        }

        /// <summary>The card with this id. The button of a goal plan (1.6.0 §4.3) has no card on the list: the guide makes it.</summary>
        private Advice CardById(string id) => advice.FirstOrDefault(a => a.Id == id) ?? (id == ZoneGuide.CardId ? ((IPanelHost)this).Zone?.FocusCard() : null);

        string IPanelHost.FocusedCard => focusOnly && !focusAll ? focusId : null;

        bool IPanelHost.FocusReading => focusOnly && !focusAll && focusReading;

        string IPanelHost.FocusNotice => focusNotice;

        void IPanelHost.ExitFocus()
        {
            if (focusOnly)
            {
                ExitFocus();
            }
            else if (focusNotice != null)
            {
                ClearFocusKeep();   // The notice of a closed focus goes away with its close button
                Redraw();
            }
        }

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

            if (focusOnly)
            {
                focusOnly = false;   // The proposal needs the map: the focus ends
                focusAll = false;
                focusId = null;
                ClearFocusKeep();
                map.ClearFocus();
            }
            activePlan = chosen;
            ClearVehicle();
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
            CloseZone();   // 2.6.0 C
            ClosePlan();
            ClearVehicle();
            selectedLot = -1;
            Redraw();
        }

        void IPanelHost.OpenSettings()
        {
            // The gear toggles the options window: a second click closes it.
            settingsPanel.Toggle(formatter.Get(TextKeys.ConfigTitle), LanguageCatalog.Languages, settings?.language,
                SetLanguage, () => button?.ResetPosition(), ResetAllSettings, key => formatter.Get(key),
                () => formatter.Get(TextKeys.RingsStrength, Mathf.RoundToInt(settings.ringOpacity * 100f)),
                StepRingStrength, () => formatter.Get(TextKeys.ConfigTextSizeValue, Mathf.RoundToInt(settings.textScale * 100f)),
                StepTextScale, LayerToggles(), ShowWelcomeAgain, new SettingsPanel.Extras
                {
                    Theme = () => settings.theme,
                    SetTheme = SetTheme,
                    ThemeChipVisible = () => WhatsNew.ChipShown(WhatsNew.ChipTheme, settings.seenNew, settings.newCityLoads),
                    DismissThemeChip = () => ((IPanelHost)this).DismissNewChip(WhatsNew.ChipTheme),
                    RuleMods = () => contract.RuleMods,
                    KeysLine = () => formatter.Get(TextKeys.ConfigKeys, KeyLabel(windowKey), KeyLabel(markersKey)),   // {0} panel, {1} map
                    KeyClashLines = KeyClashTexts,
                });
        }

        void IPanelHost.ToggleTheme()
        {
            ((IPanelHost)this).DismissNewChip(WhatsNew.ChipTheme);
            SetTheme(Palette.IsDark ? (int)UiTheme.Light : (int)UiTheme.Dark);
        }

        /// <summary>The "Map layers" choices: per transit mode lines, stops and vehicles, then the two nature layers.</summary>
        private IReadOnlyList<SettingsPanel.LayerToggle> LayerToggles()
        {
            List<SettingsPanel.LayerToggle> list = new();
            foreach (ITransitSource source in transitSources)
            {
                TransitLayerSettings s = TransitLayerSettings.For(settings.transitLayers, source.Mode);
                list.Add(Toggle(TextKeys.LayerLines, () => s.showLines, on => s.showLines = on));
                list.Add(Toggle(TextKeys.LayerStops, () => s.showStops, on => s.showStops = on));
            }
            // 2.5.1: two choices for each kind of other-mod line, only for the kinds the city has
            foreach (TransitMode kind in new[] { TransitMode.Ferry, TransitMode.CableCar, TransitMode.OtherLine })
            {
                if (!ferries.Any(f => f.Shape.Mode == kind))
                {
                    continue;
                }
                LineWords words = FerryText.WordsOf(kind);
                TransitLayerSettings f = TransitLayerSettings.For(settings.transitLayers, kind);
                list.Add(Toggle(words.LayerLines, () => f.showLines, on => f.showLines = on));
                list.Add(Toggle(words.LayerStops, () => f.showStops, on => f.showStops = on));
            }
            list.Add(Toggle(TextKeys.LayerNatureSources, () => settings.showNatureSources, on => settings.showNatureSources = on));
            list.Add(Toggle(TextKeys.LayerLowNature, () => settings.showLowNature, on => settings.showLowNature = on));
            list.Add(Toggle(WealthKeys.SettingsHomeCard, () => settings.homeCard, on => settings.homeCard = on));
            list.Add(Toggle(CityAdvisor.src.Core.Yearly.PaperKeys.Setting, () => settings.newspaper, on => settings.newspaper = on));   // 2.5.0

            // Vehicles: one row per fleet with three choices. Grey when the position check failed.
            foreach (FleetKind kind in FleetKinds.All)
            {
                // 1.8.0: the fire trucks row only when another mod publishes trucks; "parked" only once one was read parked here.
                if (kind == FleetKind.Fire && !outsideFleet.Published)
                {
                    continue;
                }
                FleetLayerSettings f = FleetLayerSettings.For(settings.fleetLayers, kind);
                string group = fleetTexts.Group(kind);
                list.Add(FleetToggle(group, TextKeys.LayerFleetShow, () => f.showVehicles, on => f.showVehicles = on));
                if (kind != FleetKind.Fire || outsideParkedSeen)
                {
                    list.Add(FleetToggle(group, TextKeys.LayerFleetParked, () => f.showParked, on => f.showParked = on));
                }
                list.Add(FleetToggle(group, TextKeys.LayerFleetAllView, () => f.inAllView, on => f.inAllView = on));
                if (kind == FleetKind.Fire)
                {
                    // Another mod's trucks do not wait for the position check of the game's vehicles.
                    foreach (SettingsPanel.LayerToggle toggle in list.Where(x => x.Group == group))
                    {
                        toggle.Available = true;
                    }
                }
            }
            return list;
        }

        private SettingsPanel.LayerToggle FleetToggle(string group, string key, Func<bool> get, Action<bool> set)
        {
            SettingsPanel.LayerToggle toggle = Toggle(key, get, set);
            toggle.Group = group;
            toggle.Available = positionCheck.ShowMarkers;
            toggle.UnavailableTip = formatter.Get(TextKeys.LayerVehiclesOff);
            return toggle;
        }

        private SettingsPanel.LayerToggle Toggle(string key, Func<bool> get, Action<bool> set)
        {
            return new SettingsPanel.LayerToggle
            {
                Label = formatter.Get(key),
                IsOn = get,
                Set = on => { set(on); Changed(); },
            };
        }

        /// <summary>Restores every saved setting to its default: rings, language, icon place, filters, sort, markers.</summary>
        private void ResetAllSettings()
        {
            var fresh = new CityAdvisorSettings();
            settings.showMarkers = fresh.showMarkers;
            settings.showLabels = fresh.showLabels;
            settings.simpleMarkers = fresh.simpleMarkers;   // 2.0.0
            settings.markerScale = fresh.markerScale;
            settings.showRings = fresh.showRings;
            settings.ringOpacity = DefaultRingStrength;
            settings.textScale = DefaultTextScale;
            ServicePanel.TextScale = DefaultTextScale;
            settings.sortKey = fresh.sortKey;
            settings.filterKey = fresh.filterKey;
            settings.levelKey = fresh.levelKey;
            settings.subTypes = new List<int>();
            settings.transitLayers = new List<TransitLayerSettings>();
            foreach (ITransitSource source in transitSources)
            {
                _ = TransitLayerSettings.For(settings.transitLayers, source.Mode);
            }
            settings.showNatureSources = fresh.showNatureSources;
            settings.showLowNature = fresh.showLowNature;
            settings.homeCard = fresh.homeCard;
            settings.newspaper = fresh.newspaper;   // 2.5.0
            settings.homeCardFolded = fresh.homeCardFolded;   // 1.9.0 A: the card opens again
            settings.homeCardStory = fresh.homeCardStory;     // 2.2.0
            homeCardNextRead = 0f;
            settings.fleetLayers = new List<FleetLayerSettings>();
            foreach (FleetKind kind in FleetKinds.All)
            {
                _ = FleetLayerSettings.For(settings.fleetLayers, kind);
            }
            highlightLine = -1;
            settings.language = null;
            settings.theme = SettingsStore.NewPlayerTheme;
            Palette.SetTheme((UiTheme)settings.theme);   // Rebuilds the open windows when it was light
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
            if (loadingNow)
            {
                return;   // The loading screen is up: nothing is placed
            }
            map.SimpleMarkers = settings.simpleMarkers;   // 2.0.0: cheap when unchanged
            map.Project(settings.showLabels, settings.markerScale, cam, panel.WindowRect);
            ReadFleets(cam);
            ReadOutside(cam);   // 1.8.0
            fleetClock.Restart();
            vehicleMarkers.Project(cam, panel.WindowRect, settings.markerScale);
            fleetClock.Stop();
            ProjectVehicleCard(cam);
            ProjectHomeCard();
            if (vehicleMarkers.ActiveCount > 0)
            {
                Count(ref drawMs, ref drawMaxMs, ref drawCount);
            }
            HoverMap(cam);
        }

        // ---- Vehicles (SPEC v8.4) ----

        /// <summary>The fleets the map shows now: the filter's fleets, nothing with the markers off (F6) or hidden.</summary>
        private IReadOnlyCollection<FleetKind> ShownFleets()
        {
            // A failed position check does not stop the reads: the check needs them to retry.
            if (!settings.showMarkers || MapSuppressed || focusOnly)
            {
                return Array.Empty<FleetKind>();
            }

            ViewFilter view = MarkersView();
            return FleetLayers.Shown(view.Categories, kind => FleetLayerSettings.For(settings.fleetLayers, kind));
        }

        // Reused by every request: no new set or list per read (P-03).
        private readonly HashSet<int> fleetLots = new();
        private readonly List<int> busLineIds = new();

        /// <summary>
        /// Up to 4 times per second the vehicles of the buildings of the shown fleets, and of the selected building (its fleet row), are
        /// read in two steps (R-05): this method asks for the slots of those buildings; at the next SGModAPI.TrafficUpdated, the only moment
        /// the traffic jobs do not write the agents, the fleet reader copies just those agents; then this method builds the vehicles from
        /// the copy. The first time vehicles are on the road, their places are checked against the roads; if they are off the roads, the
        /// markers hide until a retry passes.
        /// </summary>
        private void ReadFleets(Camera cam)
        {
            if (!cityReady || !contract.Fleet)
            {
                return;
            }

            if (fleetReader.HasCopy)
            {
                BuildVehicles(cam);
                return;
            }

            if (fleetReader.IsRequested || Time.unscaledTime - lastVehicles < VehicleSeconds)
            {
                return;   // The copy comes at the next TrafficUpdated, or it is not time yet
            }

            lastVehicles = Time.unscaledTime;
            IReadOnlyCollection<FleetKind> shown = ShownFleets();
            IReadOnlyCollection<Category> categories = FleetLayers.CategoriesOf(shown);
            ViewFilter view = MarkersView();
            fleetLots.Clear();
            IReadOnlyList<BuildingReport> buildings = report.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingReport b = buildings[i];
                if (b.Snapshot.IsBuilt && categories.Contains(b.Snapshot.Category) && (view.Categories.Count == 0 || view.PassesBuilding(b)))
                {
                    _ = fleetLots.Add(b.Snapshot.LotIndex);
                }
            }
            if (selectedLot >= 0)
            {
                _ = fleetLots.Add(selectedLot);
            }
            if (follow.HasVehicle && !follow.Last.IsOutside)
            {
                _ = fleetLots.Add(follow.OwnerLot);   // The chosen vehicle is read while its card is open (1.8.0: not another mod's)
            }
            if (fleetLots.Count == 0)
            {
                gameVehicles = new List<VehicleSnapshot>();
                fleetSummary = FleetSummary.Empty;
                if (outsideVehicles.Count == 0)
                {
                    vehicles = new List<VehicleSnapshot>();
                    vehicleMarkers.Clear();   // 1.8.0: with other mods' trucks on the map, the next read draws them
                }
                return;
            }

            try
            {
                fleetReader.Request(fleetLots);
            }
            catch (Exception e)
            {
                OnFleetReadError(e);
            }
        }

        /// <summary>The copy of the agents is ready (made at TrafficUpdated): the game's vehicles, then the checks and the markers of this frame.</summary>
        private void BuildVehicles(Camera cam)
        {
            fleetReader.MarkBuilt();
            try
            {
                fleetClock.Restart();
                busLineIds.Clear();
                busLineIds.AddRange(linesById.Keys);
                gameVehicles = fleetReader.Build(busLineIds);
                fleetClock.Stop();
                Count(ref readMs, ref readMaxMs, ref readCount);
                LogBuses();
                CheckPositions();
            }
            catch (Exception e)
            {
                OnFleetReadError(e);
                return;   // As before 1.8.0: one failed read does not end a follow
            }
            ShowVehicles(cam);
        }

        /// <summary>
        /// 1.8.0: the vehicles on the map: the game's and the other mods' (<see cref="outsideVehicles"/>). Also the follow, the card,
        /// the summary, the fleet row of the detail and the markers. Called after every read of either kind.
        /// </summary>
        private void ShowVehicles(Camera cam)
        {
            vehicles.Clear();
            vehicles.AddRange(gameVehicles);
            vehicles.AddRange(outsideVehicles);
            IReadOnlyCollection<FleetKind> shown = ShownFleets();
            try
            {
                fleetSummary = FleetSummary.Of(gameVehicles);   // the game's counts, as before 1.8.0
                follow.Update(vehicles, StationHasTrucks);
                RefreshCard();

                int highlight = vehicleMarkers.HighlightLot;
                Func<FleetKind, FleetLayerSettings> settingsOf = kind => FleetLayerSettings.For(settings.fleetLayers, kind);
                // The game's vehicles follow the position check; another mod's vehicles always show with their fleet on.
                IEnumerable<VehicleSnapshot> drawn = vehicles.Where(v => (v.IsOutside || positionCheck.ShowMarkers)
                    && (FleetLayers.Draws(v, shown, settingsOf) || follow.Is(v) || (v.OwnerLot == highlight && v.OnRoad && settings.showMarkers && !MapSuppressed && !focusOnly)));
                Vector3 camAt = cam != null ? cam.transform.position : Vector3.zero;
                vehicleMarkers.Set(VehicleOrder.Pick(drawn, camAt.x, camAt.z), LookOf);
                LogFrameTime();
            }
            catch (Exception e)
            {
                OnFleetReadError(e);
            }

            // The detail shows the fleet row of the selected building: keep it current while it is open.
            // With the vehicle list (SPEC v8.8, 6): also when a vehicle changes state, line, or speed by 10 km/h.
            string row = selectedLot >= 0 ? ((IPanelHost)this).FleetRow(selectedLot) : null;
            if (row != null)
            {
                row += "#" + FleetList.Key(((IPanelHost)this).VehicleList(selectedLot));
            }
            if (row != shownFleetRow && Time.unscaledTime - lastFleetRefresh > 3f)
            {
                shownFleetRow = row;
                lastFleetRefresh = Time.unscaledTime;
                if (panel.IsOpen && panel.IsVisible)
                {
                    panel.Refresh();
                }
            }
        }

        /// <summary>
        /// 1.8.0: every VehicleSeconds, the fire trucks of another mod in the stations on the map (the built fire stations that pass the
        /// filter, the selected one, and the one of the followed truck). Does nothing while no mod publishes trucks.
        /// </summary>
        private void ReadOutside(Camera cam)
        {
            if (!cityReady || (!outsideFleet.Published && outsideVehicles.Count == 0))
            {
                return;
            }

            if (Time.unscaledTime - lastOutside < VehicleSeconds)
            {
                return;
            }

            lastOutside = Time.unscaledTime;
            // The stations of the map only with their fleet shown. The selected station and the followed truck are always read:
            // without them the panel would say "0 out" and the follow would end when the filter changes.
            bool shown = ShownFleets().Contains(FleetKind.Fire);
            ViewFilter view = MarkersView();
            fleetLots.Clear();
            IReadOnlyList<BuildingReport> buildings = report.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingReport b = buildings[i];
                if (b.Snapshot.IsBuilt && ServiceKinds.IsFire(b.Snapshot)
                    && (b.Snapshot.LotIndex == selectedLot || (shown && (view.Categories.Count == 0 || view.PassesBuilding(b)))))
                {
                    _ = fleetLots.Add(b.Snapshot.LotIndex);
                }
            }
            if (follow.HasVehicle && follow.Last.IsOutside)
            {
                _ = fleetLots.Add(follow.OwnerLot);
            }
            if (fleetLots.Count == 0 && outsideVehicles.Count == 0)
            {
                return;   // Nothing to read and nothing to take off the map
            }

            try
            {
                outsideVehicles = new List<VehicleSnapshot>(outsideFleet.Read(fleetLots, FleetKind.Fire));
            }
            catch (Exception e)
            {
                outsideVehicles = new List<VehicleSnapshot>();
                LogWarning("Outside vehicles not read: " + e.Message);
            }
            outsideParkedSeen |= outsideVehicles.Any(v => !v.OnRoad);
            ShowVehicles(cam);
        }

        /// <summary>
        /// 1.8.0: the lot is a built fire station now, and the other mod gives it trucks. Read from the game, not from the last report:
        /// a demolished station can still be in it.
        /// </summary>
        private bool StationHasTrucks(int lotIndex)
        {
            LotUnit lot = GameServices.LotAt(lotIndex);
            return lot?.data != null && lot.data.state != LotState.Vacant && lot.serviceType == ServiceType.Fire
                && (!outsideFleet.HasTotals || outsideFleet.TotalOf(lotIndex) > 0);
        }

        private void OnFleetReadError(Exception e)
        {
            vehicleMarkers.Clear();
            if (vehicleLog.Allow("vehicles", Time.unscaledTime, out int skipped))
            {
                LogError("Vehicles not read" + (skipped > 0 ? " (" + skipped + " more)" : string.Empty) + ": " + e.Message);
            }
            if (positionCheck.Fail(Time.unscaledTime))
            {
                Diag("Vehicle position check: FAILED after a read error, markers hidden. Retry in "
                    + VehiclePositionCheck.RetrySeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s.");
            }
        }

        private string busesLogged;
        private float busesLoggedAt = -100f;

        /// <summary>
        /// Player.log, at most every 30 s and only when it changed: up to 12 buses with their route, line and state
        /// ("Buses: 2812 route=5 line=5 Moving ..."). A bus with line=- drives no line (it goes back to its depot).
        /// </summary>
        private void LogBuses()
        {
            if (!settings.diagnostics)
            {
                return;
            }

            List<VehicleSnapshot> buses = gameVehicles.Where(v => v.Kind == FleetKind.Bus && v.OnRoad).Take(12).ToList();
            if (buses.Count == 0 || Time.unscaledTime - busesLoggedAt < 30f)
            {
                return;
            }

            string text = string.Join(" | ", buses.Select(v => v.AgentIndex + " route=" + v.PathIndex + " step=" + v.Step
                + " line=" + (v.LineIndex >= 0 ? v.LineIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-") + " " + v.State));
            string shape = string.Join(",", buses.Select(v => v.AgentIndex + ":" + v.LineIndex + ":" + v.State));
            if (shape == busesLogged)
            {
                return;
            }

            busesLogged = shape;
            busesLoggedAt = Time.unscaledTime;
            Diag("Buses (lines " + string.Join(",", linesById.Keys) + "): " + text);
        }

        private float lastFleetRefresh = -100f;
        private string shownFleetRow;   // The fleet row the detail shows now: the panel is drawn again only when it changes

        /// <summary>
        /// Are the vehicle places on the roads? The median distance beyond the nearest road edge of the valid vehicles
        /// on the road (at least 5; agents without a written place are left out). With fewer, nothing is decided and
        /// the markers stay. A failure hides the markers; the check runs again every 30 s and a pass shows them again.
        /// Each change goes to Player.log as "Vehicle position check: ...".
        /// </summary>
        private void CheckPositions()
        {
            if (!settings.diagnostics)
            {
                return;   // A developer self-check: it reads every road (SPEC audit M-05)
            }

            float now = Time.unscaledTime;
            if (!positionCheck.Due(now))
            {
                return;
            }

            int samples = VehiclePositionCheck.Samples(gameVehicles);
            if (!VehiclePositionCheck.Ready(samples))
            {
                _ = positionCheck.Take(null, now);   // Not decided: retried at the next read (or the next retry time)
                return;
            }

            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            List<RoadShape> roads = FleetReader.ReadRoads();
            float? median = VehiclePositionCheck.MedianOffRoad(gameVehicles, roads);
            clock.Stop();
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            string retry = " Retry in " + VehiclePositionCheck.RetrySeconds.ToString("0", inv) + " s.";
            if (roads.Count == 0)
            {
                if (positionCheck.Fail(now))
                {
                    Diag("Vehicle position check: FAILED, markers hidden. No road shapes were read (RoadManager.allRoads)." + retry);
                }
                return;
            }

            PositionCheckState before = positionCheck.State;
            if (!positionCheck.Take(median, now))
            {
                return;   // Same result as before (a failed retry): nothing new to log
            }

            bool passes = positionCheck.State == PositionCheckState.Passed;
            VehicleSnapshot first = gameVehicles.First(VehiclePositionCheck.Counts);
            float firstOff = VehiclePositionCheck.OffRoad(new MapPoint(first.X, first.Y, first.Z), roads);
            string result = passes
                ? (before == PositionCheckState.Failed ? "passed on retry, markers shown again" : "passed")
                : "FAILED, markers hidden (lanePosition is not on the roads)." + retry;
            Diag("Vehicle position check: " + result
                + " median=" + median.Value.ToString("0.0", inv) + " m beyond the road edge (limit "
                + VehiclePositionCheck.MaxMedianMeters.ToString("0", inv) + " m)"
                + " vehicles=" + gameVehicles.Count + " samples=" + samples + " skipped=" + fleetReader.Skipped + " roads=" + roads.Count
                + " time=" + clock.Elapsed.TotalMilliseconds.ToString("0.0", inv) + " ms"
                + " example: agent " + first.AgentIndex + " " + first.Kind + " lot " + first.OwnerLot
                + " at (" + first.X.ToString("0", inv) + ", " + first.Y.ToString("0", inv) + ", " + first.Z.ToString("0", inv) + ")"
                + " off=" + firstOff.ToString("0.0", inv) + " m " + fleetReader.Describe(first.AgentIndex));
            if (!passes)
            {
                vehicleMarkers.Clear();
            }
        }

        private void Count(ref double total, ref double max, ref int count)
        {
            double ms = fleetClock.Elapsed.TotalMilliseconds;
            total += ms;
            max = Math.Max(max, ms);
            count++;
        }

        /// <summary>Once, after 400 frames with vehicle markers: the time of the read and of the drawing.</summary>
        private void LogFrameTime()
        {
            if (!settings.diagnostics)
            {
                return;
            }

            if (frameTimeLogged || drawCount < 400 || readCount == 0)
            {
                return;
            }

            frameTimeLogged = true;
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            double readAvg = readMs / readCount, drawAvg = drawMs / drawCount;
            // A read happens at most 4 times per second: its share of one frame is about read / frames per read.
            Diag("Vehicle frame time: read avg=" + readAvg.ToString("0.000", inv) + " ms max=" + readMaxMs.ToString("0.000", inv)
                + " ms (" + readCount + " reads), draw avg=" + drawAvg.ToString("0.000", inv) + " ms max=" + drawMaxMs.ToString("0.000", inv)
                + " ms per frame (" + drawCount + " frames), read + draw=" + (readAvg + drawAvg).ToString("0.000", inv) + " ms"
                + (readAvg + drawAvg < 1.0 ? " (under 1 ms)" : " (OVER 1 ms)")
                + " markers=" + vehicleMarkers.ActiveCount + " vehicles=" + vehicles.Count);
        }

        /// <summary>Category colour with a white ring; a bus on a line has the ring in the line colour.</summary>
        private VehicleMarkers.Look LookOf(VehicleSnapshot v)
        {
            // 1.8.0: a fire truck of another mod: the fire icon on red, as the fire service has it.
            if (v.Kind == FleetKind.Fire)
            {
                return new VehicleMarkers.Look(Palette.FireRed, Color.white, GameServices.VehicleIcon(v.Kind));
            }
            Category category = FleetKinds.CategoryOf(v.Kind);
            Color ring = Color.white;
            if (v.Kind == FleetKind.Bus && v.LineIndex >= 0 && linesById.TryGetValue(v.LineIndex, out TransitLine line))
            {
                ring = new Color(line.R, line.G, line.B, 1f);
            }
            // 2.0.0: the ambulance has its own icon; the other vehicles, the icon of their category.
            return new VehicleMarkers.Look(Palette.ForCategory(category), ring, GameServices.VehicleIcon(v.Kind));
        }

        /// <summary>
        /// A vehicle icon: opens the vehicle card (type, owner, state, speed, "Follow"). Its building is not selected
        /// and the game's own panel does not open. A click on the vehicle of the open card closes the card.
        /// </summary>
        private void OnVehicleClicked(VehicleSnapshot v)
        {
            ClosePlan();   // Another icon: the proposal ring goes away
            bool other = !follow.Is(v);
            if (follow.Click(v))
            {
                if (other)
                {
                    card.ResetPlace();   // A new vehicle: the card opens beside it, without its route
                    routeShown = false;
                    ClearRoute();
                    ClearDestinationFocus();
                }
                RefreshCard();
            }
            else
            {
                ClearVehicle();
            }
        }

        /// <summary>The card button: the camera starts or stops following the vehicle.</summary>
        private void ToggleFollow()
        {
            follow.ToggleFollow();
            followRelease.Clear();
            lastVehicles = -100f;   // Read at once: the follow starts from the current place
            lastOutside = -100f;
            RefreshCard();
        }

        /// <summary>No vehicle chosen: the card closes and the camera stops following.</summary>
        private void ClearVehicle()
        {
            if (!follow.HasVehicle)
            {
                return;
            }

            follow.Clear();
            followRelease.Clear();
            card.Hide();
            routeShown = false;
            ClearRoute();
            ClearDestinationFocus();
        }

        /// <summary>Takes the ring "Destination" off the map.</summary>
        private void ClearDestinationFocus()
        {
            if (!destinationFocus.HasValue)
            {
                return;
            }

            destinationFocus = null;
            destinationFocusPath = -1;
            if (focusId == null)
            {
                map.ClearFocus();
            }
        }

        private void ClearRoute()
        {
            routeShownKey = null;
            routeFrom = null;
            layers.ClearRoute();
        }

        /// <summary>1.8.0: where a vehicle drives now: the game's route end, or another mod's destination lot. Null off the road.</summary>
        private static MapPoint? EndOf(VehicleSnapshot v)
        {
            if (!v.OnRoad)
            {
                return null;
            }

            if (v.IsOutside)
            {
                return v.Outside.Destination >= 0 ? FleetReader.LotCentre(v.Outside.Destination) : null;
            }

            return FleetReader.DestinationOf(v.PathIndex);
        }

        /// <summary>1.8.0: the route a vehicle's destination belongs to: the game's path index, or -1000 minus the destination lot.</summary>
        private static int RouteIdOf(VehicleSnapshot v)
        {
            return v.IsOutside ? -1000 - v.Outside.Destination : v.PathIndex;
        }

        /// <summary>
        /// "Go to destination": the camera goes to the end of the vehicle's route, and the ring "Destination" (the same
        /// double ring as "Affected home") marks the building there (SPEC v8.8, 2). Without a building found, the ring is
        /// on the end of the route. A follow stops first.
        /// </summary>
        private void GoToDestination()
        {
            if (!follow.HasVehicle)
            {
                return;
            }

            VehicleSnapshot v = follow.Last;
            MapPoint? end = EndOf(v);
            if (!end.HasValue)
            {
                return;
            }

            if (follow.Following)
            {
                follow.ToggleFollow();
            }
            UpdateDestination(v);
            MapPoint at = (destinationLot >= 0 ? FleetReader.LotCentre(destinationLot) : null) ?? end.Value;
            destinationFocus = new Vector3(at.X, at.Y + 8f, at.Z);
            destinationFocusPath = RouteIdOf(v);
            if (focusId == null)
            {
                ShowDestinationFocus();
            }
            GameServices.GoTo(at.X, at.Y, at.Z, panel.ScreenRect());
            RefreshCard();
        }

        private void ShowDestinationFocus()
        {
            if (!destinationFocus.HasValue || MapSuppressed || inspectorOpen)
            {
                return;
            }

            map.SetFocus(new List<(Vector3 At, Color Colour)> { (destinationFocus.Value, Palette.ChipWarning) },
                formatter.Get(TextKeys.CardDestination));
        }

        /// <summary>
        /// The lot at the end of the vehicle's route and its name: the building name when it is one of the city's
        /// service buildings, else the game's name of the lot type. Read again only when the route changes.
        /// </summary>
        private void UpdateDestination(VehicleSnapshot v)
        {
            if (v.IsOutside)
            {
                // 1.8.0: another mod's truck: its destination lot is given, the route is not read.
                string outKey = "out:" + v.Outside.Destination;
                if (outKey == destinationKey)
                {
                    return;
                }

                destinationKey = outKey;
                destinationLot = v.Outside.Destination;
                destinationName = destinationLot >= 0 ? NameOfLot(destinationLot) : null;
                return;
            }

            Vector2Int[][] paths = TrafficManager.allPaths;
            int length = paths != null && v.PathIndex >= 0 && v.PathIndex < paths.Length && paths[v.PathIndex] != null ? paths[v.PathIndex].Length : 0;
            string key = v.PathIndex + ":" + length;
            if (key == destinationKey)
            {
                return;
            }

            destinationKey = key;
            destinationLot = length > 0 ? FleetReader.DestinationLotOf(v.PathIndex) : -1;
            destinationName = null;
            if (destinationLot < 0)
            {
                return;
            }

            destinationName = NameOfLot(destinationLot);
        }

        /// <summary>The name of a lot: its building's name, else the game's name of the lot type.</summary>
        private string NameOfLot(int lot)
        {
            BuildingReport building = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == lot);
            if (building != null)
            {
                return texts.BuildingName(building);
            }

            string typeKey = FleetReader.LotTypeKey(lot);
            return !string.IsNullOrEmpty(typeKey) && new GameTextSource().TryGet(typeKey, out string type)
                ? type
                : formatter.Get(TextKeys.CardBuilding);
        }

        /// <summary>"Show route": draws or hides the route of the chosen vehicle.</summary>
        private void ToggleRoute()
        {
            routeShown = !routeShown;
            routeRetryAt = 0f;
            if (!routeShown)
            {
                ClearRoute();
            }
            RefreshCard();
        }

        /// <summary>
        /// The route of the chosen vehicle while "Show route" is on (SPEC v8.8.1): the part still ahead of it, from the
        /// vehicle along allPaths[route] from its current step, in the category colour. Drawn again when the route or the
        /// step changes, or when the vehicle has moved 15 m. Each new route goes to Player.log ("Route: ...") with its
        /// start, end, the gap to the vehicle and how well it starts in the vehicle's direction.
        /// </summary>
        private void ShowVehicleRoute(VehicleSnapshot v)
        {
            // 1.8.0: another mod's truck has no path index; at the fire its route is cleared.
            bool outside = v.IsOutside;
            if (!routeShown || (!outside && v.PathIndex < 0) || !v.OnRoad || v.State == VehicleState.OnScene || follow.IsGone)
            {
                if (routeShownKey != null)
                {
                    ClearRoute();
                }
                return;
            }

            MapPoint at = new(v.X, v.Y, v.Z);
            string key = outside ? v.AgentIndex + ":" + v.Outside.Destination : v.PathIndex + ":" + v.Step + ":" + v.Kind;
            bool moved = !routeFrom.HasValue || routeFrom.Value.GroundDistance(at) > RouteRedrawMeters;
            if ((key == routeShownKey && !moved) || Time.unscaledTime < routeRetryAt)
            {
                return;
            }

            List<MapPoint> points;
            string how;
            if (outside)
            {
                points = outsideFleet.RouteOf(v).ToList();
                how = "other mod";
            }
            else
            {
                points = FleetReader.RouteOf(v.PathIndex, v.Step, at, out how);
            }
            string routeId = v.AgentIndex + ":" + v.PathIndex;
            if (routeId != routeLoggedKey)
            {
                routeLoggedKey = routeId;
                Diag("Route: agent " + v.AgentIndex + " " + v.Kind + " " + how + RouteCheck(v, at, points));
            }
            if (points.Count < 2)
            {
                routeShownKey = null;
                routeFrom = null;
                routeRetryAt = Time.unscaledTime + 2f;   // Read again soon: the game may not have the route yet
                layers.ClearRoute();
                return;
            }

            routeShownKey = key;
            routeFrom = at;
            layers.ShowRoute(points, key + "@" + Mathf.RoundToInt(at.X) + "," + Mathf.RoundToInt(at.Z));
        }

        private const float RouteRedrawMeters = 15f;
        private MapPoint? routeFrom;   // Where the vehicle was when its route was drawn

        /// <summary>For Player.log: start, end, the gap from the vehicle to the route and its direction at the start.</summary>
        private static string RouteCheck(VehicleSnapshot v, MapPoint at, List<MapPoint> points)
        {
            if (points.Count < 2)
            {
                return string.Empty;
            }

            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            MapPoint start = points[1], end = points[points.Count - 1];
            float? align = RouteTrim.Alignment(at, v.HeadingDeg, points);
            string sense = !align.HasValue ? "unknown" : align.Value >= 0.5f ? "ahead" : align.Value > -0.5f ? "side" : "BEHIND";
            return " vehicle=(" + at.X.ToString("0", inv) + "," + at.Z.ToString("0", inv) + ")"
                + " start=(" + start.X.ToString("0", inv) + "," + start.Z.ToString("0", inv) + ")"
                + " end=(" + end.X.ToString("0", inv) + "," + end.Z.ToString("0", inv) + ")"
                + " gap=" + at.GroundDistance(start).ToString("0.0", inv) + " m"
                + " left=" + RouteTrim.Length(points).ToString("0", inv) + " m"
                + " heading=" + v.HeadingDeg.ToString("0", inv) + " dir=" + (align.HasValue ? align.Value.ToString("0.00", inv) : "-") + " (" + sense + ")";
        }

        /// <summary>The card from the last read of the chosen vehicle: game data only (SPEC v8.5, 1).</summary>
        private void RefreshCard()
        {
            if (!follow.HasVehicle || fleetTexts == null)
            {
                return;
            }

            VehicleSnapshot v = follow.Last;
            BuildingReport owner = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == v.OwnerLot);
            TransitLine line = v.LineIndex >= 0 && linesById.TryGetValue(v.LineIndex, out TransitLine l) ? l : null;
            bool gone = follow.IsGone;
            // A parked vehicle keeps an old path index: it has no destination now.
            MapPoint? end = gone ? null : EndOf(v);
            float? distance = end.HasValue ? new MapPoint(v.X, v.Y, v.Z).GroundDistance(end.Value) : (float?)null;
            bool onLine = v.Kind == FleetKind.Bus && line != null;
            if (end.HasValue && !onLine)
            {
                UpdateDestination(v);
            }
            if (destinationFocus.HasValue && (!end.HasValue || RouteIdOf(v) != destinationFocusPath))
            {
                ClearDestinationFocus();   // The vehicle has another route now: the old ring would point to the wrong place
            }
            VehicleCardInput input = new()
            {
                Vehicle = v,
                Ended = follow.Ended,
                OwnerName = owner != null ? texts.BuildingName(owner) : string.Empty,
                LineNumber = line?.Number ?? 0,
                LineStats = line?.Stats,
                WarmingUp = report?.Overview?.WarmingUp == true,
                Money = GameServices.Money,
                DestinationMeters = distance,
                DestinationName = end.HasValue && !onLine ? destinationName : null,
                TrashPiles = v.Kind == FleetKind.Garbage ? ReadTrashPiles() : null,
                WasteLoad = v.Kind == FleetKind.Garbage && MainInterface._ != null ? MainInterface._.wasteLoad : (float?)null,
                OnDutyText = new GameTextSource().TryGet("agent_on_duty", out string duty) ? duty : null,
            };
            VehicleCardModel model = VehicleCardModel.Of(input, fleetTexts, formatter);
            Color? lineColour = line != null ? new Color(line.R, line.G, line.B, 1f) : (Color?)null;
            Sprite cardIcon = GameServices.VehicleIcon(v.Kind);
            card.Set(model, cardIcon, lineColour, fleetTexts.CardNote(follow.Ended),
                fleetTexts.FollowButton(follow.Following), follow.CanFollow, follow.Following,
                formatter.Get(TextKeys.CardGoDestination), formatter.Get(routeShown ? TextKeys.CardHideRoute : TextKeys.CardShowRoute), routeShown);
            ShowVehicleRoute(v);
        }

        private static int? ReadTrashPiles()
        {
            try
            {
                return PowerWaterWaste.trashPileCount;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private const float CardWindowsEvery = 0.25f;
        private IReadOnlyList<Box> cardWindows = Array.Empty<Box>();
        private float nextCardWindows;

        /// <summary>1.8.1: the open windows in canvas units, read four times per second while the vehicle card is open.</summary>
        private IReadOnlyList<Box> CardWindows()
        {
            if (Time.unscaledTime >= nextCardWindows)
            {
                nextCardWindows = Time.unscaledTime + CardWindowsEvery;
                cardWindows = GameBusy.OpenWindowRects().Select(map.ScreenToCanvas)
                    .Select(r => new Box(r.xMin, r.yMin, r.xMax, r.yMax)).ToList();
            }
            return cardWindows;
        }

        /// <summary>
        /// Every frame: the card stands above the chosen vehicle, and while it is followed the camera keeps the
        /// vehicle in the free map area (beside the panel). A gone vehicle leaves the card where it was.
        /// </summary>
        private void ProjectVehicleCard(Camera cam)
        {
            if (!follow.HasVehicle || MapSuppressed)
            {
                card.Hide();
                return;
            }

            Vector3? world = null;
            if (vehicleMarkers.TryWorldOf(follow.AgentIndex, out Vector3 at))
            {
                world = at;
            }
            else if (!follow.IsGone)
            {
                VehicleSnapshot last = follow.Last;
                world = new Vector3(last.X, last.Y + VehicleMarkers.Lift, last.Z);
            }

            card.Project(map, cam, world, CardWindows());
            if (follow.Following && world.HasValue)
            {
                // 1.8.0: a click on another button stops the follow after the wait, when the camera was moved far by others.
                Vector3? ground = GameServices.GroundAtCentre(world.Value.y - VehicleMarkers.Lift);   // The height of the camera target below
                if (ground.HasValue)
                {
                    // The button is looked for at the press. A press and release in one frame: its code has run and it may be
                    // hidden, so any click outside City Advisor starts the wait. Without a far camera move the follow goes on.
                    Vector2 mouse = Input.mousePosition;
                    bool own = panel.ContainsScreenPoint(mouse) || card.ContainsScreenPoint(mouse);
                    bool held = Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0);
                    bool pressed = Input.GetMouseButtonDown(0) && !own && (!held || GameServices.OverForeignButton(mouse, null));
                    followRelease.Frame(Time.unscaledTime, pressed, held, ground.Value.x, ground.Value.z);
                }

                if (ground.HasValue && followRelease.ShouldStop(Time.unscaledTime, ground.Value.x, ground.Value.z))
                {
                    ToggleFollow();   // Stops the follow: another code moved the camera
                    return;
                }

                if (!followRelease.HoldsCamera)
                {
                    Vector3 target = GameServices.GoTo(world.Value.x, world.Value.y - VehicleMarkers.Lift, world.Value.z, panel.ScreenRect());
                    followRelease.Aimed(target.x, target.z);
                }
            }
        }

        // ---- The wealth card of a home (P1) ----

        private readonly HomeCard homeCard = new();
        // 1.6.0 §4.9.6: three self-checks of the lot list, each with its own count of contradictions in a row (3 hide the list).
        private int lotQueueContradictions;
        private int lotRuleContradictions;
        private int lotBrakeContradictions;   // 1.7.0 C3: the self-check of the productivity brake of a business
        private int lotWorkContradictions;
        private LotCheckResult lotPrevList;   // The list of the lot read last
        private int lotPrevLot = -1;
        // 1.7.2: a lot that another mod keeps out of the game's queue. The passes in a row it was missing from the queue (CheckLotQueue).
        private int lotHeldLot = -1;
        private int lotHeldPasses;
        private LotState lotPrevState;
        private EstateType lotPrevEstate;
        private bool lotListFailed;           // The failure is logged once per city

        private int homeCardLot = -1;         // The home of the game's info panel
        private int homeCardClosedLot = -1;   // The player closed the card of this home: it comes back with another home
        private int homeCardForcedLot = -1;   // "Go" from a list: the card is shown with the option off too
        private float homeCardForcedAt;
        private bool homeCardFoldable;        // 1.9.0 A: the folded home has a card (read once a second, no lot list)
        private Sprite modIcon;               // 1.9.0 A: the mod's icon, for the folded button
        private float homeCardNextRead;
        private bool homeCardRectLogged;
        private readonly StoryCursor storyCursor = new();   // 2.2.0: the household the story shows, moved by the arrows
        private readonly HomeNowReader homeNow = new();     // 2.2.0: the "Now" line, copied at TrafficUpdated
        private readonly HomeCardHold homeHold = new();     // 2.2.0: the card stays on its home after "See workplace" or "See school"
        private bool homeCardForcedStory;                    // 2.2.0: the view of a home opened with "Go": it starts in Wealth
        private int homeStoryCount;                          // 2.2.0: households in the list of the shown home, for the arrows
        private const float HomeCardSeconds = 1f;

        /// <summary>Every frame: the card stands beside the game's info panel while it shows a home. One home is read per second.</summary>
        private void ProjectHomeCard()
        {
            bool inspector = GameBusy.InspectorOpen();
            bool wasHeld = homeHold.Active;
            int held = homeHold.Resolve(inspector ? GameServices.CensusLotIndex() : -1, Time.frameCount);   // 2.2.0 C1: the held home
            int lot = MapSuppressed ? -1 : held;
            if (wasHeld && !homeHold.Active)
            {
                homeCard.ResetPlace();   // The next card opens beside the game's panel again, not over it
                storyCursor.Reset();     // 2.2.0 C2
            }
            if (lot < 0)
            {
                NoteHomeCard(-1, !inspector ? "the game's info panel is closed" : MapSuppressed ? "hidden with the map" : "no lot in the game's info panel");
                homeCard.Hide();
                homeCard.ResetPlace();
                storyCursor.Reset();     // 2.2.0 C2: the next opening starts on the household of the game's list
                ForgetLotList();
                homeCardLot = homeCardClosedLot = -1;
                if (Time.unscaledTime - homeCardForcedAt > HomeCardSeconds)
                {
                    homeCardForcedLot = -1;   // Not at once: the game's panel may need a frame to open
                }
                return;
            }

            if (lot != homeCardLot)
            {
                homeCardLot = lot;
                homeCardNextRead = 0f;
            }
            if (lot != homeCardClosedLot)
            {
                homeCardClosedLot = -1;
            }
            if (homeNow.TakeChange())
            {
                homeCardNextRead = 0f;   // 2.2.0: the "Now" line changed at the last TrafficUpdated: the card reads it at once
            }
            // 1.9.0 A: hidden (this home, or the option off), folded to its button, or open. "Go" from a list is open, even folded.
            HomeCardState state = HomeCardDecision.Decide(true, lot == homeCardClosedLot, lot == homeCardForcedLot, settings.homeCard, settings.homeCardFolded);
            if (state == HomeCardState.Hidden)
            {
                homeCard.Hide();
                NoteHomeCard(lot, lot == homeCardClosedLot ? "closed by the player" : "off in the settings");
                homeCardNextRead = 0f;
                ForgetLotList();
                return;
            }

            if (state == HomeCardState.Folded)
            {
                // Folded: the card is not read and no list is read; only whether the home has a card, once a second.
                ForgetLotList();
                if (Time.unscaledTime >= homeCardNextRead)
                {
                    homeCardNextRead = Time.unscaledTime + HomeCardSeconds;
                    homeCardFoldable = HomeWealthReader.ReadOne(lot) != null;
                    NoteHomeCard(lot, homeCardFoldable ? "folded" : "no data for this lot");
                }
                if (!homeCardFoldable)
                {
                    homeCard.Hide();   // Nothing to show: no button
                    return;
                }
                homeCard.SetFolded(modIcon, formatter.Get(WealthKeys.HomeUnfold));
            }
            else if (Time.unscaledTime >= homeCardNextRead)
            {
                homeCardNextRead = Time.unscaledTime + HomeCardSeconds;
                FillHomeCard(lot);
                NoteHomeCard(lot, homeCard.IsShown ? "shown" : "no data for this lot");
            }
            if (!homeCard.IsShown)
            {
                return;
            }

            Rect? census = GameServices.CensusScreenRect();
            if (!homeCardRectLogged && settings.diagnostics)
            {
                homeCardRectLogged = true;
                Diag("Home card: census rect " + (census.HasValue ? census.Value.ToString() : "null"));
            }
            if (homeHold.Active)
            {
                homeCard.KeepPlace();   // 2.2.0 C1: the game's panel is closed; the card keeps the place the player gave it
            }
            homeCard.Place(map, census, panel.ScreenRect());   // 1.7.0 A6: never over the game's panel
        }

        private string homeCardNote;

        /// <summary>Diagnostics only, one line per change: what the home card does with the lot of the game's info panel, and why it is not shown.</summary>
        private void NoteHomeCard(int lot, string state)
        {
            if (!settings.diagnostics)
            {
                return;
            }
            string note = (lot >= 0 ? "lot " + lot + ", " : string.Empty) + state;
            if (note != homeCardNote)
            {
                homeCardNote = note;
                Diag("Home card: " + note);
            }
        }

        /// <summary>No lot is read now: its last list gets old, and a check against it would find false contradictions.</summary>
        private void ForgetLotList()
        {
            lotPrevList = null;
            lotPrevLot = -1;
            lotHeldPasses = 0;
        }

        private void FillHomeCard(int lot)
        {
            CityAdvisor.src.Core.Outcomes.HomeWealthInput h = HomeWealthReader.ReadOne(lot);
            if (h == null)
            {
                if (homeHold.Active)
                {
                    homeHold.Release();   // 2.2.0 C1: the held home is gone or is not a home: the card closes, the list of another lot is not shown
                    homeCard.Hide();
                    return;
                }
                ShowLotCard(lot);   // Not a home with residents: an empty lot shows its list, anything else hides the card
                return;
            }

            CityAdvisor.src.Core.City.CityOverview overview = report.Overview;
            float? demand = overview?.Demand?.Of(WealthText.TaxOf(h.Class))?.Demand;
            CityAdvisor.src.Core.Outcomes.HomeRiskLine risk = demand.HasValue && !overview.WarmingUp
                ? CityAdvisor.src.Core.Outcomes.HomeRisk.Of(h, demand.Value)
                : null;
            if (risk != null && risk.Cause == CityAdvisor.src.Core.Outcomes.RiskCause.LowLandValue && overview.Settling)
            {
                risk = null;   // Just after a load the land value is not real yet
            }
            bool seeClass = ((IPanelHost)this).Classes?.Any(c => c.Class == h.Class) ?? false;
            CityAdvisor.src.Core.Outcomes.HomeCardModel model = CityAdvisor.src.Core.Outcomes.HomeCardBuilder.Build(h, risk, contract.Wealth, formatter, formatter.Culture, contract.WealthMods);
            CityAdvisor.src.Core.Outcomes.HomeStoryView story = ReadStory(lot, contract.Wealth ? h : null);
            bool storyOpen = story != null && story.Open;
            if (storyOpen)
            {
                ForgetLotList();   // 2.2.0: the list is not on the card in the Story view: its self-checks need two reads in a row
            }
            LotListView list = storyOpen ? null : WithEvent(lot, ReadLotList(lot));
            homeCard.Set(model with { LotList = list }, formatter, seeClass, story);
        }

        /// <summary>1.8.0: the lot's event from another mod (burning, damaged, held empty) put into its list. Null: nothing to show.</summary>
        private LotListView WithEvent(int lot, LotListView list)
        {
            return LotEventText.Into(list, lotEvents.Of(lot), formatter);
        }

        /// <summary>An empty lot: the card has no wealth, only the list "why nothing is built here". Hidden when the lot has no list.</summary>
        private void ShowLotCard(int lot)
        {
            LotListView list = WithEvent(lot, ReadLotList(lot));
            if (list == null)
            {
                homeCard.Hide();
                return;
            }
            homeCard.Set(new CityAdvisor.src.Core.Outcomes.HomeCardModel { Key = "lot" + lot, Title = list.Title, LotList = list, Wealthless = true }, formatter, false);
        }

        /// <summary>
        /// The list of the lot (1.6.0 §4.9.7): read here, on the main thread, for the lot the card shows. Also runs the rule and the work
        /// checks of 4.9.6. Null: no list, the list is off, or the read failed (logged once per city).
        /// </summary>
        private LotListView ReadLotList(int lot)
        {
            LotUnit[] lots = LotManager.lots;
            if (!contract.LotCheck || lots == null || lot < 0 || lot >= lots.Length || lots[lot] == null || lots[lot].data == null)
            {
                return null;
            }

            LotUnit lu = lots[lot];
            System.Diagnostics.Stopwatch clock = settings.diagnostics ? System.Diagnostics.Stopwatch.StartNew() : null;
            LotListView view;
            try
            {
                LotCheckResult result = LotCheckReader.Read(lu, out bool? ruleAgrees, contract.Growth);

                // Rule check: the count of the list against the game's CanLotUpgradeTo.
                lotRuleContradictions = LotCheckGuard.Next(lotRuleContradictions, ruleAgrees);
                if (LotCheckGuard.Hidden(lotRuleContradictions))
                {
                    HideLotList("rules", result, ref lotRuleContradictions);
                    return null;
                }

                // Work check: the lot went into a work between two reads (one second apart).
                LotState now = lu.data.state;
                bool wasFree = lotPrevState == LotState.Vacant || lotPrevState == LotState.Built;
                bool started = now == LotState.Constructing || now == LotState.Upgrading;
                if (lotPrevLot == lot && wasFree && started)
                {
                    bool? agrees = LotCheckGuard.WorkAgrees(lotPrevList, lu.estate.ToString(),
                        now == LotState.Upgrading && lu.estate > lotPrevEstate);   // The same state is used for a building that only grows (all.cs:10925)
                    lotWorkContradictions = LotCheckGuard.Next(lotWorkContradictions, agrees);
                    if (LotCheckGuard.Hidden(lotWorkContradictions))
                    {
                        HideLotList("work", lotPrevList, ref lotWorkContradictions);
                        return null;
                    }
                }
                lotPrevLot = lot;
                lotPrevList = result;
                lotPrevState = now;
                lotPrevEstate = lu.estate;

                // 1.7.2: the passes this lot was missing from the game's queue, and the mods that keep it out (none named: the unnamed text).
                int missed = lot == lotHeldLot ? lotHeldPasses : 0;
                view = LotCheckText.Build(result, formatter, missed,
                    CityAdvisor.src.Core.Robustness.PatchReport.NamesOn(contract.Patches, "Economy.DevelopLot"));
                if (view != null && result.Growth && contract.Growth)
                {
                    // 1.7.0 C3: the productivity block. The self-check hides its brake after 3 disagreements in a row.
                    CityAdvisor.src.Core.Outcomes.BusinessFacts facts = BusinessReader.Read(lu);
                    if (facts != null)
                    {
                        // With no workers or no jobs the game does not update the workforce: that reading does not count.
                        bool? agrees = facts.Workers >= 1 && facts.Jobs >= 1
                            ? CityAdvisor.src.Core.Outcomes.BusinessProductivity.SelfCheckAgrees(facts) : (bool?)null;
                        lotBrakeContradictions = LotCheckGuard.Next(lotBrakeContradictions, agrees);
                        view.Productivity = CityAdvisor.src.Core.Outcomes.BusinessTexts.Block(facts, formatter, !LotCheckGuard.Hidden(lotBrakeContradictions));
                    }
                }
            }
            catch (Exception e)
            {
                ForgetLotList();
                if (!lotListFailed)
                {
                    lotListFailed = true;
                    LogWarning("Lot list: " + e.GetType().Name + ": " + e.Message);
                }
                return null;
            }

            if (clock != null)
            {
                clock.Stop();
                Diag("Lot list: " + clock.Elapsed.TotalMilliseconds.ToString("0.00") + " ms (limit 2 ms)");
            }
            return view;
        }

        /// <summary>
        /// Three contradictions in a row hide the list. A list of a business hides the growth lists only: the lists of the homes and of
        /// the empty lots stay (1.7.0 C5). The count starts again for the lists that stay.
        /// </summary>
        private void HideLotList(string check, LotCheckResult list, ref int contradictions)
        {
            if (list != null && list.Growth)
            {
                contradictions = 0;
                ForgetLotList();
                TurnOff("growth list (" + check + ")", c => c with { Growth = false });
                return;
            }
            TurnOff("lot check (" + check + ")", c => c with { LotCheck = false });
        }

        /// <summary>
        /// The queue check (4.9.6): after a pass, the game's queue against the last list of the lot, when the lot is vacant or built.
        /// Runs in the pass-completed event, which the game raises on the main thread.
        /// </summary>
        private void CheckLotQueue()
        {
            LotUnit[] lots = LotManager.lots;
            if (!contract.LotCheck || lotPrevList == null || lots == null || lotPrevLot < 0 || lotPrevLot >= lots.Length || lots[lotPrevLot]?.data == null)
            {
                return;
            }

            LotUnit lu = lots[lotPrevLot];
            if (lu.data.state != LotState.Vacant && lu.data.state != LotState.Built)
            {
                return;
            }
            if (lotPrevList.Growth && (!contract.Growth || lu.data.productivity < 0f))
            {
                return;   // The game does not queue a business with a productivity below 0, and the list has no line for it
            }
            try
            {
                // 1.7.2: another mod may keep the lot out of the queue for a time. The passes in a row it is missing are counted here,
                // and reset when the lot changes or the lot enters the queue.
                bool inQueue = LotCheckReader.InQueue(lu);
                bool otherModBuilds = CityAdvisor.src.Core.Robustness.PatchReport.ModsOn(contract.Patches, "Economy.DevelopLot");
                if (lotHeldLot != lotPrevLot)
                {
                    lotHeldLot = lotPrevLot;
                    lotHeldPasses = 0;
                }
                lotHeldPasses = inQueue || !otherModBuilds ? 0 : lotHeldPasses + 1;

                bool? agrees = LotCheckGuard.QueueAgrees(lotPrevList, inQueue, otherModBuilds);
                lotQueueContradictions = LotCheckGuard.Next(lotQueueContradictions, agrees);
                if (LotCheckGuard.Hidden(lotQueueContradictions))
                {
                    HideLotList("queue", lotPrevList, ref lotQueueContradictions);
                }
            }
            catch (Exception e)
            {
                if (!lotListFailed)
                {
                    lotListFailed = true;
                    LogWarning("Lot queue check: " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        /// <summary>1.9.0 A: the "–" of the card. The card folds to its button and the choice is saved until the player opens it.</summary>
        private void FoldHomeCard()
        {
            if (homeHold.Active)
            {
                homeHold.Release();   // 2.2.0 C1: with no panel beside it, "–" only closes the card; the fold is not saved
                homeCardNextRead = 0f;
                return;
            }
            settings.homeCardFolded = true;
            homeCardForcedLot = -1;   // A "Go" home ends with the first fold
            homeCardNextRead = 0f;
            SaveSettings();
        }

        /// <summary>1.9.0 A: the folded button. The card opens again and the choice is saved.</summary>
        private void UnfoldHomeCard()
        {
            settings.homeCardFolded = false;
            homeCardNextRead = 0f;
            SaveSettings();
        }

        /// <summary>1.9.0 A: "See its class" of the card: the card of this home steps aside. It comes back with another home.</summary>
        private void HideHomeCard()
        {
            homeHold.Release();   // 2.2.0 C1
            homeCardClosedLot = homeCardLot;
            homeCard.Hide();
        }

        /// <summary>
        /// 2.2.0: the story of the chosen household. Null: the part is off or the game gives no data, so the card has no tabs.
        /// Reads only; the "Now" line is requested here and copied at the next TrafficUpdated.
        /// </summary>
        private CityAdvisor.src.Core.Outcomes.HomeStoryView ReadStory(int lot, CityAdvisor.src.Core.Outcomes.HomeWealthInput wealth)
        {
            if (!contract.Story)
            {
                return null;
            }

            System.Diagnostics.Stopwatch clock = settings.diagnostics ? System.Diagnostics.Stopwatch.StartNew() : null;
            storyCursor.Follow(lot, CityAdvisor.src.Game.HomeStoryReader.SelectedInGame());
            CityAdvisor.src.Core.Outcomes.HomeStoryInput input = CityAdvisor.src.Game.HomeStoryReader.Read(lot, storyCursor.Position);
            if (input == null)
            {
                return null;
            }
            if (input.Trip == CityAdvisor.src.Core.Outcomes.StoryTrip.Bus)
            {
                // The game keeps a ferry or cable car trip as a bus trip; the other mod tells which one it was (2.5.1)
                CityAdvisor.src.Core.Outcomes.StoryTrip? own = outsideTransit.TripOf(input.WorkPath, ferries);
                if (own is CityAdvisor.src.Core.Outcomes.StoryTrip kind)
                {
                    input = input with { Trip = kind };
                }
            }
            storyCursor.Settle(input.Position);
            homeStoryCount = input.Count;

            CityAdvisor.src.Core.Outcomes.HomeStoryModel story = CityAdvisor.src.Core.Outcomes.HomeStoryBuilder.Build(input, wealth, formatter);
            if (story == null)
            {
                return null;
            }

            bool open = CityAdvisor.src.Core.Outcomes.HomeStoryView.Opens(settings.homeCardStory, lot == homeCardForcedLot, homeCardForcedStory);
            string now = null;
            if (open)
            {
                homeNow.Request(lot, input.HouseholdIndex, input.AgentIndex);
                string key = homeNow.KeyOf(lot, input.HouseholdIndex);
                now = key == null ? null : GameServices.GameText(key);
            }
            if (clock != null)
            {
                clock.Stop();
                Diag("Home story: " + clock.Elapsed.TotalMilliseconds.ToString("0.00") + " ms (limit 2 ms)");
            }
            return new CityAdvisor.src.Core.Outcomes.HomeStoryView(story, open, now);
        }

        /// <summary>2.2.0: the tab of the card. The choice is saved; on a home opened with "Go" it is kept for that home only.</summary>
        private void ShowHomeStory(bool open)
        {
            if (homeCardLot == homeCardForcedLot)
            {
                homeCardForcedStory = open;
            }
            settings.homeCardStory = open;
            SaveSettings();
            homeCardNextRead = 0f;   // The card redraws at the next frame
        }

        /// <summary>2.2.0: an arrow of the story: the previous or the next household of the building.</summary>
        private void StepHousehold(int delta)
        {
            storyCursor.Move(delta, homeStoryCount);
            homeCardNextRead = 0f;
        }

        /// <summary>2.2.0: "See workplace" and "See school": only the camera moves. The game's panel and the card stay on the home.</summary>
        private void GoToStoryLot(int lotIndex)
        {
            MapPoint? at = FleetReader.LotCentre(lotIndex);
            if (at == null)
            {
                return;
            }
            homeHold.Start(homeCardLot, Time.frameCount);   // 2.2.0 C1: the game closes its panel when the home goes behind the camera
            ClearVehicle();   // A followed vehicle would take the camera back
            GameServices.GoTo(at.Value.X, at.Value.Y, at.Value.Z, panel.ScreenRect());
        }

        IReadOnlyList<CityAdvisor.src.Core.City.ClassLine> IPanelHost.Classes => contract.Classes ? report?.Classes : null;

        void IPanelHost.OpenHome(int lotIndex)
        {
            CityAdvisor.src.Core.Outcomes.HomeWealthInput h = HomeWealthReader.ReadOne(lotIndex);
            if (h == null)
            {
                return;   // The home is gone since the last scan
            }

            ClosePlan();
            ClearVehicle();
            GameServices.GoTo(h.X, h.Y, h.Z, panel.ScreenRect());
            GameServices.OpenInspector(lotIndex);
            homeHold.Release();   // 2.2.0 C1
            homeCardForcedLot = lotIndex;
            homeCardForcedStory = false;   // 2.2.0: "Go" opens the Wealth view, whatever the saved choice
            homeCardForcedAt = Time.unscaledTime;
            homeCardClosedLot = -1;
            homeCardNextRead = 0f;
            panel.SetVisible(false);   // Our panel steps aside, as with a click on a marker
        }

        /// <summary>"See its class" of the home card: the panel in City mode, with the outlook of the class open.</summary>
        private void OpenCityClass(CityAdvisor.src.Core.Outcomes.HomeClass homeClass)
        {
            if (!cityReady)
            {
                return;
            }
            if (!panel.IsOpen)
            {
                panel.Open(this, formatter.Get(TextKeys.PanelTitle));
            }
            panel.SetVisible(true);
            panel.OpenCityClass(homeClass);
        }

        /// <summary>"Garbage truck · Landfill #1 · moving 32 km/h".</summary>
        private string VehicleTooltip(VehicleSnapshot v)
        {
            BuildingReport owner = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == v.OwnerLot);
            int number = v.LineIndex >= 0 && linesById.TryGetValue(v.LineIndex, out TransitLine line) ? line.Number : 0;
            return fleetTexts.Tooltip(v, owner != null ? texts.BuildingName(owner) : string.Empty, number);
        }

        string IPanelHost.FleetRow(int lotIndex)
        {
            BuildingReport b = report.Buildings.FirstOrDefault(r => r.Snapshot.LotIndex == lotIndex);
            if (b != null && ServiceKinds.IsFire(b.Snapshot))
            {
                // 1.8.0: a fire station: the trucks of another mod, total and out. No staff, no game count.
                int total = outsideFleet.TotalOf(lotIndex);
                int onRoad = outsideVehicles.Count(v => v.OwnerLot == lotIndex && v.OnRoad);
                if (!outsideFleet.Published || (total == 0 && onRoad == 0))
                {
                    return null;
                }

                return fleetTexts.OutsideRow(total, onRoad, outsideFleet.HasTotals);
            }

            FleetCount? count = fleetSummary.OfLot(lotIndex);
            VehicleSnapshot sample = vehicles.FirstOrDefault(v => v.OwnerLot == lotIndex && v.Exists);
            if (b == null || !count.HasValue || count.Value.Total == 0 || !sample.Exists)
            {
                return null;
            }

            string row = fleetTexts.Row(sample.Kind, count.Value);
            if (b.Snapshot.IsFleet && FleetSummary.Differs(b.Snapshot.FleetInUse, count.Value))
            {
                row += fleetTexts.GameInUse(b.Snapshot.FleetInUse);
            }

            // SPEC v8.5: the vehicles the staff can send out, floor(workers / workers per vehicle).
            int? perVehicle = contract.Fleet ? FleetStaffReader.WorkersPerVehicle(sample.Kind) : null;
            int staffed = perVehicle.HasValue ? FleetCapacity.Vehicles(b.Snapshot.Workers, perVehicle.Value) : 0;
            if (staffed > 0)
            {
                row += formatter.Get(TextKeys.DetailFleetStaff, staffed, perVehicle.Value);
            }
            return row;
        }

        IReadOnlyList<FleetListRow> IPanelHost.VehicleList(int lotIndex)
        {
            List<VehicleSnapshot> own = vehicles.Where(v => v.OwnerLot == lotIndex && v.Exists).ToList();
            if (own.Count == 0)
            {
                // 1.8.0: a fire station with a row but no truck out: an empty list ("Ninguno en vía ahora"), not none.
                BuildingReport station = report.Buildings.FirstOrDefault(r => r.Snapshot.LotIndex == lotIndex);
                bool fireRow = station != null && ServiceKinds.IsFire(station.Snapshot) && ((IPanelHost)this).FleetRow(lotIndex) != null;
                return fireRow ? new List<FleetListRow>() : null;
            }

            return FleetList.Of(own,
                v => v.LineIndex >= 0 && linesById.TryGetValue(v.LineIndex, out TransitLine l) ? l.Number : 0,
                v =>
                {
                    MapPoint? end = EndOf(v);
                    return end.HasValue ? new MapPoint(v.X, v.Y, v.Z).GroundDistance(end.Value) : (float?)null;
                },
                formatter);
        }

        /// <summary>A row of the vehicle list: the camera goes to the vehicle and its card opens (as a click on its icon).</summary>
        void IPanelHost.OpenVehicle(int agentIndex)
        {
            VehicleSnapshot v = vehicles.FirstOrDefault(x => x.AgentIndex == agentIndex && x.Exists);
            if (!v.Exists)
            {
                return;
            }

            settings.showMarkers = true;
            uiHidden = false;
            map.SetHidden(false);
            if (!follow.Is(v))
            {
                OnVehicleClicked(v);
            }
            GameServices.GoTo(v.X, v.Y, v.Z, panel.ScreenRect());
            lastVehicles = -100f;   // Read at once, so the icon comes with the camera
            lastOutside = -100f;
            Redraw();
        }

        // The stops of the lines grouped by kerb point, and the people near the stops already read since the last scan.
        private CityAdvisor.src.Core.City.CoachInputs coachInputs;
        private IReadOnlyList<StopPlace> stopPlaces = Array.Empty<StopPlace>();
        private readonly Dictionary<(int, int), (int Residents, int Jobs, float Reach)?> reachCache = new();

        // What the hover looks up, built when the map is drawn and not at every query (P-03): the marked homes and the stops that are shown.
        private readonly List<Vector3> hoverHomeAt = new();
        private readonly List<float> hoverHomeNature = new();
        private readonly List<StopPlace> hoverStops = new();
        private readonly List<Vector3> hoverStopAt = new();

        /// <summary>Fills the hover lists from the layers that are on the map now. Called at the end of each overlay redraw.</summary>
        private void RebuildHoverCache()
        {
            hoverHomeAt.Clear();
            hoverHomeNature.Clear();
            hoverStops.Clear();
            hoverStopAt.Clear();
            hoverPiers.Clear();
            if (natureShown && settings.showLowNature)
            {
                foreach ((NatureLot lot, NatureBand _) in report.Nature.Marked)
                {
                    hoverHomeAt.Add(new Vector3(lot.X, lot.Y, lot.Z));
                    hoverHomeNature.Add(lot.Nature);
                }
            }
            if (transitShown)
            {
                for (int i = 0; i < stopPlaces.Count; i++)
                {
                    StopPlace place = stopPlaces[i];
                    if (StopShown(place))
                    {
                        hoverStops.Add(place);
                        hoverStopAt.Add(new Vector3(place.X, place.Y, place.Z));
                    }
                }
                // 2.5.1: each line uses the stop setting of its own kind
                foreach (OutsideLine ferry in ferries.Where(f => (highlightLine < 0 || f.Shape.Id == highlightLine)
                    && TransitLayerSettings.For(settings.transitLayers, f.Shape.Mode).showStops))
                {
                    hoverPiers.AddRange(ferry.Stops.Select(s => (ferry.Key, s.Id, new Vector3(s.At.X, s.At.Y, s.At.Z))));   // By key and Id: read again at the mouse
                }
            }
        }

        /// <summary>A stop the map shows: its line has stops on, and when a line is chosen, only that line's stops.</summary>
        private bool StopShown(StopPlace place)
        {
            for (int i = 0; i < place.Lines.Count; i++)
            {
                TransitLine l = place.Lines[i];
                if ((highlightLine < 0 || l.Id == highlightLine) && TransitLayerSettings.For(settings.transitLayers, l.Mode).showStops)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The hover card near the mouse: "Nature 28/100" over a marked home, the lines and people of a bus stop, or a
        /// vehicle. The homes and the stops are drawn as meshes, so the nearest one is looked up on screen, every third frame.
        /// </summary>
        private void HoverMap(Camera cam)
        {
            if (++hoverFrame % 3 != 0)
            {
                return;
            }

            string tip = null;
            Vector2 mouse = Input.mousePosition;
            if (natureShown && settings.showLowNature && cam != null && !panel.ContainsScreenPoint(mouse))
            {
                const float reach = 24f;
                float best = reach * reach;
                int found = -1;
                for (int i = 0; i < hoverHomeAt.Count; i++)
                {
                    Vector3 screen = cam.WorldToScreenPoint(hoverHomeAt[i]);
                    if (screen.z <= 0f)
                    {
                        continue;
                    }

                    float dx = screen.x - mouse.x, dy = screen.y - mouse.y;
                    float d = (dx * dx) + (dy * dy);
                    if (d < best)
                    {
                        best = d;
                        found = i;
                    }
                }
                if (found >= 0)
                {
                    tip = formatter.Get(TextKeys.NatureTooltip, Rounding.Whole(hoverHomeNature[found]));
                }
            }
            if (tip == null && transitShown && cam != null && !panel.ContainsScreenPoint(mouse))
            {
                tip = StopTipAt(cam, mouse);
            }
            if (tip == null && schoolsShown != null && cam != null && !panel.ContainsScreenPoint(mouse))
            {
                tip = SchoolTipAt(cam, mouse);   // 2.7.0 I2: the same text as the school's row in the panel
            }
            if (tip == null && vehicleMarkers.Hovered.HasValue && !panel.ContainsScreenPoint(mouse))
            {
                tip = VehicleTooltip(vehicleMarkers.Hovered.Value);
            }
            map.SetHover(tip, mouse);
        }

        /// <summary>2.7.0 I2: the row text of the private school nearest to the mouse (30 px at most). Null when none.</summary>
        private string SchoolTipAt(Camera cam, Vector2 mouse)
        {
            const float reach = 30f;
            float best = reach * reach;
            PrivateSchool found = null;
            foreach (PrivateSchool s in schoolsShown)
            {
                Vector3 screen = cam.WorldToScreenPoint(new Vector3(s.X, s.Y, s.Z));
                if (screen.z <= 0f)
                {
                    continue;
                }
                float dx = screen.x - mouse.x, dy = screen.y - mouse.y;
                float d = (dx * dx) + (dy * dy);
                if (d < best)
                {
                    best = d;
                    found = s;
                }
            }
            return found == null ? null : ServicePanel.PrivateText(this, found);
        }

        /// <summary>
        /// The stop card of the stop place nearest to the mouse (24 px at most). Only stops the map shows count: lines with
        /// stops on, and when a line is chosen only its own stops. Null when none.
        /// </summary>
        private string StopTipAt(Camera cam, Vector2 mouse)
        {
            const float reach = 24f;
            float best = reach * reach;
            StopPlace found = null;
            for (int i = 0; i < hoverStops.Count; i++)
            {
                Vector3 screen = cam.WorldToScreenPoint(hoverStopAt[i]);
                if (screen.z <= 0f)
                {
                    continue;
                }

                float dx = screen.x - mouse.x, dy = screen.y - mouse.y;
                float d = (dx * dx) + (dy * dy);
                if (d < best)
                {
                    best = d;
                    found = hoverStops[i];
                }
            }
            int nearestPier = -1;
            for (int i = 0; i < hoverPiers.Count; i++)
            {
                Vector3 screen = cam.WorldToScreenPoint(hoverPiers[i].At);
                if (screen.z <= 0f)
                {
                    continue;
                }

                float dx = screen.x - mouse.x, dy = screen.y - mouse.y;
                float d = (dx * dx) + (dy * dy);
                if (d < best)
                {
                    best = d;
                    nearestPier = i;
                }
            }
            string pier = nearestPier < 0 ? null : PierTooltip(nearestPier);
            return pier ?? (found == null ? null : StopTooltip(found));
        }

        /// <summary>The ferry piers on the map now, for the mouse.</summary>
        private readonly List<(string LineKey, int StopId, Vector3 At)> hoverPiers = new();

        /// <summary>
        /// The text for the nearest stop. 2.5.1: the other stops within 2 m of it (another line at the same place) follow: the name is said
        /// once, then one block per line.
        /// </summary>
        private string PierTooltip(int nearest)
        {
            // The lines and stops are looked up in the last read, by key and Id, so the text is never older than the scan.
            (OutsideLine line, OutsideStop stop) = Pier(hoverPiers[nearest].LineKey, hoverPiers[nearest].StopId);
            if (line == null || stop == null)
            {
                return null;
            }
            FerryText words = FerryWords();
            IReadOnlyList<string> first = words.Pier(line, stop);
            var blocks = new List<string>();
            Vector3 at = hoverPiers[nearest].At;
            foreach (var near in hoverPiers.Where(h => (h.At - at).sqrMagnitude < 4f))
            {
                (OutsideLine other, OutsideStop otherStop) = Pier(near.LineKey, near.StopId);
                if (other == null || otherStop == null)
                {
                    continue;
                }
                IReadOnlyList<string> rows = words.Pier(other, otherStop);
                string dot = "<color=#" + ColorUtility.ToHtmlStringRGB(new Color(other.Shape.R, other.Shape.G, other.Shape.B)) + ">●</color> ";
                blocks.Add(dot + string.Join("\n", rows.Skip(1)));
            }
            return "<b>" + first[0] + "</b>\n" + string.Join("\n", blocks);
        }

        /// <summary>The line and stop of the last read with this key and Id. Null when the line is gone.</summary>
        private (OutsideLine Line, OutsideStop Stop) Pier(string lineKey, int stopId)
        {
            OutsideLine line = ferries.FirstOrDefault(f => f.Key == lineKey);
            return (line, line?.Stops.FirstOrDefault(s => s.Id == stopId));
        }

        /// <summary>Made at the first use: the formatter of the mod is ready then. A new formatter gets a new one.</summary>
        private FerryText FerryWords()
        {
            if (ferryText == null || !ReferenceEquals(ferryTextOf, formatter))
            {
                ferryTextOf = formatter;
                ferryText = new FerryText(formatter, value => ((IPanelHost)this).Money((float)value));
            }
            return ferryText;
        }

        private TextFormatter ferryTextOf;

        /// <summary>A line of the map by its id: a line of the game, or a ferry line of another mod. Null when it is gone.</summary>
        private TransitLine MapLine(int id) =>
            transitLines.FirstOrDefault(l => l.Id == id) ?? ferries.FirstOrDefault(f => f.Shape.Id == id)?.Shape;

        /// <summary>2.7.0 C1: the status rows of another mod (City Challenges) now. An extra: an error here must not stop the scan.</summary>
        private IReadOnlyList<CityAdvisor.src.Core.Outside.StatusRow> ReadCityStatus()
        {
            try
            {
                return outsideStatus.Read();
            }
            catch (Exception e)
            {
                Diag("City status not read: " + e.GetType().Name + ": " + e.Message);
                return Array.Empty<CityAdvisor.src.Core.Outside.StatusRow>();
            }
        }

        /// <summary>The ferry lines now. An extra: an error here must not stop the scan.</summary>
        private IReadOnlyList<OutsideLine> ReadFerries()
        {
            try
            {
                return outsideTransit.Read();
            }
            catch (Exception e)
            {
                Diag("Ferry lines not read: " + e.GetType().Name + ": " + e.Message);
                return Array.Empty<OutsideLine>();
            }
        }

        /// <summary>
        /// The card of a stop: its lines (with their colour), the buses and riders of those lines, the people within walking
        /// reach (read once per stop until the next scan), and a line that misses buses. The game does not count the people who
        /// wait at a stop, so there is no such number.
        /// </summary>
        private string StopTooltip(StopPlace place)
        {
            List<string> names = place.Lines.Select(l =>
                "<color=#" + ColorUtility.ToHtmlStringRGB(new Color(l.R, l.G, l.B)) + ">●</color> " + formatter.Get(TextKeys.LegendLine, l.Number)).ToList();
            List<string> lines = new()
            {
                "<b>" + formatter.Get(TextKeys.StopTitle) + "</b> · " + string.Join(", ", names),
            };

            List<TransitLineStats> stats = place.Lines.Where(l => l.Stats != null).Select(l => l.Stats).ToList();
            if (stats.Count > 0)
            {
                lines.Add(formatter.Get(TextKeys.StopBuses, stats.Sum(x => x.Assigned), stats.Sum(x => x.Users)));
            }

            (int, int) key = ((int)Math.Round(place.X / StopPlaces.CellMeters), (int)Math.Round(place.Z / StopPlaces.CellMeters));
            if (!reachCache.TryGetValue(key, out (int Residents, int Jobs, float Reach)? around))
            {
                around = reader.WalkingReach(place.X, place.Z);
                reachCache[key] = around;
            }
            if (around.HasValue)
            {
                lines.Add(formatter.Get(TextKeys.StopReach, Rounding.Whole(around.Value.Reach), around.Value.Residents, around.Value.Jobs));
            }

            TransitLine missing = place.Lines.FirstOrDefault(l => l.Stats != null && l.Stats.MissingBuses > 0);
            if (missing != null)
            {
                lines.Add(Amber(formatter.Get(TextKeys.StopMissing, missing.Number, missing.Stats.MissingBuses)));
            }
            return string.Join("\n", lines);
        }

        private static string Amber(string s)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.ChipWarning) + ">" + s + "</color>";
        }

        private bool layerNoticeShown;
        private bool markersLayerFailing;   // 1.7.0 A3: the notice of the panel header while a layer is hidden after errors
        private bool ringsLayerFailing;

        /// <summary>1.7.0 A3: the header notice of a failed layer, or null when every layer works.</summary>
        private string LayerNotice() => markersLayerFailing || ringsLayerFailing ? formatter.Get(TextKeys.NoticeLayerFailed) : null;

        /// <summary>A map layer failed 3 times in a row: hide it and tell the player once. The runner tries again every minute.</summary>
        internal void LayerFailed(bool markersLayer)
        {
            if (markersLayer)
            {
                map.SetHidden(true);
                markersLayerFailing = true;
            }
            else
            {
                overlay.ClearRings();
                ringsLayerFailing = true;
            }
            if (!layerNoticeShown)
            {
                layerNoticeShown = true;
                NotifySafe(formatter.Get(TextKeys.NoticeLayerFailed));
            }
            RedrawAfterLayer();   // 1.7.0 A3: the header shows the notice while the layer is hidden (last: R2)
        }

        /// <summary>
        /// 1.7.0 A3/R2: the header is drawn after a layer changes. Redraw rebuilds the map as well, so an error there is only logged:
        /// it must not stop the layer change or the player's notice.
        /// </summary>
        private void RedrawAfterLayer()
        {
            try
            {
                Redraw();
            }
            catch (Exception e)
            {
                LogError("Header not drawn after a layer change: " + e.Message);
            }
        }

        /// <summary>A layer that was hidden after errors works again: show it.</summary>
        internal void LayerRecovered(bool markersLayer)
        {
            layerNoticeShown = false;
            if (markersLayer)
            {
                markersLayerFailing = false;
            }
            else
            {
                ringsLayerFailing = false;
            }
            if (markersLayer)
            {
                if (!uiHidden)
                {
                    map.SetHidden(false);
                }
            }
            else
            {
                RedrawOverlay();
            }
            RedrawAfterLayer();   // 1.7.0 A3: the header notice goes when no layer is hidden (last: R2)
        }

        /// <summary>Draws the rings for this frame. Called from the runner's LateUpdate.</summary>
        public void DrawOverlay(Camera cam)
        {
            if (loadingNow)
            {
                return;
            }
            overlay.DrawRings(cam);
            layers.Draw(cam);
            string drawn = overlay.TakeDrawLog();
            if (drawn != null)
            {
                Diag(drawn);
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

        private string lastExpensesLine;

        /// <summary>
        /// Developer line: the Expenses alerts of the mod against the game's count. The game counts one alert per lot, so
        /// the mod can be higher. Information only; written when the pair changes.
        /// </summary>
        private void DiagExpenses(CityState city)
        {
            // The count is always made: it is also a self-check of the mod against the game (SelfChecks).
            int mod = report.Buildings.Count(b => b.Diagnosis.Problem == ProblemId.Expenses)
                + report.Problems.Where(g => g.Problem == ProblemId.NetworkExpenses).Sum(g => g.Buildings.Count);
            int game = CityAdvisor.src.Core.Outcomes.GameAlerts.Count(city.GameAlerts, CityAdvisor.src.Core.Outcomes.GameAlert.Expenses);
            SelfChecks(city, mod, game);
            if (settings == null || !settings.diagnostics)
            {
                return;
            }

            string line = "Expenses check: mod " + mod + ", game " + game
                + (city.GameAlerts == null || city.GameAlerts.Sum() <= 0 ? " (game alerts 0: not ready, no compare)" : string.Empty);
            if (line != lastExpensesLine)
            {
                lastExpensesLine = line;
                Diag(line);
            }
        }

        // ---- The game version check (R-01) ----

        private bool contractChecked;
        private bool pulseChecked;
        private CityAdvisor.src.Core.Robustness.SelfCheck expensesCheck = new();
        private CityAdvisor.src.Core.Robustness.SelfCheck crimeCheck = new();
        private CityAdvisor.src.Core.Robustness.SelfCheck wealthCheck = new();
        private CityAdvisor.src.Core.Robustness.SelfCheck classCheck = new();
        private int wealthRound;
        private string lastWealthLine;
        private string lastPotentialsLine;
        private string lastHomeLine;
        private string lastAbandonError;
        private static string gameDllHash;   // Read once per game session

        /// <summary>Once per city load: the lists and fields the mod reads by name or position. Silent when all pass.</summary>
        private void RunContractChecks()
        {
            try
            {
                CityAdvisor.src.Core.Robustness.ContractState found = GameContract.Check(LogWarning, settings.diagnostics);
                contract = contract.And(found);
                if (found.OffKeys().Count > 0)
                {
                    dirty = true;
                }

                // Design 2.2: which other mods patch the watched game methods. Read only; the names go to the settings line and the log.
                PatchRead patches = PatchWatch.Read(s => UnityEngine.Debug.Log("City Advisor: " + s));
                // P9 (design 2.2): a failed self-test hides the wealth breakdown, here or later at the scans (WealthCheck). The names of the
                // patching mods go on the card. Missing game fields are a new game version, not a mod: then no name.
                IReadOnlyList<string> wealthMods = CityAdvisor.src.Core.Robustness.PatchReport.ModsOf(
                    patches.Hits.Where(h => found.Wealth && h.Guard == CityAdvisor.src.Core.Robustness.PatchGuard.Wealth));
                contract = contract with
                {
                    Patches = patches.Hits,
                    WealthMods = wealthMods,
                    Wealth = contract.Wealth && patches.WealthPass != false,
                    Investment = patches.InvestmentPass != false,
                };
            }
            catch (Exception e)
            {
                LogError("Game check not run: " + e.Message);
            }
        }

        /// <summary>
        /// P9: is the game DLL the one the wealth formulas were checked with? Once per game session. Only a log line: the
        /// self-checks decide what is switched off, and the player sees nothing.
        /// </summary>
        private void CheckGameFingerprint()
        {
            if (gameDllHash != null)
            {
                return;
            }

            gameDllHash = string.Empty;   // Unknown until read; a failure is not tried again
            try
            {
                string path = typeof(Economy).Assembly.Location;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return;
                }

                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                using (FileStream file = File.OpenRead(path))
                {
                    gameDllHash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty).ToLowerInvariant();
                }
                if (CityAdvisor.src.Core.Robustness.GameFingerprint.IsVerified(gameDllHash) == false)
                {
                    LogWarning("Game DLL differs from the one the wealth formulas were checked with. The self-checks decide.");
                }
            }
            catch (Exception e)
            {
                LogWarning("Game DLL not checked: " + e.Message);
            }
        }

        /// <summary>
        /// The self-checks at each scan, until each one passes (3 passes of the game in a row) or fails (3 in a row). The first ones after
        /// a load are ignored: the game has not counted its alerts yet. A pass is silent. A part that fails is switched off and the panel says so.
        /// </summary>
        private void SelfChecks(CityState city, int modExpenses, int gameExpenses)
        {
            if (!pulseChecked)
            {
                bool? pulse = GameContract.PulseMatches();
                if (pulse.HasValue)
                {
                    pulseChecked = true;
                    if (!pulse.Value)
                    {
                        TurnOff("city pulse and stars", c => c with { Pulse = false });
                    }
                }
            }

            int? gamePass = city.Overview?.GamePass;   // 2.2.1: scans of the same pass see the same numbers of the game and count once
            bool counts = CityAdvisor.src.Core.Robustness.WealthCheck.Counts(city.Overview);

            // Wasted money: the game counts after its own pass (0 for some seconds after a load): nothing to compare until it has some.
            if (contract.Expenses && city.GameAlerts != null && city.GameAlerts.Sum() > 0
                && expensesCheck.Add(gamePass, modExpenses == gameExpenses) == CityAdvisor.src.Core.Robustness.SelfCheckResult.Failed)
            {
                TurnOff("wasted money check (mod " + modExpenses + ", game " + gameExpenses + ")", c => c with { Expenses = false });
            }

            // School quality: the mod's copy of the game's formula must agree with the game's own numbers (gap below 1). Not during the
            // warm-up, and not when no school was compared (gap -1): neither says anything about the formula (2.2.1).
            float gap = reader.SchoolQualityGap;
            if (counts && contract.Crime && gap >= 0f && crimeCheck.Add(gamePass, gap < 1f) == CityAdvisor.src.Core.Robustness.SelfCheckResult.Failed)
            {
                TurnOff("crime steps (school quality gap " + gap.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")", c => c with { Crime = false });
            }

            if (reader.ZoneReadError != null)
            {
                Diag("Zone places not read: " + reader.ZoneReadError);
            }

            // P9: without the wealth values there is nothing to show or to check.
            if (city.WealthHomes == null && reader.WealthReadError != null && (contract.Wealth || contract.Classes))
            {
                TurnOff("wealth read: " + reader.WealthReadError, c => c with { Wealth = false, Classes = false });
            }

            // P9: the mod's copy of the wealth formula must give the game's own number.
            CityAdvisor.src.Core.Robustness.WealthCheckResult wealth = null;
            if (contract.Wealth && city.WealthHomes != null)
            {
                wealth = CityAdvisor.src.Core.Robustness.WealthCheck.Compare(city.WealthHomes, wealthRound++);
                if (counts && wealth.Pass.HasValue && wealthCheck.Add(gamePass, wealth.Pass.Value) == CityAdvisor.src.Core.Robustness.SelfCheckResult.Failed)
                {
                    TurnOff("wealth breakdown (" + wealth.Off + " of " + wealth.Sampled + " homes off, max gap "
                        + wealth.MaxGap.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")", c => c with { Wealth = false });
                }
            }

            // P9: the game's class potentials must match the sum of the homes.
            bool? classes = CityAdvisor.src.Core.Robustness.WealthCheck.PotentialsMatch(city.Overview?.Classes, city.WealthHomes);
            if (counts && contract.Classes && classes.HasValue && classCheck.Add(gamePass, classes.Value) == CityAdvisor.src.Core.Robustness.SelfCheckResult.Failed)
            {
                TurnOff("class outlook (potentials differ)", c => c with { Classes = false });
            }

            DiagWealth(city, wealth, classes);
        }

        /// <summary>
        /// Developer lines (P9), each written only when it changes: the result of the wealth check, the potential of each class in the
        /// game and in the mod (difference = mod - game), and the numbers of the home whose
        /// panel is open in the game, to compare by hand.
        /// </summary>
        private void DiagWealth(CityState city, CityAdvisor.src.Core.Robustness.WealthCheckResult check, bool? potentials)
        {
            if (settings == null || !settings.diagnostics)
            {
                return;
            }

            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            if (check != null)
            {
                string line = string.Format(inv, "Wealth check: sampled {0}, off {1}, max gap {2}; potentials {3}{4}", check.Sampled, check.Off,
                    check.MaxGap.ToString("0.000", inv), potentials.HasValue ? (potentials.Value ? "true" : "false") : "-",
                    CityAdvisor.src.Core.Robustness.WealthCheck.Counts(city.Overview) ? string.Empty : " (warm-up: not counted)");
                if (line != lastWealthLine)
                {
                    lastWealthLine = line;
                    Diag(line);
                }
            }

            ClassPotentials game = city.Overview?.Classes;
            ClassPotentials mod = CityAdvisor.src.Core.Robustness.WealthCheck.ModPotentials(game, city.WealthHomes);
            if (mod != null)
            {
                string Part(string name, float g, float m) => string.Format(inv, "{0} game {1:0} ({2:0.00}%) mod {3:0} ({4:0.00}%) diff {5:+0;-0;0}",
                    name, g, 100f * g / game.Total, m, mod.Total > 0f ? 100f * m / mod.Total : 0f, m - g);
                string line = "Class potentials: " + string.Join("; ", Part("Informal", game.Informal, mod.Informal), Part("Low", game.Low, mod.Low),
                    Part("Middle", game.Middle, mod.Middle), Part("High", game.High, mod.High));
                if (line != lastPotentialsLine)
                {
                    lastPotentialsLine = line;
                    Diag(line);
                }
            }

            if (reader.AbandonReadError != null && reader.AbandonReadError != lastAbandonError)
            {
                lastAbandonError = reader.AbandonReadError;
                Diag("Abandon counters not read: " + lastAbandonError);
            }

            string home = OpenHomeLine(inv);
            if (home != null && home != lastHomeLine)
            {
                lastHomeLine = home;
                Diag(home);
            }
        }

        /// <summary>The wealth of the home in the game's building panel: the game's number, the mod's, the rows and the causes. Null without one.</summary>
        private static string OpenHomeLine(System.Globalization.CultureInfo inv)
        {
            try
            {
                LotUnit open = Game.GameBusy.InspectorOpen() ? Census._.GetCurrentCensusLot() : null;
                LotUnit[] lots = LotManager.lots;
                CityAdvisor.src.Core.Outcomes.HomeWealthInput h = open == null || lots == null ? null : HomeWealthReader.ReadOne(Array.IndexOf(lots, open));
                if (h == null)
                {
                    return null;
                }

                CityAdvisor.src.Core.Outcomes.WealthCauses c = CityAdvisor.src.Core.Outcomes.HomeWealth.Causes(h);
                return "Wealth of home " + h.LotIndex.ToString(inv) + " (" + h.Class + "): game " + h.GameWealth.ToString("0.000", inv)
                    + ", mod " + CityAdvisor.src.Core.Outcomes.HomeWealth.Wealth(h).ToString("0.000", inv) + "; "
                    + string.Join(", ", CityAdvisor.src.Core.Outcomes.HomeWealth.Parts(h).Select(p => p.Row + " " + p.Points.ToString("0.00", inv)))
                    + "; brake " + (CityAdvisor.src.Core.Outcomes.HomeWealth.MainBrake(h)?.ToString() ?? "-")
                    + string.Format(inv, "; FloodChecks {0}, RoadlessPasses {1}, NoRoutePasses {2}, LowLandValuePasses {3}, abandon list {4}",
                        h.FloodChecks, h.RoadlessPasses, h.NoRoutePasses, h.LowLandValuePasses, h.InAbandonList)
                    + string.Format(inv, "; jobs {0} (unemployed {1:0.00}, weak {2:0.00}, employed {3} of {4})", c.Jobs, c.UnemployedPoints, c.WeakJobsPoints, h.Employed, h.Workers)
                    + string.Format(inv, "; housing {0} (land {1:0.00}, floors {2:0.00}, garage {3:0.00}, shape {4:0.00}{5}, livability {6:0.00})", c.Housing,
                        c.LandPoints, c.FloorsPoints, c.GaragePoints, c.ShapePoints, c.ShapeIsGuess ? "?" : string.Empty, c.LivabilityPoints);
            }
            catch (Exception e)
            {
                return "Wealth of home: " + e.GetType().Name + ": " + e.Message;
            }
        }

        /// <summary>2.4.0: a failure of the alert signal is logged and never stops the analysis or the cards.</summary>
        private void SignalStep(string step, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                LogWarning("Alert signal (" + step + "): " + e.Message);
            }
        }

        private void TurnOff(string name, Func<CityAdvisor.src.Core.Robustness.ContractState, CityAdvisor.src.Core.Robustness.ContractState> change)
        {
            contract = change(contract);
            advice = CardContract.Apply(advice, contract);
            SignalStep("recount", () => alertSignal.Recount(advice));   // 2.4.0: totals only, no new alerts
            LogWarning("Game check failed: " + name);
            dirty = true;   // The next scan builds the cards without the part that is off
        }

        /// <summary>
        /// Diagnostics only: the crime numbers against the game's own alert count (security below 20), the zones, and the time of
        /// the advisors (relief plans and crime cards are in it). One line when something changed.
        /// </summary>
        private void DiagCrime(CityState city, double adviceMs)
        {
            if (reader.CrimeReadError != null)
            {
                Diag("Crime: read stopped: " + reader.CrimeReadError);
            }

            if (reader.AlertReadError != null)
            {
                Diag("Alerts: read stopped: " + reader.AlertReadError);
            }

            int topics = 0;
            foreach (CityAdvisor.src.Core.Outcomes.GameAlert a in (CityAdvisor.src.Core.Outcomes.GameAlert[])Enum.GetValues(typeof(CityAdvisor.src.Core.Outcomes.GameAlert)))
            {
                if (CityAdvisor.src.Core.Outcomes.GameAlerts.TopicOf(a) != null)
                {
                    topics += CityAdvisor.src.Core.Outcomes.GameAlerts.Count(city.GameAlerts, a);
                }
            }
            int all = city.GameAlerts == null ? 0 : city.GameAlerts.Sum();
            diagScans++;
            string alerts = "Alerts: spots " + reader.AlertSpotCount + " of " + all + " counted by the game, topic alerts " + topics + ", lots with numbers "
                + (city.AlertLots?.Count ?? 0) + ", jobless " + (city.Jobs?.Jobless ?? -1) + ", free jobs " + (city.Jobs?.FreeBusinessJobs ?? -1);
            if (alerts != lastAlertLine)
            {
                lastAlertLine = alerts;
                Diag(alerts);
            }

            CityAdvisor.src.Core.Outcomes.CrimeOutlook crime = report.Crime;
            int game = CityAdvisor.src.Core.Outcomes.GameAlerts.Count(city.GameAlerts, CityAdvisor.src.Core.Outcomes.GameAlert.Security);
            string line = "Crime: at risk " + crime.AtRiskCount + " (below 20: " + crime.AlertCount + ", game alerts " + game + "), zones "
                + crime.Zones.Count + ", lots read " + (city.Crime?.Count ?? 0) + ", school quality gap mod vs game "
                + (diagScans < 2 ? "skipped (first scan after the load)"
                    : reader.SchoolQualityGap.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + (reader.SchoolQualityGap >= 1f ? " (CHECK THE FORMULA)" : string.Empty))
                + ", switch on police:" + CityAdvisor.src.Core.Outcomes.CrimeOutlook.SwitchOnTrace;
            if (line != lastCrimeLine)
            {
                lastCrimeLine = line;
                Diag(line + ", advisors " + adviceMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
            }
        }

        private string toolbarTip;   // The last tooltip given to the toolbar button
        private int diagScans;   // Scans since the load: the school quality is compared from the second one
        private string lastCrimeLine;
        private string lastAlertLine;

        /// <summary>
        /// The bottom box shows only what the view has (SPEC v8.5): a building that is gone or of a hidden category,
        /// or a problem card that is no longer on the list, is not kept.
        /// </summary>
        private void ValidateSelection()
        {
            if (selection.IsEmpty)
            {
                return;
            }

            // Only the chosen building or card is looked up: no dictionary of every building, no LINQ.
            List<string> cardIds = null;
            if (selection.Kind == SelectionKind.Problem)
            {
                cardIds = new List<string>();
                foreach (Advice a in CurrentView().Cards(advice))
                {
                    cardIds.Add(a.Id);
                }
            }
            _ = selection.Validate(filter, CategoryOfLot, cardIds);
        }

        /// <summary>The category of the building at a lot of the report (the first one when a lot repeats). Null when it is not there.</summary>
        private Category? CategoryOfLot(int lot)
        {
            IReadOnlyList<BuildingReport> all = report.Buildings;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Snapshot.LotIndex == lot)
                {
                    return all[i].Snapshot.Category;
                }
            }
            return null;
        }

        /// <summary>
        /// The lines of every transit mode. 1.7.0 A2: a line whose read failed keeps the line of the last analysis (TransitFallback), and
        /// the scan is marked unread. A source that fails as a whole keeps its last lines the same way. The others are read as always.
        /// </summary>
        private IReadOnlyList<TransitLine> ReadTransit()
        {
            List<TransitLine> lines = new();
            List<int> failed = new();
            bool sourceFailed = false;   // R1: the whole source failed (its lines are not read at all)
            foreach (ITransitSource source in transitSources)
            {
                try
                {
                    lines.AddRange(source.ReadLines());
                    if (source is BusTransitSource bus && bus.FailedIds.Count > 0)
                    {
                        failed.AddRange(bus.FailedIds);
                        LogTransitError("Transit line not read (" + source.Mode + "): " + (bus.FirstError ?? "unknown error"));
                    }
                    if (settings.diagnostics && source is BusTransitSource lost && lost.BrokenSteps != null && transitLog.Allow("broken", Time.unscaledTime, out _))
                    {
                        Diag("Bus route with a missing street: " + lost.BrokenSteps);
                    }
                }
                catch (Exception e)
                {
                    sourceFailed = true;
                    failed.AddRange(transitLines.Where(l => l.Mode == source.Mode).Select(l => l.Id));
                    LogTransitError("Transit lines not read (" + source.Mode + "): " + e);
                }
            }
            IReadOnlyList<TransitLine> merged = transitFallback.Merge(lines, failed, transitLines, sourceFailed, out bool unread);
            transitUnreadNow = unread;
            return merged;
        }

        /// <summary>1.7.0 A2: a log line for a failed transit read, at most one per 60 s, with the number of lines not written.</summary>
        private void LogTransitError(string text)
        {
            if (transitLog.Allow("transit", Time.unscaledTime, out int skipped))
            {
                LogError(text + (skipped > 0 ? " (" + skipped + " more not written)" : string.Empty));
            }
        }

        /// <summary>1.7.0 A2: with an unread transit read, the lane graph of the last scan stays: the old lines are not read again.</summary>
        private LaneGraph LanesFor(IReadOnlyList<TransitLine> lines) => transitUnreadNow ? laneGraphReader.Current : laneGraphReader.Next(lines);

        /// <summary>Closes the open proposal and takes the rings off the focused homes: both belong to the view they were opened in.</summary>
        private void ClosePlan()
        {
            activePlan = null;
            focusId = null;
            focusOnly = false;
            focusAll = false;
            ClearFocusKeep();
        }

        private void Select(int lotIndex, bool fly)
        {
            ClosePlan();   // Another item: the proposal ring goes away
            ClearVehicle();
            selectedLot = lotIndex;
            catchmentHidden = false;
            panel.RevealSelection();   // The row of the building goes to the top of the list
            if (fly)
            {
                BuildingReport target = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == lotIndex);
                if (target != null)
                {
                    GameServices.GoTo(target.Snapshot, panel.ScreenRect());
                }
            }
            Redraw();
        }

        private void ClearSelection()
        {
            selection.Clear();
            Redraw();
        }

        /// <summary>Map click: the selected marker clears the selection, another one selects it and flies there.</summary>
        private void OnMarkerClicked(int lotIndex)
        {
            // A click opens the game's panel at once, also on the building that Go already selected.
            // Escape or a right click clears the selection instead. Another icon closes the open proposal and the vehicle card.
            ClosePlan();
            ClearVehicle();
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

        /// <summary>Asks for a save of settings.json. The file is written half a second after the last change (see FlushSettings).</summary>
        private void SaveSettings()
        {
            settingsEdited = true;
            settingsSave.Request(Time.unscaledTime);
        }

        /// <summary>Writes settings.json now when a save is pending: on scene unload, game save and quit.</summary>
        private void FlushSettings()
        {
            if (settingsSave.Take() && (!settingsDamaged || settingsEdited))
            {
                WriteSettings();
            }
        }

        /// <summary>Writes settings.json. A failure is one line in the log: the mod keeps running.</summary>
        private void WriteSettings()
        {
            try
            {
                SettingsStore.Save(SettingsFolder, settings, settingsDamaged);
                settingsDamaged = false;
            }
            catch (Exception e)
            {
                LogError("Settings not saved: " + e.Message);
            }
        }

        private void Changed()
        {
            // The kept filter follows the panel. Without a category there is nothing to keep.
            settings.keepFilter &= filter.Count > 0;
            settings.keptCategories = settings.keepFilter ? filter.Select(c => (int)c).ToList() : new List<int>();
            SaveSettings();
            Redraw();
        }

        private void Redraw()
        {
            Redraw(fromScan: false);
        }

        // The panel is rebuilt in full (40-80 ms with the panel open, from the logs of 2026-12-15). After a scan it is
        // rebuilt only when what it shows changed, and at most every PanelScanRefresh seconds; a player action
        // rebuilds it at once.
        private const float PanelScanRefresh = 12f;
        private const float PanelForcedRefresh = 30f;
        private int panelSignature;
        private float panelRefreshedAt = -100f;
        private bool panelStale;   // The panel was opened with an old report (F1): the next result refreshes it at once

        /// <summary>2.7.0 I2: the private schools drawn on the map now (null when the markers are off). For the hover card.</summary>
        private IReadOnlyList<PrivateSchool> schoolsShown;

        private void Redraw(bool fromScan)
        {
            ResolveFocus();   // Before the markers: a focus that closes here gives them back in this same redraw
            map.Rebuild(report.Buildings, texts, MarkersView(), settings.showMarkers && !focusOnly && !MapSuppressed, focusOnly || MapSuppressed ? -1 : selectedLot);
            // 2.7.0 I2: the private schools' icons, with the same rule as the other markers. Not buildings: no problems, no count.
            schoolsShown = settings.showMarkers && !focusOnly && !MapSuppressed ? PrivateMarkers.Visible(privateSchools, MarkersView()) : null;
            map.SetSchoolPins(schoolsShown?.Select(s => (new Vector3(s.X, s.Y, s.Z), s.Kind, s.Built)).ToList());
            RedrawOverlay();
            DrawZoneMap();   // 2.6.0 C: after the overlay, which clears the streets
            // The same number as the Problems tab without a filter: one card, one problem.
            ProblemCounts.Totals problems = ProblemCounts.Split(advice);
            int total = problems.City + problems.Services;
            button?.SetBadge(total);
            button?.SetPaper(PaperIsNew());   // 2.5.0
            string tip = total > 0 ? formatter.Get(TextKeys.ToolbarTooltipCount, total, problems.City, problems.Services) : formatter.Get(TextKeys.ToolbarTooltip);
            if (tip != toolbarTip)
            {
                toolbarTip = tip;
                button?.SetTooltip(tip);
            }
            if (!panel.IsOpen)
            {
                return;
            }

            int signature = PanelSignature();
            float now = Time.realtimeSinceStartup;
            bool onlyChanged = false;
            if (fromScan)
            {
                bool changed = signature != panelSignature;
                bool due = panelStale || panelForced || CityAdvisor.src.Core.Robustness.PanelRefresh.IsDue(changed, panelRefreshedAt, now, PanelScanRefresh, PanelForcedRefresh);
                if (!panel.IsVisible)
                {
                    return;   // Shown later: the next open draws it
                }
                if (!due)
                {
                    // CD3m: a change that came too soon waits for its time, and PollPendingPanel draws it then. A paused game sends no other scan.
                    if (changed)
                    {
                        panelDueWaiting = true;
                        panelDueAt = CityAdvisor.src.Core.Robustness.PanelRefresh.DueAt(changed, panelRefreshedAt, PanelScanRefresh, PanelForcedRefresh);
                    }
                    return;
                }
                if (!panelForced && panel.IsBusy(Input.mousePosition, now))
                {
                    if (!panelPending)
                    {
                        panelPending = true;   // Made by PollPendingPanel when the player stops
                        panelPendingSince = now;
                    }
                    return;
                }

                // F3: only the sections that changed. The refresh that came by the clock alone (nothing changed) rebuilds all: a safety net.
                onlyChanged = changed && !panelStale && !panelForced;
            }
            panelStale = false;
            panelForced = false;
            panelPending = false;
            panelSignature = signature;
            panelRefreshedAt = now;
            panelDueWaiting = false;
            if (onlyChanged)
            {
                panel.RefreshChanged();
            }
            else
            {
                panel.Refresh();
            }
        }

        private bool panelDueWaiting;     // CD3m: a change waits for panelDueAt, with no scan coming
        private float panelDueAt;
        private bool panelPending;        // A newer result waits for the mouse to leave the panel (or for PanelPendingMax seconds)
        private bool panelForced;         // The deferred refresh is due: it redraws the panel even with the mouse on it
        private bool namesPending;        // The language changed: the next result has the building names in the new one, and the panel shows it at once
        private float panelPendingSince;
        private const float PanelPendingMax = 6f;

        /// <summary>A refresh that waited for the player (mouse on the panel, a click a moment ago) is made as soon as the
        /// player stops, or after PanelPendingMax seconds at most: the panel never keeps stale data.</summary>
        private void PollPendingPanel()
        {
            if (panelDueWaiting)
            {
                if (!panel.IsOpen || !panel.IsVisible)
                {
                    panelDueWaiting = false;
                }
                else if (Time.realtimeSinceStartup >= panelDueAt)
                {
                    panelDueWaiting = false;
                    Redraw(fromScan: true);
                }
            }
            if (!panelPending)
            {
                return;
            }
            if (!panel.IsOpen)
            {
                panelPending = false;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (!panel.IsVisible)
            {
                return;
            }
            if (now - panelPendingSince >= PanelPendingMax || !panel.IsBusy(Input.mousePosition, now))
            {
                panelForced = true;
                Redraw(fromScan: true);
            }
        }

        /// <summary>A hash of what the panel shows from a scan: each building's usage (whole %), state and staff,
        /// the category levels and the advice cards. Cheap: no text is built.</summary>
        private int PanelSignature()
        {
            unchecked
            {
                int hash = 17;
                hash = (hash * 31) + (trafficSettling ? 1 : 0);                          // 1.6.0 §1.9.3: the notices of the list
                hash = (hash * 31) + (PaperIsNew() ? 1 : 0);                             // 2.5.0: the strip of the City tab
                hash = (hash * 31) + (WideningShown ? widenLine.GetHashCode() : 0);      // 1.7.0 B6.2
                hash = (hash * 31) + (report.Overview?.WarmingUp == true ? 1 : 0);
                hash = (hash * 31) + ZoneSignature();   // 2.6.0 C
                hash = (hash * 31) + (int)CityAdvisor.src.Core.Nature.ParkListModel.Signature(report.ParkScores?.Parks);   // 2.6.0 D
                hash = (hash * 31) + (report.ParkScores?.Gap?.Residents ?? 0);
                foreach (CityAdvisor.src.Core.Outside.StatusRow r in cityStatus)   // 2.7.0 C3: the card's words and its places redraw the tab
                {
                    hash = (hash * 31) + (r.Id ?? string.Empty).GetHashCode();
                    hash = (hash * 31) + (r.Name ?? string.Empty).GetHashCode();
                    hash = (hash * 31) + (r.State ?? string.Empty).GetHashCode();
                    hash = (hash * 31) + (r.Level ?? -1);
                    hash = (hash * 31) + (r.Progress.HasValue ? r.Progress.Value.GetHashCode() : 0);
                    hash = (hash * 31) + (r.Money.HasValue ? r.Money.Value.GetHashCode() : 0);
                    hash = (hash * 31) + (r.Benefit ?? string.Empty).GetHashCode();   // 2.7.0 rev 1
                    hash = (hash * 31) + (r.Month ?? -1);
                    hash = (hash * 31) + (r.Total.HasValue ? r.Total.Value.GetHashCode() : 0);
                    hash = (hash * 31) + (r.At.HasValue ? r.At.Value.X.GetHashCode() ^ r.At.Value.Z.GetHashCode() : 0);
                }
                IReadOnlyList<BuildingReport> buildings = report.Buildings;
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingReport b = buildings[i];
                    hash = (hash * 31) + b.Snapshot.LotIndex;
                    hash = (hash * 31) + (int)Math.Round(b.Usage * 50f);
                    hash = (hash * 31) + (int)b.Diagnosis.Problem;
                    hash = (hash * 31) + (int)b.Diagnosis.Severity;
                    hash = (hash * 31) + (b.IsOpen ? 1 : 0);
                    hash = (hash * 31) + ((int)b.Snapshot.Workers / 5);
                }
                IReadOnlyList<CategorySummary> categories = report.Categories;
                for (int i = 0; i < categories.Count; i++)
                {
                    hash = (hash * 31) + (int)categories[i].Level;
                    hash = (hash * 31) + categories[i].Count;
                }
                IReadOnlyList<Advice> cards = advice;
                for (int i = 0; i < cards.Count; i++)
                {
                    hash = (hash * 31) + (cards[i].Id?.GetHashCode() ?? 0);
                    hash = (hash * 31) + (int)cards[i].Severity;
                }
                foreach (ResultCard card in resultCards)   // 1.6.0 §3.2: the "before → after" cards
                {
                    hash = (hash * 31) + (card.Key?.GetHashCode() ?? 0);
                    hash = (hash * 31) + (int)card.Verdict;
                    hash = (hash * 31) + card.Notes.Count;
                }
                hash = (hash * 31) + report.Health.Homes.Count;
                hash = (hash * 31) + transitLines.Count;
                hash = (hash * 31) + CityAdvisor.src.Core.Transit.OutsideSignature.Of(ferries);   // 2.6.0 E: names, stops and states of the other mods' lines
                return hash;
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
            ResolveFocus();   // 1.6.0 §1.4: the focus judges its card first (also when only the overlay is drawn); it may close with a notice
            if (MapSuppressed || inspectorOpen)
            {
                overlay.ClearCatchment();
                overlay.ClearGap();
                overlay.ClearRings();
                if (uiHidden && !loadingNow && toolPlan && toolService.HasValue)
                {
                    // A game build tool is open: the pin and the preview ring of the plan stay (they follow GameBusy.ToolOnly).
                    Vector3 pin = new(toolSite.X, toolSite.Y, toolSite.Z);
                    map.SetSuggestion(true, pin, planTexts.BuildHere(toolService.Value), activePlan != null ? Palette.ForPlan(activePlan.Category, activePlan.Service) : Palette.MapGold);
                    overlay.ShowPlanPreview(true, pin);
                }
                else
                {
                    overlay.ShowPlanPreview(false, default);
                    map.SetSuggestion(false, default, null, default);
                }
                layers.ClearTransit();
                layers.ClearNature();
                map.SetParkPins(null);   // 2.6.0 D
                layers.ClearHealth();
                layers.ClearJams();
                map.ClearFocus();
                transitShown = false;
                natureShown = false;
                healthShown = false;
                DrawGuide();   // 2.3.0 §4.3: the guide is drawn over the suppressed map (it may show a line and streets)
                return;
            }

            if (focusOnly)
            {
                // Focus: only the pulsing homes of the card. Every other layer is cleared (the settings keep their values).
                overlay.ClearCatchment();
                overlay.ClearGap();
                overlay.ClearRings();
                ringsLogged = -1;
                overlay.ShowPlanPreview(false, default);
                map.SetSuggestion(false, default, null, default);
                layers.ClearNature();
                map.SetParkPins(null);   // 2.6.0 D
                layers.ClearHealth();
                natureShown = false;
                healthShown = false;
                // The line of a "Show the line" card stays on the map (alone, highlighted) while its card is the focus.
                // 1.6.0 §1.4: while the line settles, the focus draws the card it kept, and its line.
                Advice focusedCard = focusId == null || focusAll ? null : (CardById(focusId) ?? (focusReading ? focusKept : null));
                TransitLine focusedLine = focusedCard != null && IsLineCard(focusedCard)
                    ? transitLines.FirstOrDefault(l => l.Id == focusedCard.LineId)
                    : null;
                List<TransitLine> proposedLines = focusedLine == null ? ProposalLines(focusedCard) : null;
                if (focusedLine != null)
                {
                    // 2.3.0 §3.1 and §3.2: the card's line is always drawn; thin while the game's lane editor is open.
                    layers.ShowLines(new[] { focusedLine }, mode => TransitLayerSettings.For(settings.transitLayers, mode), focusedLine.Id,
                        force: true, thin: CityAdvisor.src.Game.Transit.BusGuideReader.LaneEditorOn());
                    transitShown = true;
                }
                else if (proposedLines != null && proposedLines.Count > 0)
                {
                    // The coverage card: the route of each line its proposals name (one line is highlighted, several are drawn alike).
                    layers.ShowLines(proposedLines, mode => TransitLayerSettings.For(settings.transitLayers, mode), proposedLines.Count == 1 ? proposedLines[0].Id : -1);
                    transitShown = true;
                }
                else
                {
                    layers.ClearTransit();
                    transitShown = false;
                }
                // The jammed streets stay on the map while their card is the focus.
                if (busResult != null && focusId == TransitAdvisor.JamCardId && busResult.CongestedRoads.Count > 0)
                {
                    layers.ShowJams(busResult.CongestedRoads);
                }
                else if (focusId != null && FocusRoads(focusId) is IReadOnlyList<CongestedRoad> lossStreets && lossStreets.Count > 0)
                {
                    layers.ShowJams(lossStreets);   // 1.5.0 P3: the streets that lose the line's time, red for the worst
                }
                else
                {
                    layers.ClearJams();
                }
                RedrawFocus(MarkersView());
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
            // Only while the panel is on screen: the proposal belongs to its card.
            if (activePlan != null && (panel.IsCityMode || view.PassesAdvice(activePlan)) && panel.IsOpen && panel.IsVisible)
            {
                SitePlan plan = activePlan.Plan.Site;
                Vector3 site = new(plan.X, plan.Y, plan.Z);
                overlay.ShowGap(activePlan.Plan);
                map.SetSuggestion(true, site, planTexts.BuildHere(activePlan.Service.Value), Palette.ForPlan(activePlan.Category, activePlan.Service));
                overlay.ShowPlanPreview(true, site);
            }
            else
            {
                overlay.ClearGap();
                map.SetSuggestion(false, default, null, default);
                overlay.ShowPlanPreview(false, default);
            }

            // Nature sources and the homes with little nature, while the Nature card is chosen and the markers are on (F6).
            natureShown = settings.showMarkers && view.Categories.Contains(Category.Nature);
            if (natureShown)
            {
                layers.ShowNature(natureSources, report.Nature.Marked, settings.showNatureSources, settings.showLowNature, report.Parks);
                map.SetParkPins(panel.CityShown ? null : CityAdvisor.src.Core.Nature.ParkPinModel.Of(report.ParkScores).Select(p => (new Vector3(p.X, p.Y, p.Z), p.Label, p.Gap ? Palette.ChipWarning : Palette.ChipOf(p.Level))).ToList());   // 2.6.0 D
            }
            else
            {
                layers.ClearNature();
                map.SetParkPins(null);   // 2.6.0 D
            }

            // The homes at risk of the game's health alert, while the Health card is chosen and the markers are on (F6).
            healthShown = settings.showMarkers && view.Categories.Contains(Category.Health) && report.Health.Homes.Count > 0;
            if (healthShown)
            {
                layers.ShowHealth(report.Health.Homes.Take(Thresholds.MaxNatureMarkers).ToList());
            }
            else
            {
                layers.ClearHealth();
            }

            RedrawFocus(view);

            // Transit lines and stops, while the Transport card is chosen and the markers are on (F6).
            // 1.5.0: a line chosen in the panel is drawn also with the markers off: one click shows it.
            TransitLine chosenLine = highlightLine >= 0 ? MapLine(highlightLine) : null;
            transitShown = view.Categories.Contains(Category.Transport) && transitLines.Count + ferries.Count > 0 && (settings.showMarkers || chosenLine != null);
            if (transitShown)
            {
                IReadOnlyList<TransitLine> drawnLines = !settings.showMarkers ? new[] { chosenLine }
                    : ferries.Count == 0 ? transitLines : transitLines.Concat(ferries.Select(f => f.Shape)).ToList();
                layers.ShowLines(drawnLines, mode => TransitLayerSettings.For(settings.transitLayers, mode), highlightLine);
            }
            else
            {
                layers.ClearTransit();
                if (!view.Categories.Contains(Category.Transport))
                {
                    highlightLine = -1;   // The legend is gone: no line stays chosen
                }
            }

            // The jammed streets of the bus advice (red warning, orange information), with the Transport card chosen and the markers on (F6).
            if (settings.showMarkers && view.Categories.Contains(Category.Transport) && busResult != null && busResult.CongestedRoads.Count > 0)
            {
                layers.ShowJams(busResult.CongestedRoads);
            }
            else
            {
                layers.ClearJams();
            }

            RebuildHoverCache();

            // The 400 m rings follow the markers (F6): hidden when the markers are off.
            if (settings.showRings && settings.showMarkers)
            {
                // Switched-off buildings get their ring too, in grey (where they would serve once switched on).
                var shown = report.Buildings.Where(b => RingRules.HasRing(b) && view.PassesBuilding(b)).ToList();
                overlay.ShowRings(shown);
                if (shown.Count != ringsLogged)
                {
                    ringsLogged = shown.Count;
                    Diag("Rings: fill=" + settings.ringOpacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + " edge=" + overlay.EdgeOpacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + " buildings=" + shown.Count + " grey=" + shown.Count(RingRules.IsGrey));
                }
            }
            else
            {
                overlay.ClearRings();
                ringsLogged = -1;
            }
        }

        /// <summary>
        /// 1.6.0 §1.4: a focus on a line card judges its card on each scan. The card is on the list: the focus is live, and its
        /// marks are kept. The card is gone while its line settles: the focus keeps the marks ("Reading the line again"). The card
        /// is resolved: the focus closes with a notice, "Done" when the line got bus lane, else "no longer needed".
        /// </summary>
        private void ResolveFocus()
        {
            if (!focusOnly || focusAll || focusId == null || focusKept == null)
            {
                focusReading = false;
                return;
            }

            Advice card = advice.FirstOrDefault(a => a.Id == focusId);
            if (card != null)
            {
                focusKept = card;
                focusKeptRoads = FocusRoads(focusId) ?? Array.Empty<CongestedRoad>();
                if (focusReading)
                {
                    focusReading = false;
                    panelStale = true;
                }
                return;
            }

            bool settling = busResult != null && busResult.SettlingLines.Contains(focusKept.LineId);
            FocusState state = FocusWatch.Decide(false, settling, focusBusLaneStart, BusLaneMetresOf(focusKept.LineId));
            if (state == FocusState.Done && focusKept.MapAction is not (CardMapAction.LossStreets or CardMapAction.Junction))
            {
                state = FocusState.Gone;   // A card about buses, riders or a detour never asked for the bus lane
            }
            if (state == FocusState.Reading)
            {
                if (!focusReading)
                {
                    focusReading = true;
                    panelStale = true;
                }
                return;
            }

            focusNotice = state == FocusState.Done
                ? formatter.Get(BusAdviceKeys.MissedDone, focusLineNumber)
                : formatter.Get(TextKeys.FocusGone);
            focusId = null;
            focusOnly = false;
            focusAll = false;
            focusReading = false;
            focusKept = null;
            focusKeptRoads = Array.Empty<CongestedRoad>();
            panelStale = true;
        }

        /// <summary>The cards that draw their bus line with the focus: the line cards (the line, streets, junction and detour).</summary>
        private static bool IsLineCard(Advice card) => card != null
            && card.MapAction is CardMapAction.Line or CardMapAction.LossStreets or CardMapAction.Junction or CardMapAction.Detour;

        /// <summary>The streets a focus marks: the card's own from the last scan, or the ones kept while its line settles. Null when none.</summary>
        private IReadOnlyList<CongestedRoad> FocusRoads(string id)
        {
            if (busResult != null && busResult.LossRoads.TryGetValue(id, out IReadOnlyList<CongestedRoad> own))
            {
                return own;
            }

            if (zoneGuide != null && CardById(id)?.MapAction == CardMapAction.ZoneStreets)
            {
                return zoneGuide.Roads;   // 1.6.0 §4.3: green, a good place to zone
            }

            return focusReading && focusKept != null && focusKept.Id == id ? focusKeptRoads : null;
        }

        /// <summary>Starts the focus of a card: the line's bus lane now is the start of the "Done" test; a notice of an earlier focus goes away.</summary>
        private void StartFocusKeep(Advice card)
        {
            focusNotice = null;
            focusReading = false;
            focusKept = IsLineCard(card) ? card : null;
            focusKeptRoads = FocusRoads(card.Id) ?? Array.Empty<CongestedRoad>();
            focusLineNumber = transitLines.FirstOrDefault(l => l.Id == card.LineId)?.Number ?? 0;
            focusBusLaneStart = BusLaneMetresOf(card.LineId);
        }

        /// <summary>1.7.0 B5.5: the corridor card's focus is the only one whose streets are read for the buildings in the way.</summary>
        private bool WideningWanted => cityReady && contract.Widening && focusOnly && !focusAll && focusId == CityAdvisor.src.Core.Transit.TransitAdvisor.CorridorCardId;

        /// <summary>1.7.0 B5.5: starts the read of the focused card's streets. No streets: the read stops.</summary>
        private void StartWidening()
        {
            if (!WideningWanted)
            {
                return;
            }

            List<int> roads = FocusRoads(focusId)?.Select(r => r.RoadIndex).Distinct().ToList();
            if (roads == null || roads.Count == 0)
            {
                Diag("Widening: no streets for focus " + focusId + " (roads 0): the read does not start");   // 1.7.0 B6 diagnostics
                wideningReader.Cancel();
                widenDrawn = false;
                return;
            }
            Diag("Widening: start for focus " + focusId + ", roads " + roads.Count);
            widenBlockLogged = false;

            Dictionary<int, int> categories = report.Buildings
                .GroupBy(b => b.Snapshot.LotIndex)
                .ToDictionary(g => g.Key, g => (int)g.First().Snapshot.Category);
            widenRoads = roads.Count;
            widenFrames = 0;
            widenMaxMs = 0;
            wideningReader.Start(roads, id => categories.TryGetValue(id, out int c) ? c : -1);
        }

        /// <summary>1.7.0 B5.5: one step of the read a frame, while the corridor card is the focus. Its result is logged and drawn when it ends.</summary>
        private void TickWidening()
        {
            if (!WideningWanted)
            {
                if (wideningReader.Running || wideningReader.Result != null)
                {
                    wideningReader.Cancel();
                }
                widenDrawn = false;
                return;
            }

            if (busy || loadingNow)
            {
                if (wideningReader.Running && !widenBlockLogged)
                {
                    widenBlockLogged = true;   // once per read, not per frame
                    Diag("Widening: paused, busy " + busy + ", loading " + loadingNow + " (focus " + focusId + ", roads " + widenRoads + ")");
                }
                return;
            }
            if (!wideningReader.Running)
            {
                return;
            }

            widenClock.Restart();
            bool ended = wideningReader.Step();
            widenFrames++;
            widenMaxMs = Math.Max(widenMaxMs, widenClock.Elapsed.TotalMilliseconds);
            if (ended)
            {
                LogWidening();
                if (ReadWideningResult() || !widenDrawn)
                {
                    // T2: the first result of the focus answers the player's click: at once. A later one is a refresh after a scan:
                    // it waits while the mouse is on the panel. The same result draws nothing.
                    bool first = !widenDrawn;
                    widenDrawn = true;
                    Redraw(fromScan: !first);
                }
            }
        }

        /// <summary>
        /// 1.7.0 B6: the line and the pins of the result, from the report and the lots. True when one of them changed. It runs when a
        /// read ends and when the language changes; the card and the map only show what it left.
        /// </summary>
        private bool ReadWideningResult()
        {
            CityAdvisor.src.Core.Transit.WideningResult r = wideningReader.Result;
            var names = new List<string>();
            var pins = new List<(Vector3 At, Category? Category, int NativeType)>();
            if (r != null)
            {
                foreach (CityAdvisor.src.Core.Transit.WideningBuilding s in r.Services)
                {
                    BuildingReport known = report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == s.Id);
                    LotUnit lot = GameServices.LotAt(s.Id);
                    string type = known != null || lot == null ? null : GameReader.TypeNameOf(lot);
                    names.Add(known != null ? texts.BuildingName(known) : string.IsNullOrEmpty(type) ? formatter.Get(TextKeys.BuildingParkFallback) : type);
                    if (lot != null)
                    {
                        Vector3 at = lot.data.center;
                        pins.Add((new Vector3(at.x, at.y + 8f, at.z), s.Category >= 0 ? (Category?)s.Category : null, (int)lot.serviceType));
                    }
                }
            }

            string line = CityAdvisor.src.Core.Transit.WideningText.Line(r, names, key => formatter.Get(key));
            bool changed = line != widenLine || !pins.SequenceEqual(widenPins);
            widenLine = line;
            widenPins.Clear();
            widenPins.AddRange(pins);
            return changed;
        }

        /// <summary>1.7.0 B6: the corridor card is the focus and its streets were read at least once.</summary>
        private bool WideningShown => WideningWanted && wideningReader.Result != null && widenDrawn;

        string IPanelHost.WideningLine(string cardId)
        {
            return WideningShown && cardId == CityAdvisor.src.Core.Transit.TransitAdvisor.CorridorCardId ? widenLine : string.Empty;
        }

        string IPanelHost.WideningNote(string cardId)
        {
            return WideningShown && cardId == CityAdvisor.src.Core.Transit.TransitAdvisor.CorridorCardId
                && CityAdvisor.src.Core.Transit.WideningText.ReplacesWarning(wideningReader.Result)
                ? formatter.Get(CityAdvisor.src.Core.Transit.BusAdviceKeys.CorridorNoteShort)
                : null;
        }

        /// <summary>1.7.0 B5.6: the first error goes to the log (LogLimiter); with diagnostics, one line per read.</summary>
        private void LogWidening()
        {
            CityAdvisor.src.Core.Transit.WideningResult r = wideningReader.Result;
            if (r == null)
            {
                return;
            }

            if (wideningReader.FirstError != null && transitLog.Allow("widening", Time.unscaledTime, out int skipped))
            {
                LogError("Widening: " + wideningReader.FirstError + (skipped > 0 ? " (" + skipped + " more not written)" : string.Empty));
            }

            if (settings != null && settings.diagnostics)
            {
                Diag("Widening: " + widenRoads + " roads, " + r.Services.Count + " services, " + r.Others + " others, "
                    + wideningReader.EmptyLots + " empty lots, " + r.Unknown + " unknown, " + widenFrames + " frames, max "
                    + widenMaxMs.ToString("F2") + " ms");
            }
        }

        private void ClearFocusKeep()
        {
            focusKept = null;
            focusKeptRoads = Array.Empty<CongestedRoad>();
            focusReading = false;
            focusNotice = null;
        }

        /// <summary>The bus lane metres of a line, from the last scan. Zero when the line is not there.</summary>
        private double BusLaneMetresOf(int lineId) => transitLines.FirstOrDefault(l => l.Id == lineId)?.Loss?.BusLaneMeters ?? 0.0;

        /// <summary>
        /// The pulsing rings on the homes of the focused card: red critical, orange warning, yellow watch, and the
        /// label of its kind ("Affected home", "Affected shop"...) on a single one. They go when the markers go off (F6) or the card's category leaves the
        /// filter, and do not come back.
        /// </summary>
        private void RedrawFocus(ViewFilter view)
        {
            map.SetWayPins(WideningShown ? widenPins : null);   // 1.7.0 B6.1: ClearFocus takes them away too
            if (focusAll)
            {
                map.SetLanePins(null);
                IReadOnlyList<Advice> cards = FocusPlaces.Cards(advice);
                List<(int Card, MapTarget At)> union = FocusPlaces.Union(cards, MapMarkers.MaxFocus);
                if (union.Count > 0)
                {
                    focusAllCount = union.Count;
                    if (alertSlots.Update(cards.Select(c => c.Id)))
                    {
                        panelForced = true;   // An alert came or went: the legend changes with the map, also when the game pauses now (no more scans)
                    }
                    var all = new List<(Vector3 At, Color Colour)>();
                    foreach ((int card, MapTarget p) in union)
                    {
                        all.Add((new Vector3(p.X, p.Y + 8f, p.Z), Palette.AlertColours[alertSlots.Of(cards[card].Id)]));
                    }
                    map.SetFocus(all, null);
                    return;
                }
            }

            map.ClearStopPins();
            map.SetLanePins(null);
            Advice focused = focusId == null || focusAll ? null : (CardById(focusId) ?? (focusReading ? focusKept : null));
            // 2.3.0 §6.3: a detour with clear numbers shows its two stops, numbered, on the map (the card's own street ring stays)
            if (focused?.MapAction == CardMapAction.Detour && focused.StopPins != null && focused.StopPins.Count == 2)
            {
                map.SetStopPins(new[]
                {
                    (new Vector3(focused.StopPins[0].X, focused.StopPins[0].Y + 8f, focused.StopPins[0].Z), Convert.ToString(focused.Args[1], System.Globalization.CultureInfo.InvariantCulture), false),
                    (new Vector3(focused.StopPins[1].X, focused.StopPins[1].Y + 8f, focused.StopPins[1].Z), Convert.ToString(focused.Args[2], System.Globalization.CultureInfo.InvariantCulture), false),
                });
            }
            IReadOnlyList<MapTarget> shown = focused == null ? null : FocusPlaces.PlacesOf(focused);
            if (shown == null || shown.Count == 0)
            {
                focusId = null;
                focusOnly = false;
                focusAll = false;
                map.ClearFocus();
                ShowDestinationFocus();
                return;
            }

            // The coverage card marks the homes with no stop in reach (all of them, the biggest first), not only its one place.
            if (focused.Id == TransitAdvisor.CoverageCardId && busResult != null && busResult.UncoveredHomeLots.Count > 0)
            {
                map.SetFocus(UncoveredHomePlaces(), formatter.Get(TextKeys.MapAffectedHome));
                ShowStopPlan(busResult.StopPlan);
                return;
            }

            // A line card with no place of its own: the line is drawn, no ring on its centre.
            if (focused.MapAction == CardMapAction.Line && focused.Places.Count == 0)
            {
                map.SetFocus(null, null);
                return;
            }

            var places = new List<(Vector3 At, Color Colour)>();
            for (int i = 0; i < shown.Count && i < MapMarkers.MaxFocus; i++)
            {
                MapTarget p = shown[i];
                Severity level = focused.PlaceLevel(i);
                Color colour = Palette.FocusRing(level);
                // 2.3.0: a junction is on the road. 8 m up, as for a building, its ring is away from it when the camera is near.
                places.Add((new Vector3(p.X, p.Y + (focused.MapAction == CardMapAction.Junction ? RoadLift : 8f), p.Z), colour));
            }
            // "Affected street" is not true for a good place to zone: no label.
            // 2.3.0 §3.4: a junction names its line ("Line 2"), not "Affected junction". The ring does not change.
            string label = focused.MapAction switch
            {
                CardMapAction.ZoneStreets => null,
                CardMapAction.Junction => FocusJunctionLabel(focused),
                _ => formatter.Get(PlaceNames.MarkerKey(focused.KindOfPlace(0))),
            };
            map.SetFocus(places, label);
            map.SetLanePins(focusOnly ? focused.Lanes : null);   // 2.3.0 §3.3: the pins 1 and 2 show with the card too, before the tool opens
        }

        /// <summary>2.3.0 §3.4: "Line N" for the line of a junction card; the usual place name when the line is not known.</summary>
        private string FocusJunctionLabel(Advice card)
        {
            TransitLine line = transitLines?.FirstOrDefault(l => l.Id == card.LineId);
            return line != null
                ? formatter.Get(TextKeys.LegendLine, line.Number)
                : formatter.Get(PlaceNames.MarkerKey(card.KindOfPlace(0)));
        }

        /// <summary>The lines named by the stop proposals of the coverage card, to draw their routes with the pins. Null for any other card.</summary>
        private List<TransitLine> ProposalLines(Advice card)
        {
            if (card == null || card.Id != TransitAdvisor.CoverageCardId || busResult == null || busResult.StopPlan == null)
            {
                return null;
            }

            HashSet<int> ids = new(busResult.StopPlan.Proposals.Where(p => p.LineId != 0).Select(p => p.LineId));
            return transitLines.Where(l => ids.Contains(l.Id)).ToList();
        }

        /// <summary>
        /// The stop proposals on the map: a numbered pin on each suggested stop (the number of its proposal), a pin "J" on each job area, and a
        /// thin dashed guide from the first stop of each proposal to the nearest point of its line, or to its job pin.
        /// </summary>
        private void ShowStopPlan(StopPlan plan)
        {
            if (plan == null || plan.Proposals.Count == 0)
            {
                return;
            }

            var pins = new List<(Vector3 At, string Label, bool Job)>();
            var guides = new List<(MapPoint From, MapPoint To)>();
            foreach (StopProposal proposal in plan.Proposals)
            {
                string number = proposal.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                foreach (SuggestedStop stop in proposal.Stops)
                {
                    pins.Add((new Vector3(stop.X, stop.Y + 8f, stop.Z), number, false));
                }

                MapPoint from = new(proposal.First.X, proposal.First.Y, proposal.First.Z);
                if (proposal.LinePoint.HasValue)
                {
                    guides.Add((from, proposal.LinePoint.Value));   // An extension: from the pin to the nearest point of the route
                }
                else if (proposal.Job != null)
                {
                    guides.Add((from, new MapPoint(proposal.Job.X, proposal.Job.Y, proposal.Job.Z)));
                }
            }
            foreach (JobPin job in plan.JobPins)
            {
                pins.Add((new Vector3(job.Area.X, job.Area.Y + 8f, job.Area.Z), job.Label, true));
            }

            map.SetStopPins(pins);
            layers.ShowGuides(guides);
        }

        /// <summary>The homes with no bus stop in reach (bus advice), the ones with most residents first, as rings of the focus.</summary>
        private List<(Vector3 At, Color Colour)> UncoveredHomePlaces()
        {
            List<int> lots = new(busResult.UncoveredHomeLots);
            IReadOnlyList<LotPoint> points = busLots;
            lots.Sort((a, b) => points[b].Residents.CompareTo(points[a].Residents));
            Color colour = Palette.ChipWarning;
            List<(Vector3 At, Color Colour)> places = new(Math.Min(lots.Count, MapMarkers.MaxFocus));
            for (int i = 0; i < lots.Count && places.Count < MapMarkers.MaxFocus; i++)
            {
                int index = lots[i];
                if (index < 0 || index >= points.Count)
                {
                    continue;
                }

                places.Add((new Vector3(points[index].X, points[index].Y + 8f, points[index].Z), colour));
            }
            return places;
        }

        private Catchment CatchmentOf(BuildingReport building)
        {
            return !building.Snapshot.Service.HasValue
                ? null
                : Catchment.Of(report.LotNeeds, building.Snapshot.LotIndex, building.Snapshot.Service.Value);
        }

        /// <summary>Marker tooltip: name, usage, status and the first fix sentence.</summary>
        /// <summary>
        /// The hover card of a building marker, short: name, level and usage; then what is wrong (status and cause);
        /// then the fix, when there is one. Example: "Secondary #3  Critical · 123 %" / "Over capacity: 1,616 users
        /// for 1,319 places (123 %)." / "Fix: Use EXPAND in the inspector."
        /// </summary>
        private string BuildingTooltip(BuildingReport b)
        {
            Diagnosis d = b.Diagnosis;
            string colour = ColorUtility.ToHtmlStringRGB(MapMarkers.StatusColorOf(b, report.FleetLevel));
            string head = "<b>" + texts.BuildingName(b) + "</b>   <color=#" + colour + "><b>";

            // An open depot without a problem of its own takes the level and the words of the city's bus fleet.
            ProblemGroup fleet = b.IsOpen && b.Snapshot.IsFleet && (d.Problem == ProblemId.None || d.Problem == ProblemId.DepotFull)
                ? report.Problems.FirstOrDefault(g => g.Problem == ProblemId.BusFleetShort || g.Problem == ProblemId.BusFleetTight)
                : null;
            if (!b.IsOpen)
            {
                head += formatter.Get(TextKeys.ValueNoService) + "</b></color>";
            }
            else
            {
                // Information (a full depot, a depot not used) names the building's state, never "OK".
                string level = (fleet != null ? fleet.Severity : d.Severity) switch
                {
                    Severity.Critical => formatter.Get(TextKeys.MarkerLevelCritical),
                    Severity.Warning => formatter.Get(TextKeys.MarkerLevelWarning),
                    Severity.Watch => formatter.Get(TextKeys.MarkerLevelWatch),
                    Severity.Info => texts.Status(b),
                    _ => formatter.Get(TextKeys.MarkerLevelOk),
                };
                head += level + "</b></color> · " + texts.Chip(b);
            }

            // No problem: one line, "Primary #4  OK · 92 %".
            if (fleet == null && d.Severity == Severity.Ok)
            {
                return head;
            }

            string status = fleet != null ? texts.Title(fleet) : texts.Status(b);
            // "Switched off" needs no cause: "Switched off: Switched off in the inspector." said it twice. The fix names the button.
            string cause = fleet != null ? texts.Cause(fleet) : d.Problem == ProblemId.SwitchedOff ? string.Empty : texts.Cause(b);
            string what = string.IsNullOrEmpty(cause) ? status : status + ": " + cause;
            string fix = fleet != null ? texts.Fix(fleet) : texts.Fix(b);
            return string.IsNullOrEmpty(fix)
                ? head + "\n" + what
                : head + "\n" + what + "\n<color=#9FC9C3>" + formatter.Get(TextKeys.DetailSolution) + "</color> " + fix;
        }

        /// <summary>A saved text size, or the default for 0 (files from before the field).</summary>
        private static float TextScaleOf(float saved)
        {
            return saved <= 0f ? DefaultTextScale : Mathf.Clamp(saved, MinTextScale, MaxTextScale);
        }

        /// <summary>+1 or -1: one step of the panel text size. 0: back to the default size.</summary>
        private void StepTextScale(int direction)
        {
            float next = direction == 0 ? DefaultTextScale : settings.textScale + (direction * TextScaleStep);
            settings.textScale = Mathf.Clamp(Mathf.Round(next * 10f) / 10f, MinTextScale, MaxTextScale);
            ServicePanel.TextScale = settings.textScale;
            SaveSettings();
            if (panel.IsOpen)
            {
                panel.Refresh();
            }
        }

        /// <summary>+1 or -1: one step of the ring strength. 0: back to the default strength.</summary>
        private void StepRingStrength(int direction)
        {
            float next = direction == 0 ? DefaultRingStrength : settings.ringOpacity + (direction * RingStep);
            settings.ringOpacity = Mathf.Clamp(Mathf.Round(next * 100f) / 100f, MinRingStrength, MaxRingStrength);
            overlay.SetRingStrength(settings.ringOpacity);
            SaveSettings();
            RedrawOverlay();
        }

        /// <summary>From the options window: the language is applied at once.</summary>
        private void SetLanguage(string language)
        {
            settings.language = language;
            SaveSettings();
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
            texts = new ProblemTexts(formatter, GameServices.Money);
            adviceTexts = new AdviceTexts(formatter, texts, GameServices.NameOf, GameServices.Money, k => GameServices.GameText(k) ?? k, GameServices.MoneyCents);
            planTexts = new PlanTexts(formatter, GameServices.NameOf, GameServices.Money);
            insight = new InsightTexts(formatter);
            fleetTexts = new FleetTexts(formatter);
            if (arrows.HasValue)
            {
                insight.Arrows = arrows.Value;
            }

            if (wideningReader.Result != null)
            {
                _ = ReadWideningResult();   // 1.7.0 B6.2: the same result in the new language
            }

            // Diagnostic for the language bug: one line per apply, so the log shows which source was used.
            Diag("Language: mod=" + (language ?? "(game)") + " game=" + (GameTextSource.CurrentLanguage ?? "?")
                + " file=" + (file != null ? Path.GetFileName(file.Path) : "-") + " exists=" + (file != null && file.FileExists)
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
                GameServices.NameLanguage = settings?.language;   // Game names (building types) follow the mod's language
                ReplaceTextSource();
                formatter.SetLanguage(language);
                toolbarTip = null;
                button?.SetTooltip(formatter.Get(TextKeys.ToolbarTooltip));
                RebuildOpenWindows();   // The windows were built with the old texts: build them again, also when hidden
                if (!string.IsNullOrEmpty(language) && !LanguageCatalog.IsSupported(language))
                {
                    LogWarning("No translation for " + language + ": using English.");
                }
                if (cityReady)
                {
                    // The building names are read with the scan: read them again in the new language, starting in the next frame.
                    // A read in flight has names in the old language: it is dropped, and the next analysis runs in full.
                    scanJob.Abort();
                    memory.Invalidate();
                    namesPending = true;
                    forceFull = true;
                    dirty = true;
                    lastScan = float.NegativeInfinity;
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
        // A layer error stops only that layer: it is tried again after 5 s; after 3 errors in a row it is hidden, with a notice,
        // and tried every 60 s. The keys and the panel keep working.
        private readonly CityAdvisor.src.Core.Robustness.FailGate rings = new();
        private readonly CityAdvisor.src.Core.Robustness.FailGate markers = new();
        private readonly CityAdvisor.src.Core.Robustness.LogLimiter limiter = new();
        private bool ringsHidden;
        private bool markersHidden;

        private int tickErrors;

        // An error never stops the runner: the keys and the panel must keep working. The first errors are logged in full,
        // then one line a minute with the number of errors left out.
        private void Update()
        {
#if PROBE
            // 2.6.0 B4: Ctrl+Shift+P runs the probe. Only in the measuring build.
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftShift) && Input.GetKeyDown(KeyCode.P))
            {
                CityAdvisor.src.Game.ZoneParkProbe.Hotkey();
            }
            CityAdvisor.src.Game.ZoneParkProbe.Frame();
#endif
            try { CityAdvisorMod.Instance?.Tick(); }
            catch (Exception e)
            {
                tickErrors++;
                if (tickErrors <= 3)
                {
                    CityAdvisorMod.Instance?.LogError("Tick failed (" + tickErrors + "): " + e);
                }
                else if (limiter.Allow("tick", Time.unscaledTime, out int skipped))
                {
                    CityAdvisorMod.Instance?.LogError("Tick failed (" + skipped + " more): " + e.Message);
                }
            }
        }

        private void LateUpdate()
        {
            CityAdvisorMod mod = CityAdvisorMod.Instance;
            if (mod == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (rings.CanRun(now))
            {
                try
                {
                    mod.DrawOverlay(Metropolis_Camera.cam);
                    rings.Success();
                    if (ringsHidden)
                    {
                        ringsHidden = false;
                        mod.LayerRecovered(false);
                    }
                }
                catch (Exception e)
                {
                    LogLimited(mod, "rings", e);
                    if (rings.Fail(now) && !ringsHidden)
                    {
                        ringsHidden = true;
                        mod.LayerFailed(false);
                    }
                }
            }

            if (markers.CanRun(now))
            {
                try
                {
                    mod.ProjectMarkers(Metropolis_Camera.cam);
                    markers.Success();
                    if (markersHidden)
                    {
                        markersHidden = false;
                        mod.LayerRecovered(true);
                    }
                }
                catch (Exception e)
                {
                    LogLimited(mod, "markers", e);
                    if (markers.Fail(now) && !markersHidden)
                    {
                        markersHidden = true;
                        mod.LayerFailed(true);
                    }
                }
            }
        }

        private void LogLimited(CityAdvisorMod mod, string key, Exception e)
        {
            if (limiter.Allow(key, Time.unscaledTime, out int skipped))
            {
                mod.LogError(key + (skipped > 0 ? " (" + skipped + " more)" : string.Empty) + ": " + e);
            }
        }
    }
}
