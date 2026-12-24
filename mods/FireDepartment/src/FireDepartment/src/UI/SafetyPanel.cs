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
        private const float EventRowHeight = 60f;
        private const float SwatchSize = 32f;
        private const int Events = FireHistory.MaxEvents;
        private const float Gap = 20f;
        private const float DrillHeight = 64f;
        private const float AnswerSeconds = 6f; // the answer of the drill button stays this long (real time)
        // The help, the drill button, nine rows of texts with its answer, the events, three gaps. Without the line of another source.
        private const float ContentHeight = HelpHeight + DrillHeight + 9 * RowHeight + Events * EventRowHeight + 3 * Gap;

        private readonly Action onClosed;
        private readonly RectTransform window;
        private readonly TextMeshProUGUI safe, stations, year, units, answer;
        private readonly Button drillButton;
        private readonly Button[] eventButtons = new Button[Events];
        private readonly float[] eventX = new float[Events];
        private readonly float[] eventZ = new float[Events];
        private float answerEnds = float.NegativeInfinity; // real time

        internal SafetyPanel(Action onClosed)
        {
            this.onClosed = onClosed;
            bool otherSource = StationContent.Official; // the same for the whole scene
            SGModUIResources kit = SGModUIResources._;
            window = kit.CreateWindow(Texts.Get("fd_map_title"), WindowWidth, ContentHeight + (otherSource ? HelpHeight : 0f) + 168f, out RectTransform content, onClosed);
            Texts.FitTitle(window);
            window.anchorMin = window.anchorMax = new Vector2(0f, 0.5f);
            window.pivot = new Vector2(0f, 0.5f);
            window.anchoredPosition = new Vector2(EdgeMargin, 0f);

            Texts.Fit(kit.CreateLabel(content, Texts.Get("fd_panel_help"), 0f, 0f, ContentWidth, HelpHeight, 30f, TextAlignmentOptions.TopLeft, true), soft: true);
            float top = HelpHeight;
            if (otherSource)
            {
                Texts.Fit(kit.CreateLabel(content, Texts.Get("fd_other_line"), 0f, top, ContentWidth, HelpHeight, 30f, TextAlignmentOptions.TopLeft, true), soft: true);
                top += HelpHeight;
            }
            top += Gap;
            safe = Line(kit, content, ref top, 40f);
            stations = Line(kit, content, ref top, 32f);
            year = Line(kit, content, ref top, 32f);
            units = Line(kit, content, ref top, 32f);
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
            set
            {
                if (window.gameObject.activeSelf != value) window.gameObject.SetActive(value);
            }
        }

        internal void Close() => SGModUIResources.CloseWindow(window.gameObject, onClosed);

        internal void Refresh(FireRunner runner)
        {
            Survey survey = runner.Survey;
            safe.text = survey.HasResult
                ? Texts.Get("fd_panel_safe", Mathf.RoundToInt((float)survey.SafePercent))
                : Texts.Get("fd_panel_safe_counting");

            // The game makes the list in a pass over the city. Before the first pass it has the stations of the last city.
            int open = City.Stations.Count(City.IsOpen), all = City.Stations.Count(station => station != null);
            stations.text = World.godLoopFirstRun ? "" : Texts.Get("fd_panel_stations", open, all - open);

            ShowDrillState(runner);
            if (Time.unscaledTime >= answerEnds) answer.text = "";

            YearNumbers numbers = runner.State.History.Last12Months(City.Month);
            string noFires = numbers.Fires == 0 && survey.HasResult ? NoFiresText(runner.State) : null;
            year.text = noFires ?? Texts.Get("fd_panel_year", numbers.Fires, numbers.Saved, numbers.Lost);
            units.text = Texts.Get("fd_panel_units", runner.State.Fleet.Busy.Count, numbers.PutOut);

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

        private static string KindKey(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Shop: return "fd_kind_shop";
                case BuildingKind.Office: return "fd_kind_office";
                case BuildingKind.Factory: return "fd_kind_factory";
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

        private static void Legend(SGModUIResources kit, RectTransform content, ref float top, Color color, string key)
        {
            kit.CreateImage(content, null, 0f, top + (RowHeight - SwatchSize) / 2f, SwatchSize, SwatchSize).color = color;
            Texts.Fit(kit.CreateLabel(content, Texts.Get(key), SwatchSize + 16f, top, ContentWidth - SwatchSize - 16f, RowHeight, 30f));
            top += RowHeight;
        }
    }
}
