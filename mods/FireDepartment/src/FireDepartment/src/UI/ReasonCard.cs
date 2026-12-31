using System;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>
    /// The card of the fire safety panel for the building that the player clicked: its colour, the time of the crew, the main
    /// reason and advice, a higher risk, and a drill on this building. Shows a hint until a building is chosen.
    /// </summary>
    internal sealed class ReasonCard
    {
        // Same width as the other rows of the panel, and the same row sizes.
        private const float ContentWidth = 820f - 96f;
        private const float Gap = 20f;
        private const float RowHeight = 56f;
        private const float HelpHeight = 88f; // two lines
        private const float DrillHeight = 64f;
        private const float AnswerSeconds = 6f; // the answer of the drill button stays this long (real time)
        private const double LowEducation = 50.0; // below this, a home, shop or office is named as a higher risk

        /// <summary>Height of the card with its gap above: title, times (two lines), reason, advice, risk, drill button and its answer.</summary>
        internal const float Height = Gap + 4 * RowHeight + 2 * HelpHeight + DrillHeight;

        private readonly TextMeshProUGUI title, times, reason, advice, risk, answer;
        private readonly Button drillButton;
        private readonly RectTransform[] belowTimes; // the rows under the times, and their places when the times show
        private readonly Vector2[] places;
        private readonly Action onStarted;
        private LotUnit lot; // null: no building chosen
        private string whyNoCard; // text key for a chosen building that gets no card
        private int builtMonth; // of the chosen building, to see that it is still the same
        private float answerEnds = float.NegativeInfinity; // real time

        internal ReasonCard(SGModUIResources kit, RectTransform content, ref float top, Action onStarted)
        {
            this.onStarted = onStarted;
            top += Gap;
            title = Label(kit, content, ref top, 40f, soft: false);
            times = TwoLines(kit, content, ref top);
            reason = Wrapped(kit, content, ref top);
            advice = Label(kit, content, ref top, 30f, soft: true);
            risk = Label(kit, content, ref top, 30f, soft: true);
            drillButton = kit.CreateButton(content, Texts.Get("fd_drill_here"), 0f, top, ContentWidth, DrillHeight, Drill, 32f);
            Texts.Fit(drillButton);
            top += DrillHeight;
            answer = Label(kit, content, ref top, 30f, soft: false);
            belowTimes = new[] { reason.rectTransform, advice.rectTransform, risk.rectTransform, (RectTransform)drillButton.transform, answer.rectTransform };
            places = Array.ConvertAll(belowTimes, row => row.anchoredPosition);
            Clear();
        }

        /// <summary>Chooses a building, or none with null and the reason. The texts follow at the next <see cref="Refresh"/>.</summary>
        internal void Show(LotUnit chosen, string why)
        {
            lot = chosen;
            whyNoCard = why;
            if (chosen != null) builtMonth = chosen.data.builtMonth;
        }

        /// <summary>Each refresh of the panel. Clears the card when the building is gone or another one stands there now.</summary>
        internal void Refresh(FireRunner runner)
        {
            if (lot != null && !City.IsSameBuilding(lot, builtMonth)) lot = null;
            if (Time.unscaledTime >= answerEnds) answer.text = "";
            if (lot == null)
            {
                Clear();
                return;
            }

            FireForecast forecast = City.Forecast(lot, out int station);
            Explanation explained = Explain.Of(forecast, City.QualityOfStation(station), lot.data.floorsReal);
            bool noCover = forecast.NoCover != NoCover.None;

            title.text = Texts.Get(LevelKey(explained.Level, City.KindOf(lot)));
            times.text = noCover ? "" : Texts.Get("fd_card_times", Round(forecast.Arrival), Round(forecast.Control), Round(forecast.Limit));
            CloseUp(noCover);
            reason.text = explained.Reason == ExplainReason.Green
                ? Texts.Get(WhyKey(explained), Round(explained.Margin))
                : Texts.Get(WhyKey(explained));
            string fix = AdviceKey(explained.Reason);
            advice.text = fix == null ? "" : Texts.Get(fix);
            string riskKey = RiskKey(lot);
            risk.text = riskKey == null ? "" : Texts.Get(riskKey);
            drillButton.gameObject.SetActive(true);
            drillButton.GetComponentInChildren<TextMeshProUGUI>(true).text = Texts.Get(runner.DrillRuns ? "fd_drill_running" : "fd_drill_here");
        }

        // No card: the hint, or why the chosen building has none.
        private void Clear()
        {
            title.text = Texts.Get(whyNoCard ?? "fd_card_hint");
            times.text = "";
            reason.text = "";
            advice.text = "";
            risk.text = "";
            drillButton.gameObject.SetActive(false);
            CloseUp(false);
        }

        // Without a crew there are no times: the rows below move up, so no empty space stays under the title.
        private void CloseUp(bool noTimes)
        {
            for (int i = 0; i < belowTimes.Length; i++) belowTimes[i].anchoredPosition = places[i] + (noTimes ? new Vector2(0f, HelpHeight) : Vector2.zero);
        }

        // The drill on the chosen building. A click closes the panel and moves the camera there, as the random drill does.
        private void Drill()
        {
            ModLog.Try("Fire drill here", () =>
            {
                FireRunner runner = FireRunner.Current;
                if (runner == null || lot == null) return;

                DrillStart result = runner.StartDrill(lot.data.lotIndex, out ActiveFire drill);
                if (result == DrillStart.Running) return;
                if (result == DrillStart.Started)
                {
                    onStarted();
                    CameraJump.To(drill.X, drill.Z);
                    return;
                }

                answer.text = Texts.Get(AnswerKey(result));
                answerEnds = Time.unscaledTime + AnswerSeconds;
            });
        }

        private static string AnswerKey(DrillStart result)
        {
            switch (result)
            {
                case DrillStart.NoStation: return "fd_drill_no_station";
                case DrillStart.RealFire: return "fd_drill_real_fire";
                case DrillStart.NoBuilding: return "fd_drill_here_no_crew";
                case DrillStart.NoResidents: return "fd_drill_no_residents";
                default: return "fd_drill_running";
            }
        }

        private static string LevelKey(Safety level, BuildingKind kind)
        {
            switch (level)
            {
                case Safety.Safe: return "fd_card_safe";
                case Safety.Uncertain: return "fd_card_uncertain";
                default: return kind == BuildingKind.Public ? "fd_card_lost_public" : "fd_card_lost";
            }
        }

        internal static string WhyKey(Explanation explained)
        {
            switch (explained.Reason)
            {
                case ExplainReason.NoStation: return "fd_why_no_station";
                case ExplainReason.StationClosed: return "fd_why_closed";
                case ExplainReason.NoRoad: return "fd_why_no_road";
                case ExplainReason.SlowStation: return "fd_why_slow";
                case ExplainReason.FarStation: return "fd_why_far";
                case ExplainReason.Green: return "fd_why_safe";
                default: return explained.Tall ? "fd_why_tall" : "fd_why_close_call";
            }
        }

        // Null when the reason needs no advice.
        internal static string AdviceKey(ExplainReason reason)
        {
            switch (reason)
            {
                case ExplainReason.NoStation: return "fd_fix_no_station";
                case ExplainReason.StationClosed: return "fd_fix_closed";
                case ExplainReason.NoRoad: return "fd_fix_no_road";
                case ExplainReason.SlowStation: return "fd_fix_slow";
                case ExplainReason.FarStation: return "fd_fix_far";
                case ExplainReason.Green: return null;
                default: return "fd_fix_close_call";
            }
        }

        // The first higher risk that applies. None for a public building: its weight does not change with these.
        private static string RiskKey(LotUnit lot)
        {
            BuildingKind kind = City.KindOf(lot);
            if (kind == BuildingKind.Public) return null;
            if (kind == BuildingKind.Factory) return "fd_risk_factory";
            if (lot.data.trashPileCount >= City.MuchTrash) return "fd_risk_trash";
            return lot.data.education < LowEducation ? "fd_risk_education" : null;
        }

        private static int Round(double value) => (int)Math.Round(value);

        private static TextMeshProUGUI Label(SGModUIResources kit, RectTransform content, ref float top, float size, bool soft)
        {
            TextMeshProUGUI text = kit.CreateLabel(content, "", 0f, top, ContentWidth, RowHeight, size);
            Texts.Fit(text, soft);
            top += RowHeight;
            return text;
        }

        // A line that goes on in a second one: a long translation of the times would get too small to read in one line.
        private static TextMeshProUGUI TwoLines(SGModUIResources kit, RectTransform content, ref float top)
        {
            TextMeshProUGUI text = kit.CreateLabel(content, "", 0f, top, ContentWidth, HelpHeight, 30f, TextAlignmentOptions.Left, true);
            Texts.Fit(text);
            top += HelpHeight;
            return text;
        }

        private static TextMeshProUGUI Wrapped(SGModUIResources kit, RectTransform content, ref float top)
        {
            TextMeshProUGUI text = kit.CreateLabel(content, "", 0f, top, ContentWidth, HelpHeight, 30f, TextAlignmentOptions.TopLeft, true);
            Texts.Fit(text, soft: true);
            top += HelpHeight;
            return text;
        }
    }
}
