using System;
using System.Linq;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>
    /// The window of the fire safety map, at the left. The window of City Advisor is at the right (ServicePanel.cs, anchor 1 / 0.5).
    /// The player can drag it.
    /// </summary>
    internal sealed class SafetyPanel
    {
        // Sizes are canvas units of the game (reference 3840 x 2160). The window leaves 48 at the sides and 120 above.
        private const float WindowWidth = 820f;
        private const float ContentWidth = WindowWidth - 96f;
        private const float EdgeMargin = 140f; // at the right of the maps menu of the game
        private const float HelpHeight = 88f; // two lines
        private const float RowHeight = 56f;
        private const float EventRowHeight = 56f;
        private const float SwatchSize = 32f;
        private const float LegendRowHeight = 46f; // lower than a row of text, to leave room for the card
        private const float FollowGap = 16f; // between the follow panel of City Challenges and the window
        private const string FollowPanelName = "City Challenges follow panel"; // its holder on the screen canvas
        private const int Events = FireHistory.MaxEvents;
        private const float Gap = 16f;
        private const float DrillHeight = 64f;
        private const float AnswerSeconds = 6f; // the answer of the drill button stays this long (real time)
        // The help, the line of the trucks (two lines), the drill button, five rows of texts with its answer, three rows of the legend,
        // the card of a chosen building, the events, three gaps.
        // Without the line of another source.
        private const float ContentHeight = 2 * HelpHeight + DrillHeight + 5 * RowHeight + 3 * LegendRowHeight + ReasonCard.Height + Events * EventRowHeight + 3 * Gap;

        private readonly Action onClosed;
        private readonly RectTransform window;
        private readonly TextMeshProUGUI safe, stations, year, units, answer;
        private readonly TextMeshProUGUI notice; // null without fires of the game or of another source
        private readonly Button drillButton;
        private readonly ReasonCard card;
        private readonly Button[] eventButtons = new Button[Events];
        private readonly float[] eventX = new float[Events];
        private readonly float[] eventZ = new float[Events];
        private float answerEnds = float.NegativeInfinity; // real time
        private Vector2 placed = new Vector2(EdgeMargin, 0f); // where this class put the window: another place is the player's

        internal SafetyPanel(Action onClosed)
        {
            this.onClosed = onClosed;
            bool otherSource = StationContent.Official || FireGuard.Found != GameFires.None; // the same for the whole scene: the line is set at each refresh
            SGModUIResources kit = SGModUIResources._;
            window = kit.CreateWindow(Texts.Get("fd_map_title"), WindowWidth, ContentHeight + (otherSource ? HelpHeight : 0f) + 168f, out RectTransform content, onClosed);
            Texts.FitTitle(window);
            window.anchorMin = window.anchorMax = new Vector2(0f, 0.5f);
            window.pivot = new Vector2(0f, 0.5f);
            window.anchoredPosition = placed;

            Texts.Fit(kit.CreateLabel(content, Texts.Get("fd_panel_help"), 0f, 0f, ContentWidth, HelpHeight, 30f, TextAlignmentOptions.TopLeft, true), soft: true);
            float top = HelpHeight;
            if (otherSource)
            {
                notice = kit.CreateLabel(content, "", 0f, top, ContentWidth, HelpHeight, 30f, TextAlignmentOptions.TopLeft, true);
                Texts.Fit(notice, soft: true);
                top += HelpHeight;
            }
            top += Gap;
            safe = Line(kit, content, ref top, 40f);
            stations = Line(kit, content, ref top, 32f);
            year = Line(kit, content, ref top, 32f);
            units = TwoLines(kit, content, ref top, 32f);
            card = new ReasonCard(kit, content, ref top, () => Close());
            drillButton = kit.CreateButton(content, Texts.Get("fd_drill_button"), 0f, top, ContentWidth, DrillHeight, Drill, 32f);
            Texts.Fit(drillButton);
            top += DrillHeight;
            answer = Line(kit, content, ref top, 30f);
            top += Gap;
            Line(kit, content, ref top, 32f).text = "<b>" + Texts.Get("fd_panel_events") + "</b>";
            for (int i = 0; i < Events; i++)
            {
                int index = i;
                eventButtons[i] = kit.CreateButton(content, "", 0f, top, ContentWidth, EventRowHeight - 4f, () => CameraJump.To(eventX[index], eventZ[index]), 28f);
                Texts.Fit(eventButtons[i]);
                top += EventRowHeight;
            }
            top += Gap;
            Legend(kit, content, ref top, ColorManager._.lightGreenSG, "fd_legend_safe");
            Legend(kit, content, ref top, ColorManager._.lightGoldSG, "fd_legend_uncertain");
            Legend(kit, content, ref top, ColorManager._.lightRedSG, "fd_legend_lost");
        }

        /// <summary>A hidden panel keeps its place, and Escape passes it.</summary>
        internal bool Visible
        {
            get => window.gameObject.activeSelf;
            set
            {
                if (window.gameObject.activeSelf != value) window.gameObject.SetActive(value);
            }
        }

        /// <summary>The player clicked a building on the map: its card, or the reason for no card, shows at the next refresh.</summary>
        internal void ShowLot(LotUnit lot, string whyNoCard) => card.Show(lot, whyNoCard);

        internal void Close() => SGModUIResources.CloseWindow(window.gameObject, onClosed);

        internal void Refresh(FireRunner runner)
        {
            ModLog.Try("Place of the fire safety window", KeepClear);

            Survey survey = runner.Survey;
            safe.text = survey.HasResult
                ? Texts.Get("fd_panel_safe", Mathf.RoundToInt((float)survey.SafePercent))
                : Texts.Get("fd_panel_safe_counting");

            // The game makes the list in a pass over the city. Before the first pass it has the stations of the last city.
            int open = City.Stations.Count(City.IsOpen), all = City.Stations.Count(station => station != null);
            stations.text = World.godLoopFirstRun ? "" : Texts.Get("fd_panel_stations", open, all - open);

            if (notice != null) notice.text = NoticeText();
            ShowDrillState(runner);
            if (Time.unscaledTime >= answerEnds) answer.text = "";

            YearNumbers numbers = runner.State.History.Last12Months(City.Month);
            string noFires = numbers.Fires == 0 && survey.HasResult ? NoFiresText(runner.State) : null;
            year.text = noFires ?? Texts.Get("fd_panel_year", numbers.Fires, numbers.Saved, numbers.Lost);
            units.text = Texts.Get("fd_panel_units", runner.State.Fleet.Busy.Count, numbers.PutOut);
            card.Refresh(runner);

            var events = runner.State.History.Events;
            for (int i = 0; i < Events; i++)
            {
                eventButtons[i].gameObject.SetActive(i < events.Count);
                if (i >= events.Count) continue;
                eventX[i] = events[i].X;
                eventZ[i] = events[i].Z;
                eventButtons[i].GetComponentInChildren<TextMeshProUGUI>(true).text = EventText(events[i]);
            }
        }

        // City Challenges, when it is there, has a panel of followed challenges at the left too. The window moves to its right
        // when they would cover each other, and back when there is no such panel. A window that the player dragged stays.
        private void KeepClear()
        {
            if ((window.anchoredPosition - placed).sqrMagnitude > 1f) return;

            var parent = (RectTransform)window.parent;
            var wanted = new Vector2(EdgeMargin, 0f);
            Transform holder = MainInterface._.uiCanvas.transform.Find(FollowPanelName);
            if (holder != null)
            {
                Rect area = parent.rect;
                Vector2 size = window.rect.size;
                var own = new Rect(area.xMin + wanted.x, area.center.y - size.y / 2f, size.x, size.y);
                var corners = new Vector3[4];
                foreach (Transform child in holder)
                {
                    var other = child as RectTransform;
                    if (other == null || !other.gameObject.activeInHierarchy) continue;
                    other.GetWorldCorners(corners);
                    Vector2 low = parent.InverseTransformPoint(corners[0]), high = parent.InverseTransformPoint(corners[2]);
                    float right = high.x - area.xMin + FollowGap;
                    if (own.Overlaps(Rect.MinMaxRect(low.x, low.y, high.x, high.y)) && right + size.x <= area.width) wanted.x = Mathf.Max(wanted.x, right);
                }
            }
            if (window.anchoredPosition != wanted) window.anchoredPosition = wanted;
            placed = wanted;
        }

        // The line under the help: the paused fires of the mod, or the stations of another source. Nothing when the mod's fires are used with the game's stations.
        private static string NoticeText()
        {
            if (FireGuard.Found != GameFires.None && FireGuard.FiresPaused) return Texts.Get(FireGuard.GameStations ? "fd_guard_panel" : "fd_guard_fires_panel");
            return StationContent.Official && !FireGuard.GameStations ? Texts.Get("fd_other_line") : "";
        }

        // The button of the drill: its text says that a drill runs.
        private void ShowDrillState(FireRunner runner)
        {
            drillButton.GetComponentInChildren<TextMeshProUGUI>(true).text = Texts.Get(runner.DrillRuns ? "fd_drill_running" : "fd_drill_button");
        }

        // A click starts a drill, closes the map, so the player sees the city, and moves the camera to the building. The answer says why there is none.
        private void Drill()
        {
            ModLog.Try("Fire drill", () =>
            {
                FireRunner runner = FireRunner.Current;
                if (runner == null) return;

                DrillStart result = runner.StartDrill(out ActiveFire drill);
                if (result == DrillStart.Running) return;
                if (result == DrillStart.Started)
                {
                    Close();
                    CameraJump.To(drill.X, drill.Z);
                    return;
                }

                answer.text = Texts.Get(DrillAnswerKey(result));
                answerEnds = Time.unscaledTime + AnswerSeconds;
            });
        }

        private static string DrillAnswerKey(DrillStart result)
        {
            switch (result)
            {
                case DrillStart.NoStation: return "fd_drill_no_station";
                case DrillStart.RealFire: return "fd_drill_real_fire";
                case DrillStart.NoResidents: return "fd_drill_no_residents";
                default: return "fd_drill_no_building";
            }
        }

        // A player with a new city sees why nothing burns. Null when a fire can start on any day.
        private static string NoFiresText(FireState state)
        {
            switch (state.Schedule.Blocker(City.Month, Settings.Current.fires, state.Buildings, City.Day))
            {
                case NoFires.Off: return Texts.Get("fd_panel_off");
                case NoFires.SmallCity: return Texts.Get("fd_panel_small", FireRules.MinBuildings, state.Buildings);
                case NoFires.Grace: return Texts.Get("fd_panel_grace", Math.Max(1, state.Schedule.GraceEndMonth - City.Month));
                default: return null;
            }
        }

        private static string EventText(FireEvent fire)
        {
            string kind = Texts.Get(KindKey(fire.Kind));
            if (fire.Outcome == FireOutcome.Saved) return Texts.Get("fd_event_saved", kind);
            return Texts.Get(fire.Outcome == FireOutcome.Damaged ? "fd_event_damaged" : "fd_event_lost", kind, Texts.Get(ReasonKey(fire.Reason)));
        }

        internal static string KindKey(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Shop: return "fd_kind_shop";
                case BuildingKind.Office: return "fd_kind_office";
                case BuildingKind.Factory: return "fd_kind_factory";
                case BuildingKind.Public: return "fd_kind_public";
                default: return "fd_kind_home";
            }
        }

        private static string ReasonKey(NoCover reason)
        {
            switch (reason)
            {
                case NoCover.NoStation: return "fd_reason_no_station";
                case NoCover.StationClosed: return "fd_reason_closed";
                case NoCover.NoRoad: return "fd_reason_no_road";
                default: return "fd_reason_far";
            }
        }

        private static TextMeshProUGUI Line(SGModUIResources kit, RectTransform content, ref float top, float size)
        {
            TextMeshProUGUI text = kit.CreateLabel(content, "", 0f, top, ContentWidth, RowHeight, size);
            Texts.Fit(text);
            top += RowHeight;
            return text;
        }

        // A line that goes on in a second one: a long translation would get too small to read in one line.
        private static TextMeshProUGUI TwoLines(SGModUIResources kit, RectTransform content, ref float top, float size)
        {
            TextMeshProUGUI text = kit.CreateLabel(content, "", 0f, top, ContentWidth, HelpHeight, size, TextAlignmentOptions.Left, true);
            Texts.Fit(text);
            top += HelpHeight;
            return text;
        }

        private static void Legend(SGModUIResources kit, RectTransform content, ref float top, Color color, string key)
        {
            kit.CreateImage(content, null, 0f, top + (LegendRowHeight - SwatchSize) / 2f, SwatchSize, SwatchSize).color = color;
            Texts.Fit(kit.CreateLabel(content, Texts.Get(key), SwatchSize + 16f, top, ContentWidth - SwatchSize - 16f, LegendRowHeight, 30f));
            top += LegendRowHeight;
        }
    }
}
