using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using Zoning = CityAdvisor.src.Core.Zoning;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The "City" tab: the goals of the next star, the finances and the pulse of the city. It draws the data of the last
    /// scan (<c>Report.Overview</c>); it never reads the game and never changes it.
    /// </summary>
    internal sealed class CityTab
    {
        private const float RowHeight = 48f;
        private const float LabelWidth = 540f;
        private const float ArrowSize = 24f;
        private const float HelpX = 60f;       // Distance of the (?) sign from the right edge of a row

        private readonly IPanelHost host;
        private readonly Func<string, float, int, float> measure;
        private readonly Action<RectTransform, string, string, string, float, float> help;
        private readonly Func<string, bool> isOpen;
        private readonly Action<string> toggle;
        private readonly Action<Advice> drawCard;
        private readonly Action<string, RectTransform> registerRow;
        private readonly Action<string> reveal;

        /// <summary>CD3h: draws the panel again (the chosen place keeps its outline).</summary>
        private readonly Action refresh;

        /// <summary>CD3h: the place whose "Go" was pressed last, with its class. It keeps an outline while its class is open.</summary>
        private TaxClass? pickedZone;
        private int pickedPlace;

        /// <param name="host">What the panel needs from the mod.</param>
        /// <param name="measure">Height of a wrapped text at a width and font size.</param>
        /// <param name="help">Draws a (?) sign: parent, stable id, help key, optional body that replaces the key's text, x, y.</param>
        /// <param name="isOpen">True when the plan of a goal (its key) is open.</param>
        /// <param name="toggle">Opens or closes the plan of a goal (its key) and draws the panel again.</param>
        public CityTab(IPanelHost host, Func<string, float, int, float> measure, Action<RectTransform, string, string, string, float, float> help,
            Func<string, bool> isOpen, Action<string> toggle, Action<Advice> drawCard, Action<string, RectTransform> registerRow = null,
            Action<string> reveal = null, Action refresh = null)
        {
            this.refresh = refresh;
            this.registerRow = registerRow;
            this.reveal = reveal;
            this.drawCard = drawCard;
            this.host = host;
            this.measure = measure;
            this.help = help;
            this.isOpen = isOpen;
            this.toggle = toggle;
        }

        /// <summary>The key under which the open plan of a goal is remembered by the panel.</summary>
        public static string GoalKey(MilestoneGoalView goal) => "goal:" + goal.LabelKey;

        /// <summary>The key under which the open outlook of a home class is remembered by the panel.</summary>
        public static string ClassKey(HomeClass homeClass) => "class:" + homeClass;

        private void Help(RectTransform parent, string id, string key, float x, float y, string body = null)
        {
            help?.Invoke(parent, id, key, body, x, y);
        }

        private static Color MoodColour(Mood mood)
        {
            switch (mood)
            {
                case Mood.Good: return Palette.InkGreen;
                case Mood.Fair: return Palette.ChipWarning;
                case Mood.Bad: return Palette.InkRed;
                default: return Palette.InkMuted;
            }
        }

        private static Color MoodInk(Mood mood)
        {
            return mood == Mood.Fair ? Palette.InkAmber : MoodColour(mood);
        }

        /// <summary>A trend arrow (or a flat bar) of 24 px. Nothing when the direction is unknown.</summary>
        private static void Arrow(RectTransform parent, float x, float y, TrendDirection direction, Mood mood)
        {
            if (direction == TrendDirection.Unknown)
            {
                return;
            }

            Sprite sprite = direction == TrendDirection.Up ? UiSprites.ArrowUp : direction == TrendDirection.Down ? UiSprites.ArrowDown : UiSprites.Flat;
            _ = ServicePanel.Box(parent, x, y, ArrowSize, ArrowSize, MoodColour(mood), null, sprite);
        }

        /// <summary>A bar: grey track, coloured fill of a share from 0 to 1.</summary>
        private static void Bar(RectTransform parent, float x, float y, float width, float height, float share, Color colour)
        {
            _ = ServicePanel.Box(parent, x, y, width, height, Palette.Track);
            float fill = Mathf.Clamp01(share) * width;
            if (fill >= 1f)
            {
                _ = ServicePanel.Box(parent, x, y, fill, height, colour);
            }
        }

        private static float WidthOf(TMPro.TextMeshProUGUI label, string text)
        {
            return label.GetPreferredValues(text, 10000f, 0f).x;
        }

        /// <summary>The goal key ("goal:ms_middle") whose row the panel scrolls to, set before Fill.</summary>
        public string ScrollToGoal { get; set; }

        /// <summary>The row of <see cref="ScrollToGoal"/> after Fill. Null when not drawn.</summary>
        public RectTransform GoalRow { get; private set; }

        public void Fill(RectTransform rows, float width)
        {
            GoalRow = null;
            CityOverview overview = host.Report?.Overview;
            if (overview == null || (overview.Finance == null && overview.Milestones == null && overview.Pulse == null && overview.Demand == null))
            {
                RectTransform row = SGModUIResources.AddRow(rows, 80f);
                _ = ServicePanel.Text(row, ServicePanel.Muted(host.Text.Get(TextKeys.CityNoData)), 20, 16, (int)width - 40, 50, 33);
                return;
            }

            ServicePanel.FocusBand(host, rows, width);
            PaperStrip(rows, width);   // 2.5.0
            Alerts(rows, width);
            Results(rows, width);
            if (overview.Milestones != null && host.Contract.Pulse)
            {
                if (host.Report.Population is int people && people > 0 && overview.GameStatsReady)
                {
                    Stars(rows, width, overview.Milestones, overview.Economy == null || overview.Economy.UnemploymentKnown);
                }
                else
                {
                    // 1.3.0: goals in % of residents are wrong before the population is read: no "Now 0.0%".
                    RectTransform row = SGModUIResources.AddRow(rows, 60f);
                    _ = ServicePanel.Text(row, ServicePanel.Muted(host.Text.Get(TextKeys.CityReading)), 20, 10, (int)width - 40, 40, 30);
                }
            }
            Achievements(rows, width);   // 2.7.0 C3: after the stars, before the security
            Security(rows, width);
            if (overview.Finance != null)
            {
                Finance(rows, width, overview.Finance);
            }
            Charts(rows, width, overview.Pulse);   // 2.1.0: the last 12 months, after the money
            if (overview.Demand != null)
            {
                Demand(rows, width, overview.Demand);
            }
            if (overview.Pulse != null && host.Contract.Pulse)
            {
                Pulse(rows, width, overview.Pulse);
            }
            Practices(rows, width);
        }

        // ---- Yearly paper ----

        /// <summary>2.5.0: "The yearly paper is out", its headline and "Read". It goes away when the player reads it, or after six months.</summary>
        private void PaperStrip(RectTransform rows, float width)
        {
            string headline = host.NewPaperHeadline;
            if (headline == null)
            {
                return;
            }
            const float buttonW = 200f;
            RectTransform row = SGModUIResources.AddRow(rows, 112f);
            Transform band = ServicePanel.BorderedBox(row, 0f, 0f, width, 100f, Palette.SelectedRow, Palette.Accent).transform;
            ServicePanel.Text(band, host.Text.Get(CityAdvisor.src.Core.Yearly.PaperKeys.OutTitle), 20f, 10f, (int)(width - buttonW - 60f), 36, 26).color = Palette.TextInk(Palette.Accent);
            _ = ServicePanel.Text(band, "<b>" + headline + "</b>", 20f, 46f, (int)(width - buttonW - 60f), 44, 32);
            _ = ServicePanel.PrimaryButton(band, host.Text.Get(CityAdvisor.src.Core.Yearly.PaperKeys.Read), width - buttonW - 20f, 20f, buttonW, 56f, 30, host.OpenPaper);
        }

        // ---- City alerts ----

        /// <summary>The problems of the whole city (game alerts, security, finances), one compact row each, before everything else.</summary>
        private void Alerts(RectTransform rows, float width)
        {
            List<Advice> cards = host.Advice.Where(a => a.IsCityProblem && a.IsProblem)
                .OrderByDescending(a => a.Severity).ThenByDescending(a => a.Impact).ThenByDescending(a => a.Homes).ToList();
            IReadOnlyList<Advice> onMap = FocusPlaces.Cards(host.Advice);
            const float headTop = 12f;   // The line stays under the button at the right
            RectTransform head = SGModUIResources.AddRow(rows, headTop + Ui.SectionTitleHeight);
            _ = Ui.SectionTitle(head, host.Text.Get(TextKeys.CityAlertsTitle), 12f, headTop, width - 24f, onMap.Count >= 2 ? 330f : 0f);
            ServicePanel.MapAllToggle(host, head, width - 8f, 4f);
            FinanceSnapshot money = host.Report?.Overview?.Finance;
            if (money != null && FinanceView.Verdict(money) == FinanceVerdict.Urgent)
            {
                // Money first: what costs money can wait while the cash lasts 6 months or less.
                int left = FinanceMath.MonthsOfCash(money) ?? 0;
                Line(rows, width, ServicePanel.Amber("<b>" + host.Text.Get(MonthKeys.Of(TextKeys.MoneyFirst, left), left) + "</b>"));
                cards = ProblemSections.MoneyLast(cards).ToList();
            }
            if (cards.Count == 0)
            {
                Line(rows, width, host.Text.Get(TextKeys.CityAlertsNone));
                return;
            }

            const float buttonsWidth = 120f + 140f + 36f;
            foreach (Advice card in cards)
            {
                string key = "alert:" + card.Id;
                bool open = isOpen != null && isOpen(key);
                int colour = host.FocusIsAll && IndexOf(onMap, card) >= 0 ? host.AlertColour(card.Id) : -1;

                // One row of 100: the dot of its level, the map colour when it is on the map, the title and the buttons.
                float titleX = colour >= 0 ? 76f : 44f;
                RectTransform box = PlainRow(rows, width, 100f, 4f);
                registerRow?.Invoke(card.Id, box);
                _ = ServicePanel.Box(box, 8f, 38f, 24f, 24f, Palette.ForSeverity(card.Severity), null, UiSprites.Disc);
                if (colour >= 0)
                {
                    _ = ServicePanel.Box(box, 42f, 39f, 22f, 22f, Palette.AlertColours[colour], null, UiSprites.Disc);
                }
                _ = ServicePanel.Text(box, "<b>" + host.AdviceTexts.Title(card) + "</b>", titleX, 30f, (int)(width - titleX - buttonsWidth), 40, 32);
                float x = width - 140f - 12f;
                Advice chosen = card;
                AlertButton(box, host.Text.Get(open ? TextKeys.ActionHide : TextKeys.CityAlertsOpen), x, 140f, () => toggle?.Invoke(key), open, 28f);
                if (card.Places.Count > 0)
                {
                    AlertButton(box, host.Text.Get(TextKeys.CityAlertsShow), x - 120f - 12f, 120f, () => { reveal?.Invoke(chosen.Id); host.ShowPlaces(chosen); }, host.FocusedCard == card.Id, 28f);
                }
                if (open)
                {
                    drawCard?.Invoke(card);   // The same card as in Services, under its row
                }
            }
        }

        private static int IndexOf(IReadOnlyList<Advice> list, Advice card)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == card.Id)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void AlertButton(RectTransform parent, string label, float x, float w, Action click, bool active, float y = 6f)
        {
            _ = ServicePanel.MakeButton(parent, label, x, y, w, 44f, 28, click, active);
        }

        // ---- Next star ----

        private void Stars(RectTransform rows, float width, MilestoneSnapshot stars, bool unemploymentKnown)
        {
            if (stars.Cheated)
            {
                Heading(rows, width, host.Text.Get(TextKeys.CityStarsCheated), Palette.InkAmber);
                return;
            }
            if (stars.Stars >= 5)
            {
                Heading(rows, width, host.Text.Get(TextKeys.CityStarsAll), Palette.InkGreen);
                return;
            }

            StarsHeading(rows, width, host.Text.Get(TextKeys.CityStarsTitle, stars.Stars + 1), stars.Stars);
            foreach (MilestoneGoalView goal in stars.Goals)
            {
                Goal(rows, width, goal, unemploymentKnown);
            }
        }

        private void Goal(RectTransform rows, float width, MilestoneGoalView goal, bool unemploymentKnown)
        {
            // The gauge at the left, the title and the numbers beside it, the advice under them.
            const float gaugeSize = 116f, textX = 140f, numbersHeight = 44f, planHeight = 38f, whyButton = 44f;
            string title = "<b>" + host.GameText(goal.LabelKey) + "</b>";
            float titleWidth = width - textX - 260f;   // The trend sits at the right
            float titleHeight = measure(title, titleWidth, 32);
            float numbersY = titleHeight + 6f;
            string advice = ServicePanel.Muted(host.GameText(goal.AdviceKey));
            float adviceHeight = measure(advice, width - 48f, 27);
            float progress = MilestoneRules.Progress(goal);

            // The plan of a goal that is not met: the actions to take, then the causes behind them. A click opens or closes it.
            IReadOnlyList<CoachStep> plan = goal.Met ? Array.Empty<CoachStep>() : GoalCoach.Plan(goal, host.CoachInputs);
            IReadOnlyList<CoachAction> actions = goal.Met ? Array.Empty<CoachAction>() : GoalCoach.Actions(goal, host.CoachInputs);
            bool hasPlan = plan.Count > 0 || actions.Count > 0;
            string key = GoalKey(goal);
            bool open = hasPlan && isOpen != null && isOpen(key);
            string whyKey = "why:" + key;
            bool showWhy = open && plan.Count > 0 && isOpen != null && isOpen(whyKey);

            // The top block: the gauge, the title, the numbers and the "Plan" link.
            float planY = numbersY + numbersHeight;
            float topHeight = Mathf.Max(gaugeSize, hasPlan ? planY + planHeight : planY);
            float adviceTop = topHeight + 8f;
            float height = adviceTop + adviceHeight + 14f;

            // "Do this": one box with a copper disc per action, the action and its effect (green).
            const float discSize = 60f, textIndent = 96f;
            float textWidth = width - 24f - 4f - textIndent - 24f;
            var doLines = new List<string>();
            var effectLines = new List<string>();
            var doHeights = new List<float>();
            var effectHeights = new List<float>();
            var rowHeights = new List<float>();
            if (open)
            {
                for (int i = 0; i < actions.Count; i++)
                {
                    string line = "<b>" + host.AdviceTexts.Do(actions[i]) + "</b>";
                    string effect = host.AdviceTexts.EffectAndCost(actions[i]);
                    string effectText = effect.Length > 0 ? ServicePanel.Colored(effect, Palette.InkGreen) : string.Empty;
                    doLines.Add(line);
                    effectLines.Add(effectText);
                    doHeights.Add(measure(line, textWidth, 32));
                    effectHeights.Add(effectText.Length > 0 ? measure(effectText, textWidth, 28) : 0f);
                    rowHeights.Add(Mathf.Max(discSize, doHeights[i] + effectHeights[i] + 6f));
                }
            }
            float boxHeight = open && actions.Count > 0 ? 56f + rowHeights.Sum() + (10f * (actions.Count - 1)) + 12f : 0f;

            // The causes: the steps and the zone of the plan. They show only behind their own button.
            var steps = new List<string>();
            var stepHeights = new List<float>();
            int stepSize = actions.Count > 0 ? 27 : 28;
            CityAdvisor.src.Core.Zoning.ZoneGuide zone = showWhy && plan.Any(s => s.Key == CoachKeys.Jobs) ? host.Zone : null;
            Advice zoneFocus = zone?.FocusCard();
            string zoneText = zone == null ? string.Empty : string.Join("\n", zone.Lines.Select(l => host.AdviceTexts.Text(l)));
            float zoneTextHeight = zoneText.Length > 0 ? measure(zoneText, width - 72f, 28) : 0f;
            const float zoneButton = 52f;
            if (showWhy)
            {
                for (int i = 0; i < plan.Count; i++)
                {
                    string step = (i + 1) + ". " + host.AdviceTexts.Text(plan[i]);
                    steps.Add(step);
                    stepHeights.Add(measure(step, width - 72f, stepSize));
                }
            }

            // Lay out the card from the top: the actions box, the causes button, then the causes.
            float actionsTop = height;
            if (boxHeight > 0f)
            {
                height += boxHeight + 10f;
            }
            float whyTop = height;
            float stepsTop = whyTop + whyButton + 8f;
            if (open && plan.Count > 0)
            {
                height += whyButton + 8f;
            }
            if (showWhy)
            {
                height += stepHeights.Sum() + (steps.Count * 8f) + (zoneText.Length > 0 ? zoneTextHeight + 8f : 0f) + (zoneFocus != null ? zoneButton : 0f);
            }
            height += 8f;

            const float topGap = 14f;   // Between the line and the gauge
            RectTransform row = SGModUIResources.AddRow(rows, topGap + height + 8f);
            if (ScrollToGoal != null && ScrollToGoal == key)
            {
                GoalRow = row;
            }
            RectTransform area = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, topGap + height, Color.clear,
                hasPlan && toggle != null ? () => toggle(key) : null).transform;
            _ = Ui.Divider(area, 0f, 0f, width);
            RectTransform card = ServicePanel.NewContainer(area, 0f, topGap, width, height);

            // CD3i: the unemployment goal while the game warms up has no value (the same rule as the plan): no gauge, no trend.
            bool unknown = goal.LabelKey == "ms_unemployment" && !unemploymentKnown;

            // The gauge: the progress of the goal, or a check on a full arc when it is met.
            if (unknown)
            {
                // Nothing to draw yet: the text below says there is no data.
            }
            else if (goal.Met)
            {
                _ = Ui.Gauge(card, 0f, 0f, gaugeSize, 1f, Palette.InkGreen, UiSprites.Check, Palette.InkGreen);
            }
            else
            {
                _ = Ui.GaugeText(card, 0f, 0f, gaugeSize, progress, Palette.InkAmber,
                    host.Text.Get(TextKeys.CardPercent, Rounding.Whole(progress * 100f)));
            }

            // The title, the numbers, and the trend at the right.
            _ = Para(card, title, textX, 0f, titleWidth, 32, titleHeight);
            string now = goal.Value.HasValue ? MilestoneRules.Format(goal.Value.Value, goal.Unit, host.Text.Culture) : "—";
            string numbers = unknown ? host.Text.Get(CoachKeys.JobsNoData)
                : host.Text.Get(goal.AtMost ? TextKeys.CityGoalAtMost : TextKeys.CityGoalAtLeast,
                now, MilestoneRules.Format(goal.Target, goal.Unit, host.Text.Culture));
            _ = ServicePanel.Text(card, numbers, textX, numbersY, (int)titleWidth, (int)numbersHeight, 29);
            if (goal.Change3.HasValue && !unknown)
            {
                bool? toward = MilestoneRules.Toward(goal);
                Mood mood = toward == true ? Mood.Good : toward == false ? Mood.Bad : Mood.Neutral;
                Arrow(card, width - 240f, numbersY + 10f, Trend.Of(goal.Change3, 0.05), mood);
                string trend = host.Text.Get(TextKeys.CityTrend3, Signed(goal.Change3.Value));
                _ = ServicePanel.Text(card, mood == Mood.Neutral ? ServicePanel.Muted(trend) : Colored(trend, MoodInk(mood)), (int)width - 208, (int)numbersY + 6, 190, 40, 26);
            }

            if (hasPlan)
            {
                // "Plan" as a link, with an arrow: down when closed, up when open.
                string planText = "<b>" + host.Text.Get(TextKeys.CityGoalPlan) + "</b>";
                TMPro.TextMeshProUGUI label = ServicePanel.Text(card, planText, textX, planY, 100, (int)planHeight, 27);
                label.color = Palette.TextInk(Palette.InkBlue);   // A link: it reads on the glass in both themes
                _ = ServicePanel.Box(card, textX + Mathf.Min(WidthOf(label, planText), 100f) + 6f, planY + 8f, 22f, 22f,
                    Palette.InkBlue, null, open ? UiSprites.ArrowUp : UiSprites.ArrowDown);
            }

            _ = Para(card, advice, 24f, adviceTop, width - 48f, 27, adviceHeight);

            if (boxHeight > 0f)
            {
                RectTransform box = (RectTransform)ServicePanel.BorderedBox(card, 12f, actionsTop, width - 24f, boxHeight,
                    Palette.ListBackground, Palette.Accent).transform;
                TMPro.TextMeshProUGUI head = ServicePanel.Text(box, "<b>" + host.Text.Get(TextKeys.CoachDoThis) + "</b>", 20f, 12f, (int)width - 64, 40, 30);
                head.color = Palette.TextInk(Palette.Accent);
                float y = 56f;
                for (int i = 0; i < actions.Count; i++)
                {
                    Image disc = ServicePanel.Box(box, 16f, y, discSize, discSize, Color.white, null, UiSprites.Disc);
                    Ui.Shade(disc, Palette.AccentTop, Palette.AccentBottom);   // Copper, like a main button: its dark number reads in both themes
                    TMPro.TextMeshProUGUI number = ServicePanel.Text(disc.transform, "<b>" + (i + 1) + "</b>", 0f, 0f, (int)discSize, (int)discSize, 30,
                        TMPro.TextAlignmentOptions.Center);
                    number.color = Palette.InkOnActive;
                    _ = Para(box, doLines[i], textIndent, y, textWidth, 32, doHeights[i]);
                    if (effectLines[i].Length > 0)
                    {
                        _ = Para(box, effectLines[i], textIndent, y + doHeights[i] + 4f, textWidth, 28, effectHeights[i]);
                    }
                    y += rowHeights[i] + 10f;
                }
            }

            if (open && plan.Count > 0)
            {
                string whyLabel = host.Text.Get(showWhy ? TextKeys.CityGoalHideWhy : TextKeys.CityGoalShowWhy);
                _ = ServicePanel.MakeButton(card, whyLabel, 12f, whyTop, 360f, whyButton, 27, () => toggle?.Invoke(whyKey), false);
            }
            if (showWhy)
            {
                float y = stepsTop;
                for (int i = 0; i < steps.Count; i++)
                {
                    _ = Para(card, steps[i], 36f, y, width - 72f, stepSize, stepHeights[i]);
                    y += stepHeights[i] + 8f;
                }
                if (zoneText.Length > 0)
                {
                    _ = Para(card, zoneText, 36f, y, width - 72f, 28, zoneTextHeight);
                    y += zoneTextHeight + 8f;
                }
                if (zoneFocus != null)
                {
                    bool onMap = host.FocusedCard == zoneFocus.Id;
                    _ = ServicePanel.MakeButton(card, host.Text.Get(onMap ? TextKeys.FocusCardOff : CityAdvisor.src.Core.Zoning.LotCheckKeys.ZoneShow),
                        36f, y, 320f, 44f, 28, () => host.ShowPlaces(zoneFocus), onMap);
                }
            }
        }

        // ---- Achievements (2.7.0) ----

        /// <summary>
        /// 2.7.0 C3: the City achievements card, from City Challenges' status rows. A line with a place is a button that moves the camera;
        /// a line without a place is only text. Nothing when the other mod is not there.
        /// </summary>
        private void Achievements(RectTransform rows, float width)
        {
            CityAdvisor.src.Core.City.AchievementsPanel card = CityAdvisor.src.Core.City.AchievementsCard.Build(host.CityStatus,
                (key, args) => host.Text.Get(key, args), v => host.Money((float)v));
            if (card == null)
            {
                return;
            }

            Heading(rows, width, host.Text.Get(CityAdvisor.src.Core.City.AchievementsCard.TitleKey) + " · " + card.Title);
            foreach (CityAdvisor.src.Core.City.AchievementLine line in card.Lines)
            {
                if (line.At is CityAdvisor.src.Core.Transit.MapPoint at)
                {
                    float height = Mathf.Max(40f, measure(line.Text, width - 48f - 130f, 28));
                    RectTransform row = SGModUIResources.AddRow(rows, height + 12f);
                    _ = Para(row, line.Text, 24f, 4f, width - 48f - 130f, 28, height);
                    _ = ServicePanel.MakeButton(row, host.Text.Get(TextKeys.ActionGo), width - 24f - 110f, 4f, 110f, 40f, 26, () => host.ShowStop(at), false);
                }
                else
                {
                    Line(rows, width, line.Text);
                }
            }
            Line(rows, width, ServicePanel.Muted(host.Text.Get(CityAdvisor.src.Core.City.AchievementsCard.HelpKey)));
        }

        // ---- Security ----

        /// <summary>
        /// The areas with low security: the count, the zones (title and causes of their cards) and the prevention line. Nothing when
        /// no building is below the mark.
        /// </summary>
        private void Security(RectTransform rows, float width)
        {
            CrimeOutlook crime = host.Report?.Crime;
            // 2.7.0 C5: the fire service's "uncovered" row of another mod: one line, with its own name. Nothing without the row.
            string uncovered = CityAdvisor.src.Core.City.AchievementsCard.UncoveredFire(host.CityStatus);
            bool lowSecurity = crime != null && crime.AtRiskCount > 0;
            if (!lowSecurity && uncovered == null)
            {
                return;
            }

            Heading(rows, width, host.Text.Get(TextKeys.CitySecurityTitle));
            if (lowSecurity)
            {
                Line(rows, width, host.Text.Get(TextKeys.CitySecurityTotal, crime.AlertCount, crime.AtRiskCount - crime.AlertCount));
            }
            if (uncovered != null)
            {
                Line(rows, width, uncovered);
            }
        }

        // ---- Finances ----

        /// <summary>
        /// 2.1.0: four charts of the last 12 months and now, two in a row: residents, the monthly balance, taxes and costs, and the
        /// quality of life. Each chart needs two points; until then it says so.
        /// </summary>
        private void Charts(RectTransform rows, float width, PulseSnapshot pulse)
        {
            IReadOnlyList<CitySample> samples = host.CitySamples ?? Array.Empty<CitySample>();
            int? lastMonth = host.CitySamplesMonth;
            double?[] residents = CityCharts.Series(samples, lastMonth, s => s.Population);
            double?[] flow = CityCharts.Series(samples, lastMonth, s => s.CashFlow);
            double?[] taxes = CityCharts.Series(samples, lastMonth, s => s.TaxRevenue);
            double?[] costs = CityCharts.Series(samples, lastMonth, s => s.ServiceCosts);

            // The quality of life of the game: the last 13 months, aligned to the right (the newest is the last point).
            double?[] quality = new double?[CityCharts.Points];
            IReadOnlyList<float> months = pulse?.QualityOfLife12 ?? Array.Empty<float>();
            int take = Math.Min(months.Count, CityCharts.Points);
            for (int i = 0; i < take; i++)
            {
                quality[CityCharts.Points - take + i] = months[months.Count - take + i];
            }

            Heading(rows, width, host.Text.Get(TextKeys.ChartTitle), helpId: "city.charts", helpKey: TextKeys.HelpCharts);

            Func<double, string> count = v => Math.Round(v).ToString("N0", host.Text.Culture);
            Func<double, string> money = v => Money(v);
            Func<double, string> plain = v => Math.Round(v).ToString("0", host.Text.Culture);
            string wait = host.Text.Get(TextKeys.ChartWait);
            string ago = host.Text.Get(TextKeys.ChartAgo);
            string now = host.Text.Get(TextKeys.ChartNow);

            (double Min, double Max) residentScale = CityCharts.Range(residents);
            (double Min, double Max) flowScale = CityCharts.Range(flow, new double?[] { 0.0 });
            (double Min, double Max) moneyScale = CityCharts.Range(taxes, costs);

            (double Min, double Max) residentLabels = CityCharts.Extremes(residents) ?? residentScale;
            (double Min, double Max) flowLabels = CityCharts.Extremes(flow, new double?[] { 0.0 }) ?? flowScale;
            (double Min, double Max) moneyLabels = CityCharts.Extremes(taxes, costs) ?? moneyScale;
            string NowOf(double?[] series, Func<double, string> format) => Last(series) is double v ? format(v) : string.Empty;   // No data: no "0"

            ChartData[] charts =
            {
                new ChartData
                {
                    Title = host.Text.Get(TextKeys.ChartResidents), Now = NowOf(residents, count), Series = new[] { residents }, Colours = new[] { Palette.Accent },
                    Min = residentScale.Min, Max = residentScale.Max, LabelMin = residentLabels.Min, LabelMax = residentLabels.Max, Format = count, Wait = wait, Ago = ago, NowLabel = now,
                },
                new ChartData
                {
                    Title = host.Text.Get(TextKeys.ChartFlow), Now = NowOf(flow, money), Series = new[] { flow }, Colours = new[] { Palette.InkGreen }, Bars = true,
                    Min = flowScale.Min, Max = flowScale.Max, LabelMin = flowLabels.Min, LabelMax = flowLabels.Max, Format = money, Wait = wait, Ago = ago, NowLabel = now,
                },
                new ChartData
                {
                    Title = ServicePanel.Colored(host.Text.Get(TextKeys.ChartTaxes), Palette.InkGreen) + " · " + ServicePanel.Colored(host.Text.Get(TextKeys.ChartCosts), Palette.InkBlue),
                    Now = Last(taxes).HasValue ? NowOf(taxes, money) + " · " + NowOf(costs, money) : string.Empty, Series = new[] { taxes, costs },
                    Colours = new[] { Palette.InkGreen, Palette.InkBlue }, Min = moneyScale.Min, Max = moneyScale.Max, LabelMin = moneyLabels.Min, LabelMax = moneyLabels.Max, Format = money, Wait = wait, Ago = ago, NowLabel = now,
                },
                new ChartData
                {
                    Title = host.Text.Get(TextKeys.ChartQol), Now = NowOf(quality, plain), Series = new[] { quality }, Colours = new[] { Palette.Accent },
                    Min = 0.0, Max = 100.0, LabelMin = 0.0, LabelMax = 100.0, Format = plain, Wait = wait, Ago = ago, NowLabel = now,
                },
            };

            const float gap = 24f;
            const float chartH = 220f;
            float chartW = Math.Min(600f, (width - 48f - gap) / 2f);
            for (int i = 0; i < charts.Length; i += 2)
            {
                RectTransform row = SGModUIResources.AddRow(rows, chartH + gap);
                LineChart.Draw(row, 24f, 0f, chartW, chartH, charts[i]);
                if (i + 1 < charts.Length)
                {
                    LineChart.Draw(row, 24f + chartW + gap, 0f, chartW, chartH, charts[i + 1]);
                }
            }
            if (host.PaperOn)
            {
                // 2.5.0: the paper of the last years, always here.
                RectTransform row = SGModUIResources.AddRow(rows, 76f);
                _ = ServicePanel.SecondaryButton(row, host.Text.Get(CityAdvisor.src.Core.Yearly.PaperKeys.Button), 24f, 4f, 320f, 56f, 30, host.OpenPaper);
            }
        }

        private static double? Last(double?[] series) => series.Length > 0 ? series[series.Length - 1] : null;

        private void Finance(RectTransform rows, float width, FinanceSnapshot f)
        {
            Heading(rows, width, host.Text.Get(TextKeys.CityFinanceTitle));
            // 1.3.0: no verdict and no monthly balance from a load until the game confirms the balance at the first new month.
            if (!f.Provisional)
            {
                Verdict(rows, width, f);
            }

            FinanceVerdict verdict = FinanceView.Verdict(f);
            Mood cashMood = verdict == FinanceVerdict.Surplus ? Mood.Good : verdict == FinanceVerdict.Deficit ? Mood.Fair : Mood.Bad;
            TrendDirection flowDirection = f.Provisional ? TrendDirection.Unknown : f.MonthlyCashFlow > 0 ? TrendDirection.Up : f.MonthlyCashFlow < 0 ? TrendDirection.Down : TrendDirection.Flat;
            Mood flowMood = f.MonthlyCashFlow >= 0 ? Mood.Good : Mood.Bad;
            Row(rows, width, host.Text.Get(TextKeys.CityBalance), Money(f.Balance), "city.cash", TextKeys.HelpCityCash, cashMood, flowDirection, Trend.MoodOf(flowDirection, true));
            string flow = Money(f.MonthlyCashFlow);
            CityTrends trends = host.Report?.Trends ?? CityTrends.None;
            string note = "\n\n" + host.Text.Get(TextKeys.HelpCityTrendNote, trends.HasMoney ? trends.Span : 3);
            TrendDirection flowArrow = trends.HasMoney && trends.FlowChange.HasValue
                ? Trend.Of(trends.FlowChange, Math.Max(1.0, 0.01 * Math.Abs(f.MonthlyCashFlow))) : TrendDirection.Unknown;
            if (!f.Provisional)
            {
            Row(rows, width, host.Text.Get(TextKeys.CityCashFlow), f.MonthlyCashFlow >= 0 ? ServicePanel.Green("<b>" + flow + "</b>") : Colored("<b>" + flow + "</b>", Palette.InkRed),
                "city.flow", TextKeys.HelpCityFlow, flowMood, flowArrow, Trend.MoodOf(flowArrow, true), after: flowArrow == TrendDirection.Unknown ? null
                    : host.Text.Get(TextKeys.CityTrendN, SignedMoney(trends.FlowChange.Value), trends.Span),
                helpBody: host.Text.Get(TextKeys.HelpCityFlow) + note);
            }
            TrendDirection taxArrow = trends.HasMoney && trends.TaxChangePercent.HasValue ? Trend.Of(trends.TaxChangePercent, 0.5) : TrendDirection.Unknown;
            Row(rows, width, host.Text.Get(TextKeys.CityTaxRevenue), Money(f.TaxRevenue), "city.tax", TextKeys.HelpCityTax, Mood.Neutral,
                taxArrow, Trend.MoodOf(taxArrow, true), after: taxArrow == TrendDirection.Unknown ? null
                    : host.Text.Get(TextKeys.CityTrendN, SignedPercent(trends.TaxChangePercent.Value), trends.Span),
                helpBody: host.Text.Get(TextKeys.HelpCityTax) + note);
            TrendDirection costArrow = trends.HasMoney && trends.CostChangePercent.HasValue ? Trend.Of(trends.CostChangePercent, 0.5) : TrendDirection.Unknown;
            Row(rows, width, host.Text.Get(TextKeys.CityServiceCosts), Money(f.ServiceCosts), "city.costs", TextKeys.HelpCityCosts, Mood.Neutral,
                costArrow, Trend.MoodOf(costArrow, false), after: costArrow == TrendDirection.Unknown ? null
                    : host.Text.Get(TextKeys.CityTrendN, SignedPercent(trends.CostChangePercent.Value), trends.Span),
                helpBody: host.Text.Get(TextKeys.HelpCityCosts) + note);

            TrendDirection debtDirection = Trend.Of(f.DebtTrend12, 0.05);
            Row(rows, width, host.Text.Get(TextKeys.CityDebt), f.DebtToGdp.HasValue
                ? host.Text.Get(TextKeys.CityDebtValue, Money(f.DebtTotal), Rounding.Whole((float)f.DebtToGdp.Value))
                : Money(f.DebtTotal), "city.debt", TextKeys.HelpCityDebt, FinanceView.DebtLevel(f), debtDirection, Trend.MoodOf(debtDirection, false));
            float? debtShare = FinanceView.DebtShareOfLimit(f);
            Row(rows, width, host.Text.Get(TextKeys.CityDebtLimit), f.DebtReady ? Money(f.DebtLimit) : ServicePanel.Muted(host.Text.Get(TextKeys.CityReading)), "city.limit", TextKeys.HelpCityLimit, Mood.Neutral,
                bar: debtShare, barColour: MoodColour(FinanceView.DebtLevel(f)));
            string loan = f.AutoLoan ? Money(f.AutoLoanRoom) : ServicePanel.Muted(host.Text.Get(TextKeys.CityLoanOff));
            if (!f.AutoLoan && f.MonthlyCashFlow < 0)
            {
                loan = ServicePanel.Amber(host.Text.Get(TextKeys.CityLoanOff));
            }
            Row(rows, width, host.Text.Get(TextKeys.CityLoanRoom), loan, "city.loan", TextKeys.HelpCityLoan, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityRepayment), host.Text.Get(TextKeys.CityRepaymentValue, Money(f.DebtPayment), f.DebtRepaymentRate),
                "city.repayment", TextKeys.HelpCityRepayment, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityInterest), Money(f.DebtInterest), "city.interest", TextKeys.HelpCityInterest, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityReserves), Money(f.Reserves), "city.reserves", TextKeys.HelpCityReserves, Mood.Neutral);
            Row(rows, width, host.Text.Get(TextKeys.CityInflation), host.Text.Get(TextKeys.CityInflationValue,
                f.InflationRate.ToString("0.0", host.Text.Culture), Money(f.InflationLoss)), "city.inflation", TextKeys.HelpCityInflation, Mood.Neutral);

            Heading(rows, width, host.Text.Get(TextKeys.CitySpendTitle), null, "city.spending", TextKeys.HelpCitySpending);
            foreach (SpendLine line in f.Spending)
            {
                Category category = line.Group == SpendGroup.Parks ? Category.Nature : CategoryOf(line.Group);
                string name = line.Group == SpendGroup.Parks
                    ? host.Text.Get(TextKeys.CitySpendParks)
                    : host.Text.Get(ProblemKeys.CategoryName(category));
                // The tickets of the buses can make the transport cost negative (game build of 2026-12-24): no share then.
                float share = f.ServiceCosts > 0 && line.Amount > 0 ? (float)(line.Amount / f.ServiceCosts) : 0f;
                PairText(rows, width, name, Money(line.Amount), null, share, Palette.ForCategory(category));
            }

            Heading(rows, width, host.Text.Get(TextKeys.CityTaxTitle), null, "city.taxes", TextKeys.HelpCityTaxes);
            foreach (TaxLine tax in f.Taxes)
            {
                string value = host.Text.Get(TextKeys.CityTaxValue, Rounding.Whole(tax.Rate), Money(tax.Income));
                bool nobody = tax.Rate > 0f && tax.Income <= 0f;
                PairText(rows, width, host.Text.Get(TaxKey(tax.Class)), value, nobody ? host.Text.Get(TextKeys.CityTaxNobody) : null,
                    FinanceView.TaxShare(f, tax), Palette.ActiveButton);
            }
            // 1.9.0 B: the land tax, after the nine classes. Its share is of all the taxes shown. No advice in 1.9.0.
            if (f.LandTax != null)
            {
                double all = f.Taxes.Sum(t => (double)t.Income) + Math.Max(0.0, f.LandTax.Income);
                float landShare = all > 0.0 && f.LandTax.Income > 0.0 ? (float)(f.LandTax.Income / all) : 0f;
                string landRate = host.Text.Get(TextKeys.CityTaxLandRate, host.MoneyCents(f.LandTax.Rate));   // Under the income: both in one line do not fit
                PairText(rows, width, host.Text.Get(TextKeys.CityTaxLand), Money(f.LandTax.Income), landRate, landShare, Palette.ActiveButton);
                // 2.7.0 G2: the money per 0.1 step (from the lot tiles, not from the income), and above neutral what the rate does.
                if (LandTaxMath.ShowFigures && LandTaxMath.PerStep(f.LandTax) is double step && f.LandTax.Rate < LandTaxMath.Max - 0.001f)
                {
                    Line(rows, width, ServicePanel.Muted(host.Text.Get(TextKeys.CityTaxLandStep, host.MoneyCents((float)step))));
                }
                if (LandTaxMath.AboveNeutral(f.LandTax))   // rev 1: with or without the tiles
                {
                    Line(rows, width, ServicePanel.Muted(host.Text.Get(TextKeys.CityTaxLandAbove, host.MoneyCents(LandTaxMath.Neutral))));
                }
            }
        }

        /// <summary>The first card of the finances: a sentence on whether the city earns or loses money, then how much the taxes cover.</summary>
        private void Verdict(RectTransform rows, float width, FinanceSnapshot f)
        {
            FinanceVerdict verdict = FinanceView.Verdict(f);
            int months = FinanceMath.MonthsOfCash(f) ?? 0;
            string sentence;
            Color colour;
            Sprite sprite;
            // 2.7.0 rev 1: the other mods' money covers the deficit: a deficit with no months, and the money of the mods after it.
            bool covered = !f.IsBankrupt && FinanceMath.CoveredByOtherMods(f);
            if (covered)
            {
                sentence = host.Text.Get(TextKeys.FinanceNegativeTitle, Money(-f.MonthlyCashFlow)) + " " + host.Text.Get(TextKeys.FinanceCovered, Money(f.OtherModsIncome));
                colour = Palette.ChipWarning;
                sprite = UiSprites.ArrowDown;
                verdict = FinanceVerdict.Deficit;
            }
            else
            switch (verdict)
            {
                case FinanceVerdict.Surplus:
                    sentence = host.Text.Get(TextKeys.CityVerdictSurplus, Money(f.MonthlyCashFlow));
                    colour = Palette.InkGreen;
                    sprite = UiSprites.ArrowUp;
                    break;
                case FinanceVerdict.Deficit:
                    sentence = host.Text.Get(MonthKeys.Of(TextKeys.CityVerdictDeficit, months), Money(-f.MonthlyCashFlow), months);
                    colour = Palette.ChipWarning;
                    sprite = UiSprites.ArrowDown;
                    break;
                default:
                    sentence = host.Text.Get(MonthKeys.Of(TextKeys.CityVerdictUrgent, months), months);
                    colour = Palette.InkRed;
                    sprite = UiSprites.ArrowDown;
                    break;
            }
            if (!covered && !f.IsBankrupt && verdict != FinanceVerdict.Surplus && f.OtherModsIncome > 0.0)
            {
                sentence += " " + host.Text.Get(TextKeys.FinanceWithBenefit, Money(f.OtherModsIncome));   // 2.7.0 rev 1
            }

            int? cover = FinanceView.TaxCover(f);
            string coverText = cover.HasValue ? ServicePanel.Muted(host.Text.Get(TextKeys.CityTaxCover, cover.Value)) : null;
            float textWidth = width - 76f - 80f;
            string bold = "<b>" + sentence + "</b>";
            float sentenceHeight = measure(bold, textWidth, 30);
            float coverHeight = coverText != null ? measure(coverText, textWidth, 27) : 0f;

            // How the monthly balance is made (taxes minus services, debt payment, interest, inflation, fund).
            (double taxes, double payment, double interest, double inflation, double fund) = FinanceMath.Parts(f);
            string partsText = ServicePanel.Muted(host.Text.Get(TextKeys.CityVerdictParts, SignedMoney(taxes), SignedMoney(payment),
                SignedMoney(interest), SignedMoney(inflation), SignedMoney(fund)));
            float partsHeight = measure(partsText, textWidth, 27);
            float height = 16f + sentenceHeight + (coverText != null ? 8f + coverHeight : 0f) + 8f + partsHeight + 14f;

            RectTransform card = PlainRow(rows, width, height, 8f);
            _ = ServicePanel.Box(card, 0f, 0f, 10f, height, colour);
            _ = ServicePanel.Box(card, 28f, 14f, 28f, 28f, colour, null, sprite);
            _ = Para(card, bold, 76f, 14f, textWidth, 30, sentenceHeight);
            if (coverText != null)
            {
                _ = Para(card, coverText, 76f, 14f + sentenceHeight + 8f, textWidth, 27, coverHeight);
            }
            _ = Para(card, partsText, 76f, 14f + sentenceHeight + 8f + (coverText != null ? coverHeight + 8f : 0f), textWidth, 27, partsHeight);
            Help(card, "city.verdict", TextKeys.HelpCityVerdict, width - HelpX, 14f);
        }

        private string SignedPercent(double value) => (value >= 0.0 ? "+" : "−") + Math.Abs(value).ToString("0.0", host.Text.Culture) + "%";

        private string SignedMoney(double value) => (value >= 0.0 ? "+" : string.Empty) + Money(value);

        private static Category CategoryOf(SpendGroup group)
        {
            switch (group)
            {
                case SpendGroup.Education: return Category.Education;
                case SpendGroup.Health: return Category.Health;
                case SpendGroup.Security: return Category.Security;
                case SpendGroup.Energy: return Category.Energy;
                case SpendGroup.Water: return Category.Water;
                case SpendGroup.Waste: return Category.Waste;
                default: return Category.Transport;
            }
        }

        private static string TaxKey(TaxClass taxClass)
        {
            switch (taxClass)
            {
                case TaxClass.LowIncome: return TextKeys.CityTaxLowIncome;
                case TaxClass.MiddleIncome: return TextKeys.CityTaxMiddleIncome;
                case TaxClass.HighIncome: return TextKeys.CityTaxHighIncome;
                case TaxClass.BasicRetail: return TextKeys.CityTaxBasicRetail;
                case TaxClass.AdvancedRetail: return TextKeys.CityTaxAdvancedRetail;
                case TaxClass.BasicOffice: return TextKeys.CityTaxBasicOffice;
                case TaxClass.AdvancedOffice: return TextKeys.CityTaxAdvancedOffice;
                case TaxClass.BasicIndustry: return TextKeys.CityTaxBasicIndustry;
                default: return TextKeys.CityTaxAdvancedIndustry;
            }
        }

        // ---- Demand ----

        /// <summary>
        /// The demand in plain words: the homes, then the businesses. Each class has its signed value, a bar from its minimum to its
        /// maximum with a mark at zero, and its state sentence (with the direction after it).
        /// </summary>
        private void Demand(RectTransform rows, float width, DemandSnapshot demand)
        {
            // G-03: the game has not set the caps yet (a new city): no rows.
            List<DemandLine> shown = demand.Lines.Where(l => l.Max > 0f).ToList();
            if (shown.Count == 0)
            {
                return;
            }

            Heading(rows, width, host.Text.Get(TextKeys.CityDemandTitle), null, "city.demand", TextKeys.HelpCityDemand);
            Heading(rows, width, host.Text.Get(TextKeys.CityDemandHomes));
            foreach (DemandLine line in shown.Where(l => DemandSnapshot.IsHome(l.Class)))
            {
                DemandRow(rows, width, demand, line);
            }
            Heading(rows, width, host.Text.Get(TextKeys.CityDemandBusiness));
            foreach (DemandLine line in shown.Where(l => !DemandSnapshot.IsHome(l.Class)))
            {
                DemandRow(rows, width, demand, line);
            }
        }

        /// <summary>One class: the mood stripe, the name, the signed value and the bar on the first line; the state sentence below.</summary>
        private void DemandRow(RectTransform rows, float width, DemandSnapshot demand, DemandLine line)
        {
            DemandState state = DemandMath.StateOf(line);
            Mood mood = DemandMood(state);
            bool zone = CanZone(line);
            float textWidth = width - 24f - 80f - (zone ? ZoneButtonLoss : 0f);
            string sentence = ServicePanel.Muted(DemandText.Resolve(host.Text, DemandText.Sentence(demand, line)));
            float sentenceHeight = Mathf.Max(36f, measure(sentence, textWidth, 26));
            float cardHeight = 52f + sentenceHeight + 8f;

            RectTransform row = SGModUIResources.AddRow(rows, cardHeight + 6f);
            RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, cardHeight, Color.clear).transform;
            _ = Ui.Divider(card, 0f, 0f, width);
            // With the outlook (P2) the chip has the colour of the row: the bar and the number are neutral.
            ClassLine outlook = OutlookOf(line.Class);
            _ = ServicePanel.Box(card, 0f, 0f, 6f, cardHeight, outlook != null || state == DemandState.Balance ? Palette.Track : MoodColour(mood));
            _ = ServicePanel.Text(card, host.Text.Get(DemandText.ClassKey(line.Class)), 24, 8, 460, 40, 29);
            int whole = Rounding.Whole(line.Demand);
            string value = whole > 0 ? "+" + whole.ToString("N0", host.Text.Culture)
                : whole < 0 ? "\u2212" + (-whole).ToString("N0", host.Text.Culture) : "0";
            _ = ServicePanel.Text(card, Colored("<b>" + value + "</b>", outlook != null ? Palette.Ink : MoodInk(mood)), 500, 8, 110, 40, 31);
            DemandBar(card, 620f, 22f, 190f, 14f, line, MoodColour(mood));
            _ = Para(card, sentence, 24f, 52f, textWidth, 26, sentenceHeight);
            if (zone)
            {
                ZoneButton(card, width, line.Class);
            }
            if (outlook != null)
            {
                OutlookButton(rows, row, card, width, outlook);
            }
            if (zone && host.OpenZone == line.Class)
            {
                ZoneBlock(rows, width, line.Class);
            }
        }

        // ---- Where to zone (2.6.0 C) ----

        /// <summary>The sentence gives up this much width when the button is there (the button and its gap).</summary>
        private const float ZoneButtonLoss = 220f;   // CD3m: more room for "Show where" and "Hide places"
        private const float ZoneButtonWidth = 200f;

        /// <summary>CD3g: the class of the open block and the highest height it has had. The block keeps that height while it is open.</summary>
        private TaxClass? zoneHeightOf;
        private float zoneHeight;

        /// <summary>The button shows for a class with a demand of 1 or more, when the map and the lot members are in the game.</summary>
        private bool CanZone(DemandLine line) =>
            host.Contract != null && host.Contract.ZoneMap && host.Contract.LotCheck && Rounding.Whole(line.Demand) >= 1;

        /// <summary>"Show where" in the second line of a demand row, on the right. "Hide" while the class is open.</summary>
        private void ZoneButton(RectTransform card, float width, TaxClass c)
        {
            bool open = host.OpenZone == c;
            string label = host.Text.Get(open ? TextKeys.ZoneHide : Zoning.LotCheckKeys.ZoneShow);   // CD3i: not "Hide", which the outlook button has
            _ = ServicePanel.MakeButton(card, label, width - 12f - ZoneButtonWidth, 52f, ZoneButtonWidth, 44f, 28,
                () => { zoneHeightOf = null; host.ToggleZone(c); }, open);   // CD3g: a new open block starts with its reserved height
        }

        /// <summary>
        /// The places of a class, in the order of the answer: a line while it reads, the reason when there is no place (lots first,
        /// or no land), then up to five places with a button "Go". The last line says what the game decides.
        /// </summary>
        private void ZoneBlock(RectTransform rows, float width, TaxClass c)
        {
            const float pad = 24f;
            const int size = 28;
            const float placeHeight = 56f;
            float textWidth = width - (2f * pad) - 60f;   // Room for the (?)
            Zoning.ZoneAnswer answer = host.ZoneOf(c);
            List<Zoning.ZoneRow> model = Zoning.ZoneBlockModel.Rows(answer).ToList();
            if (model.Count == 0)
            {
                model.Add(new Zoning.ZoneRow(Zoning.ZoneRowKind.Reading));
            }

            // A place is a chip and a button; every other row is a line of text.
            var texts = new List<string>();
            var heights = new List<float>();
            float placeWidth = width - (2f * pad) - 52f - 140f;   // Room for the chip, and for "Go" on the right
            foreach (Zoning.ZoneRow row in model)
            {
                if (row.Kind == Zoning.ZoneRowKind.Place)
                {
                    string placeText = ZonePlaceText(row, answer);
                    texts.Add(placeText);
                    heights.Add(Mathf.Max(placeHeight, measure(placeText, placeWidth, size)));
                }
                else
                {
                    string text = ZoneRowText(row, answer, c);
                    texts.Add(text);
                    heights.Add(measure(text, textWidth, size));
                }
            }
            bool hasPlaces = model.Any(r => r.Kind == Zoning.ZoneRowKind.Place);
            string note = hasPlaces ? host.Text.Get(Zoning.LotCheckKeys.BlockNote) : null;
            float noteHeight = note == null ? 0f : measure(note, textWidth, size);

            // CD3g: "Best places (N)" over the places, as the boceto.
            bool hasTitle = model.Any(r => r.Kind == Zoning.ZoneRowKind.Place);
            string title = hasTitle ? "<b>" + host.Text.Get(Zoning.LotCheckKeys.BlockTitle, model.Count(r => r.Kind == Zoning.ZoneRowKind.Place)) + "</b>" : null;
            float titleHeight = title == null ? 0f : measure(title, textWidth, size) + 8f;
            float measured = (2f * 16f) + titleHeight + heights.Sum() + ((model.Count - 1) * 8f) + (note == null ? 0f : noteHeight + 8f);
            // CD3i: the block is never shorter than five places with the longest reasons, so reading does not move the rows below it.
            // It also keeps the highest height it has had while it is open.
            float reserved = ZoneFullHeight(textWidth, placeWidth);
            if (zoneHeightOf != c)
            {
                zoneHeightOf = c;
                zoneHeight = 0f;
            }
            float height = Mathf.Max(Mathf.Max(zoneHeight, reserved), measured);
            zoneHeight = height;
            RectTransform row0 = SGModUIResources.AddRow(rows, height + 8f);
            RectTransform box = (RectTransform)ServicePanel.BorderedBox(row0, 0f, 0f, width, height, Palette.ListBackground, Palette.Border).transform;
            float y = 16f;
            if (title != null)
            {
                _ = Para(box, title, pad, y, textWidth, size, titleHeight - 8f);
                y += titleHeight;
            }
            for (int i = 0; i < model.Count; i++)
            {
                if (model[i].Kind == Zoning.ZoneRowKind.Place)
                {
                    ZonePlaceRow(box, width, y, model[i], texts[i], heights[i], c);
                }
                else
                {
                    _ = Para(box, texts[i], pad, y, textWidth, size, heights[i]);
                }
                y += heights[i] + 8f;
            }
            if (note != null)
            {
                _ = Para(box, ServicePanel.Muted(note), pad, y, textWidth, size, noteHeight);
            }
        }

        /// <summary>
        /// CD3i: the height of a full block: the title, five places of a head and two reason lines each, and the note.
        /// A place with more reasons grows the block once, and it keeps that height while open.
        /// </summary>
        private float ZoneFullHeight(float textWidth, float placeWidth)
        {
            const int size = 28;
            const float placeHeight = 56f;
            // CD3j: the head line and two reasons, one line each (a realistic reason: "✓ Clean air and calm: 94 of 100").
            const string reason = "\u2713 Clean air and calm: 94 of 100";
            string worst = "<b>" + host.Text.Get(Zoning.LotCheckKeys.BlockPlace, 5) + "</b>  " + host.Text.Get(Zoning.LotCheckKeys.BlockOk)
                + "\n" + reason + "\n" + reason;
            float place = Mathf.Max(placeHeight, measure(worst, placeWidth, size));
            float titleHeight = measure("<b>" + host.Text.Get(Zoning.LotCheckKeys.BlockTitle, 5) + "</b>", textWidth, size) + 8f;
            float noteHeight = measure(host.Text.Get(Zoning.LotCheckKeys.BlockNote), textWidth, size) + 8f;
            return (2f * 16f) + titleHeight + (5f * place) + (4f * 8f) + noteHeight;
        }

        /// <summary>The text of a row that is not a place: the reading line, the reason, or the lots to fix first.</summary>
        private string ZoneRowText(Zoning.ZoneRow row, Zoning.ZoneAnswer answer, TaxClass c)
        {
            switch (row.Kind)
            {
                case Zoning.ZoneRowKind.FixLots:
                    return Zoning.ZoneAdvice.EmptyLine(row.EmptyLots, host.Text.Get(DemandText.ClassKey(c)), answer.Cause, host.Text);
                case Zoning.ZoneRowKind.MissingLand:
                    return host.Text.Get(Zoning.LotCheckKeys.BlockMissingLand);
                case Zoning.ZoneRowKind.MissingFreeLand:
                    return host.Text.Get(Zoning.LotCheckKeys.BlockMissingFree);
                case Zoning.ZoneRowKind.Failed:
                    return host.Text.Get(Zoning.LotCheckKeys.BlockFailed);
                default:
                    // CD3m: while the game is paused the read waits for the game: say so, not "Looking for places" for ever.
                    return host.ZoneWaitsForGame ? host.Text.Get(TextKeys.ZoneWaitGame) : host.Text.Get(Zoning.LotCheckKeys.BlockReading);
            }
        }

        /// <summary>The numbers and texts of a reason line: a text reference is the game's text of that key (2.6.0 C).</summary>
        private object[] ZoneArgs(object[] args) =>
            (args ?? new object[0]).Select(a => a is CityAdvisor.src.Core.Advising.TextRef r ? (object)host.Text.Get(r.Key) : a).ToArray();

        /// <summary>The text of a place: its number and its word, then one line per reason (for: a check, against: a "!").</summary>
        private string ZonePlaceText(Zoning.ZoneRow row, Zoning.ZoneAnswer answer)
        {
            string text = "<b>" + host.Text.Get(Zoning.LotCheckKeys.BlockPlace, row.Number) + "</b>  "
                + host.Text.Get(row.Warning ? Zoning.LotCheckKeys.BlockWarn : Zoning.LotCheckKeys.BlockOk);
            if (answer == null || row.Number < 1 || row.Number > answer.Places.Count)
            {
                return text;
            }
            foreach (Zoning.ZoneReasonLine line in Zoning.ZoneReasonText.LinesOf(answer.Places[row.Number - 1]))
            {
                text += "\n" + (line.Against ? "! " : "\u2713 ") + host.Text.Get(line.Key, ZoneArgs(line.Args));
            }
            return text;
        }

        /// <summary>One place: a green check or a yellow "!" (the colour is not the only sign), its text, and "Go" on the right.</summary>
        private void ZonePlaceRow(RectTransform box, float width, float y, Zoning.ZoneRow place, string text, float height, TaxClass c)
        {
            const float pad = 24f;
            if (pickedZone == c && pickedPlace == place.Number)
            {
                // CD3h: the outline of the chosen place, as the boceto.
                // CD3k: the fill is the list's own colour. A clear fill let the outer box (the border colour) show through and hid the text.
                _ = ServicePanel.BorderedBox(box, pad - 12f, y, width - (2f * pad) + 24f, height + 8f, Palette.ListBackground, Palette.Accent);
            }
            Severity level = place.Warning ? Severity.Warning : Severity.Ok;
            Image chip = ServicePanel.Box(box, pad, y + 8f, 40f, 40f, Palette.ChipOf(level));
            chip.preserveAspect = false;
            TMPro.TextMeshProUGUI mark = ServicePanel.Text((RectTransform)chip.transform, place.Warning ? "<b>!</b>" : "<b>\u2713</b>",
                0, 0, 40, 40, 28, TMPro.TextAlignmentOptions.Center);
            mark.color = Palette.ChipInkOf(level);
            _ = Para(box, text, pad + 52f, y, width - (2f * pad) - 52f - 140f, 28, height);
            int number = place.Number;
            _ = ServicePanel.MakeButton(box, host.Text.Get(TextKeys.ActionGo), width - pad - 130f, y + 8f, 130f, 40f, 26, () =>
            {
                pickedZone = c;
                pickedPlace = number;
                host.GoToZone(number);
                refresh?.Invoke();
            }, false);
        }

        // ---- The outlook of a home class (P2) ----

        private ClassLine OutlookOf(TaxClass taxClass)
        {
            HomeClass? home = WealthText.HomeOf(taxClass);
            return home.HasValue ? host.Classes?.FirstOrDefault(c => c.Class == home.Value) : null;
        }

        /// <summary>The state chip and the button of a class row, and under it the outlook when it is open.</summary>
        private void OutlookButton(RectTransform rows, RectTransform row, RectTransform card, float width, ClassLine line)
        {
            const float buttonWidth = 170f;
            string key = ClassKey(line.Class);
            bool open = isOpen != null && isOpen(key);
            if (ScrollToGoal != null && ScrollToGoal == key)
            {
                GoalRow = row;
            }

            float buttonX = width - 12f - buttonWidth;
            _ = ServicePanel.MakeButton(card, host.Text.Get(open ? TextKeys.ActionHide : WealthKeys.ClassOutlook), buttonX, 5f, buttonWidth, 44f, 28,
                () => toggle?.Invoke(key), open);

            // The chip ends before the button. It grows with its word to the left, up to the end of the demand bar.
            (Severity level, string word) = line.State switch
            {
                ClassState.AbandonRisk => (Severity.Critical, WealthKeys.ClassStateAbandon),
                ClassState.DowngradeRisk => (Severity.Warning, WealthKeys.ClassStateDowngrade),
                ClassState.Falling => (Severity.Watch, WealthKeys.ClassStateFalling),
                _ => (Severity.Ok, WealthKeys.ClassStateStable),
            };
            Image chip = ServicePanel.Box(card, 840f, 7f, 200f, 40f, Palette.ChipOf(level));
            chip.preserveAspect = false;
            string label = "<b>" + host.Text.Get(word) + "</b>";
            TMPro.TextMeshProUGUI chipText = ServicePanel.Text((RectTransform)chip.transform, label, 4, 0, 192, 40, 26, TMPro.TextAlignmentOptions.Center);
            chipText.color = Palette.ChipInkOf(level);
            float right = buttonX - 12f;
            float chipWidth = Mathf.Clamp(WidthOf(chipText, label) + 32f, 200f, Mathf.Max(200f, right - 822f));
            chip.rectTransform.sizeDelta = new Vector2(chipWidth, 40f);
            chip.rectTransform.anchoredPosition = new Vector2(Mathf.Min(840f, right - chipWidth), -7f);
            chipText.rectTransform.sizeDelta = new Vector2(chipWidth - 8f, 40f);

            if (open)
            {
                OutlookBlock(rows, width, line);
            }
        }

        private void OutlookBlock(RectTransform rows, float width, ClassLine line)
        {
            const float pad = 24f;
            const int size = 30;
            float textWidth = width - (2f * pad) - 60f;   // Room for the (?)
            List<string> lines = OutlookLines(line);
            List<float> heights = lines.Select(l => measure(l, textWidth, size)).ToList();
            float height = (2f * 16f) + heights.Sum() + ((lines.Count - 1) * 8f);
            RectTransform row = SGModUIResources.AddRow(rows, height + 8f);
            RectTransform box = (RectTransform)ServicePanel.BorderedBox(row, 0f, 0f, width, height, Palette.ListBackground, Palette.Border).transform;
            float y = 16f;
            for (int i = 0; i < lines.Count; i++)
            {
                _ = Para(box, lines[i], pad, y, textWidth, size, heights[i]);
                y += heights[i] + 8f;
            }
            Help(box, "class." + line.Class, WealthKeys.ClassHelp, width - HelpX, 14f);

            if (line.State == ClassState.Stable || line.FirstToFall == null || line.FirstToFall.Count == 0)
            {
                return;
            }

            RectTransform heading = SGModUIResources.AddRow(rows, 48f);
            _ = ServicePanel.Text(heading, "<b>" + host.Text.Get(WealthKeys.ClassFirstHeading) + "</b>", 40, 8, (int)width - 60, 38, 28);
            foreach (HomeWealthInput home in line.FirstToFall.Take(5))
            {
                ServicePanel.HomeListRow(host, rows, width, home, null);
            }

            string fix = "<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b> " + host.Text.Get(WealthText.FixKey(line.Class));
            float fixHeight = measure(fix, width - 40f - pad, size);
            RectTransform fixRow = SGModUIResources.AddRow(rows, fixHeight + 16f);
            _ = Para(fixRow, fix, 40f, 4f, width - 40f - pad, size, fixHeight);
        }

        /// <summary>What the wealth of the class supports, where its demand goes, and when its homes fall.</summary>
        private List<string> OutlookLines(ClassLine line)
        {
            System.Globalization.CultureInfo culture = host.Text.Culture;
            var lines = new List<string>
            {
                host.Text.Get(WealthKeys.ClassSupported, line.Population, Rounding.Whole(line.Supported)),
                host.Text.Get(WealthKeys.ClassToward, WealthText.SignedWhole(line.Demand, culture), WealthText.SignedWhole(line.Destination, culture),
                    WealthText.Step(line.DailyStep, culture)),
            };
            if (line.State == ClassState.DowngradeRisk && line.DaysToDowngrade is float down)
            {
                lines.Add(When(down, WealthKeys.ClassDownNow, WealthKeys.ClassDownIn));
            }
            if (line.State == ClassState.AbandonRisk && line.DaysToAbandon is float abandon)
            {
                lines.Add(When(abandon, WealthKeys.ClassAbandonNow, WealthKeys.ClassAbandonIn));
            }
            if (line.Class != HomeClass.Low && line.JustifiedShare < 0.995f)
            {
                lines.Add(host.Text.Get(WealthKeys.ClassJustified, Rounding.Whole(line.JustifiedShare * 100f)));
            }
            if (line.Class == HomeClass.High)
            {
                lines.Add(host.Text.Get(WealthKeys.ClassHighNote));
            }
            return lines;

            string When(float days, string now, string later) =>
                days <= 0f ? host.Text.Get(now) : host.Text.Get(later, DemandText.Resolve(host.Text, WealthText.Duration(days)));
        }

        /// <summary>The bar of a class: the track from its minimum to its maximum, the fill from zero to its demand, and a mark at zero.</summary>
        private static void DemandBar(RectTransform parent, float x, float y, float width, float height, DemandLine line, Color colour)
        {
            float span = line.Max - line.Min;
            if (span <= 0f)
            {
                return;
            }

            _ = ServicePanel.Box(parent, x, y, width, height, Palette.Track);
            float zero = Mathf.Clamp01(-line.Min / span);
            float at = Mathf.Clamp01((line.Demand - line.Min) / span);
            float from = Mathf.Min(zero, at) * width;
            float to = Mathf.Max(zero, at) * width;
            if (to - from >= 1f)
            {
                _ = ServicePanel.Box(parent, x + from, y, to - from, height, colour);
            }
            _ = ServicePanel.Box(parent, x + (zero * width) - 1.5f, y - 4f, 3f, height + 8f, Palette.Ink);
        }

        private static Mood DemandMood(DemandState state)
        {
            switch (state)
            {
                case DemandState.Risk: return Mood.Bad;
                case DemandState.Surplus:
                case DemandState.Max: return Mood.Fair;
                case DemandState.Need: return Mood.Good;
                default: return Mood.Neutral;
            }
        }

        // ---- Pulse ----

        private void Pulse(RectTransform rows, float width, PulseSnapshot pulse)
        {
            Heading(rows, width, host.Text.Get(TextKeys.CityPulseTitle), null, "pulse", TextKeys.HelpPulse);

            // Productivity: not a score of 0 to 100 like the others, but it reads the same way.
            {
                RectTransform row = SGModUIResources.AddRow(rows, RowHeight + 10f);
                RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, RowHeight + 4f, Color.clear).transform;
                _ = Ui.Divider(card, 0f, 0f, width);
                _ = ServicePanel.Text(card, "<b>" + host.Text.Get(TextKeys.CityPulseProductivityLabel) + "</b>", 24, 8, 300, 40, 29);
                IndicatorRow(card, width, pulse.Productivity, pulse.ProductivityChange12, null, "pulse.productivity", TextKeys.HelpPulseProductivity, null);
            }

            foreach (PulseIndicator indicator in pulse.Indicators)
            {
                // Two lines: name, value, bar and trend on top; the "Improve" text on its own full-width line below.
                float cardHeight = indicator.WeakestKey != null ? 92f : 56f;
                RectTransform row = SGModUIResources.AddRow(rows, cardHeight + 6f);
                RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, cardHeight, Color.clear).transform;
                _ = Ui.Divider(card, 0f, 0f, width);
                _ = ServicePanel.Text(card, host.GameText(indicator.NameKey), 24, 8, 300, 40, 29);

                string fix = null;
                if (indicator.WeakestKey != null)
                {
                    string weakest = Rounding.Whole(indicator.WeakestValue).ToString();
                    if (indicator.WeakestValue < 40f)
                    {
                        weakest = Colored(weakest, Palette.InkRed);
                    }
                    fix = ServicePanel.Muted(host.Text.Get(TextKeys.CityPulseFix, host.GameText(indicator.WeakestKey), weakest));
                }

                // The (?) lists every part of the indicator, weakest first, after the fixed explanation.
                string body = host.Text.Get(HelpKeyOf(indicator.Variable));
                if (indicator.Parts != null && indicator.Parts.Count > 0)
                {
                    body += "\n\n" + host.Text.Get(TextKeys.CityPulseParts);
                    foreach (PulsePart part in indicator.Parts)
                    {
                        string value = Rounding.Whole(part.Value).ToString();
                        body += "\n" + host.GameText(part.Key) + " " + (part.Value < 40f ? Colored(value, Palette.InkRed) : value);
                    }
                }
                IndicatorRow(card, width, indicator.Value, indicator.Change12, fix, "pulse." + indicator.Variable, HelpKeyOf(indicator.Variable), body);
            }
        }

        /// <summary>Value, bar, arrow with the 12-month change, the optional "Improve" text and the (?) of a pulse row.</summary>
        private void IndicatorRow(RectTransform card, float width, float value, float? change12, string fix, string helpId, string helpKey, string body)
        {
            Mood band = PulseCatalog.BandOf(value);
            string text = "<b>" + Rounding.Whole(value) + "</b>";
            text = band == Mood.Good ? ServicePanel.Green(text) : band == Mood.Bad ? Colored(text, Palette.InkRed) : Colored(text, Palette.InkAmber);
            _ = ServicePanel.Text(card, text, 330, 8, 70, 40, 31);
            Bar(card, 410f, 20f, 200f, 14f, value / 100f, MoodColour(band));
            if (change12.HasValue)
            {
                TrendDirection direction = Trend.Of(change12, 0.5);
                Arrow(card, 624f, 14f, direction, Trend.MoodOf(direction, true));
                _ = ServicePanel.Text(card, ServicePanel.Muted(host.Text.Get(TextKeys.CityTrend12, Signed(change12.Value))), 654, 12, (int)width - 654 - 80, 38, 26);
            }
            if (fix != null)
            {
                _ = ServicePanel.Text(card, fix, 24, 52, (int)width - 24 - 80, 36, 26);
            }
            Help(card, helpId, helpKey, width - HelpX, 10f, body);
        }

        private static string HelpKeyOf(int variable)
        {
            switch (variable)
            {
                case 0: return TextKeys.HelpPulseEdulvl;
                case 8: return TextKeys.HelpPulseCol;
                case 14: return TextKeys.HelpPulseQol;
                case 21: return TextKeys.HelpPulseEnviron;
                case 26: return TextKeys.HelpPulseInfrast;
                default: return TextKeys.HelpPulseBcondi;
            }
        }

        // ---- Good practices ----

        /// <summary>The four good practices of a city that grows well, in the game's words. Always at the end of the tab.</summary>
        private void Practices(RectTransform rows, float width)
        {
            Heading(rows, width, host.Text.Get(TextKeys.CityPracticesTitle));
            Line(rows, width, host.Text.Get(TextKeys.CityPracticesProtect));
            Line(rows, width, host.Text.Get(TextKeys.CityPracticesRead));
            Line(rows, width, host.Text.Get(TextKeys.CityPracticesStop));
            Line(rows, width, host.Text.Get(TextKeys.CityPracticesCheck));
        }

        // ---- Rows ----

        /// <summary>A row with no background: a thin line above it. Returns the box that holds its content (a click on it goes to onClick).</summary>
        private static RectTransform PlainRow(RectTransform rows, float width, float height, float gap, Action onClick = null)
        {
            RectTransform row = SGModUIResources.AddRow(rows, height + gap);
            RectTransform card = (RectTransform)ServicePanel.Box(row, 0f, 0f, width, height, Color.clear, onClick).transform;
            _ = Ui.Divider(card, 0f, 0f, width);
            return card;
        }

        /// <summary>
        /// A section title: copper text with its line, and the (?) sign at the right when it has help. Pass a colour only for a status
        /// (all stars, a warning).
        /// </summary>
        private void Heading(RectTransform rows, float width, string text, Color? colour = null, string helpId = null, string helpKey = null)
        {
            RectTransform row = SGModUIResources.AddRow(rows, Ui.SectionTitleHeight);
            TMPro.TextMeshProUGUI label = Ui.SectionTitle(row, text, 12f, 0f, width - 24f, helpId != null ? 80f : 0f);
            if (colour.HasValue)
            {
                label.color = colour.Value;
            }
            if (helpId != null)
            {
                Help(row, helpId, helpKey, width - HelpX, 10f);
            }
        }

        /// <summary>The title of the next star, with the five stars at the right: copper for the ones won, grey for the rest.</summary>
        private void StarsHeading(RectTransform rows, float width, string text, int won)
        {
            const float starSize = 30f, starStep = 36f;
            float starsWidth = 5f * starStep;
            RectTransform row = SGModUIResources.AddRow(rows, Ui.SectionTitleHeight);
            TMPro.TextMeshProUGUI label = ServicePanel.Text(row, "<b>" + text + "</b>", 12f, 0f, (int)(width - 24f - starsWidth - 16f), 42, 30);
            label.color = Palette.TextInk(Palette.Accent);
            _ = Ui.Divider(row, 12f, Ui.SectionTitleHeight - 2f, width - 24f);
            for (int i = 0; i < 5; i++)
            {
                _ = ServicePanel.Box(row, width - 12f - starsWidth + (i * starStep), 8f, starSize, starSize, i < won ? Palette.Accent : Palette.Track,
                    null, UiSprites.Star);
            }
        }

        /// <summary>
        /// A finance row: a mood bar at the left edge, label, value, an optional arrow after the value, an optional bar of the
        /// share of the debt limit, and the (?) sign at the right.
        /// </summary>
        private void Row(RectTransform rows, float width, string label, string value, string helpId, string helpKey, Mood mood,
            TrendDirection arrow = TrendDirection.Unknown, Mood arrowMood = Mood.Neutral, float? bar = null, Color? barColour = null,
            string after = null, string helpBody = null)
        {
            RectTransform card = PlainRow(rows, width, RowHeight, 6f);
            _ = ServicePanel.Box(card, 0f, 0f, 6f, RowHeight, mood == Mood.Neutral ? Palette.Track : MoodColour(mood));
            _ = ServicePanel.Text(card, label, 24, 6, (int)LabelWidth, 40, 29);
            TMPro.TextMeshProUGUI text = ServicePanel.Text(card, value, 580, 6, (int)width - 700, 40, 29);
            if (arrow != TrendDirection.Unknown)
            {
                float arrowX = 580f + Mathf.Min(WidthOf(text, value), width - 760f) + 12f;
                Arrow(card, arrowX, 12f, arrow, arrowMood);
                if (after != null)
                {
                    _ = ServicePanel.Text(card, ServicePanel.Muted(after), arrowX + ArrowSize + 8f, 8, 330, 36, 26);
                }
            }
            if (bar.HasValue)
            {
                Bar(card, 900f, 18f, 200f, 12f, bar.Value, barColour ?? Palette.ActiveButton);
            }
            Help(card, helpId, helpKey, width - HelpX, 7f, helpBody);
        }

        private void PairText(RectTransform rows, float width, string label, string value, string note = null, float? share = null, Color? shareColour = null)
        {
            float height = RowHeight + (note != null ? 36f : 0f);
            RectTransform card = PlainRow(rows, width, height, 6f);
            _ = ServicePanel.Text(card, label, 24, 6, (int)LabelWidth, 40, 29);
            _ = ServicePanel.Text(card, value, 580, 6, share.HasValue ? 300 : (int)width - 604, 40, 29);
            if (share.HasValue)
            {
                // The % sits inside the right edge of the card; the bar takes the space between the value and the %.
                const float shareTextWidth = 100f;
                float shareTextX = width - shareTextWidth - 20f;
                float barWidth = Mathf.Max(60f, shareTextX - 16f - 900f);
                Bar(card, 900f, 17f, barWidth, 14f, share.Value, shareColour ?? Palette.ActiveButton);
                _ = ServicePanel.Text(card, ServicePanel.Muted(Rounding.Whole(share.Value * 100f) + "%"), shareTextX, 8, (int)shareTextWidth, 38, 26,
                    TMPro.TextAlignmentOptions.TopRight);
            }
            if (note != null)
            {
                _ = ServicePanel.Text(card, ServicePanel.Muted(note), 580, 44, (int)width - 604, 34, 26);
            }
        }

        /// <summary>1.6.0 §3.2 and §3.4: the "before → after" cards. Each one: title, body, notes and the next step, and a button to close it.</summary>
        private void Results(RectTransform rows, float width)
        {
            IReadOnlyList<CityAdvisor.src.Core.Results.ResultCard> cards = host.Results;
            if (cards == null)
            {
                return;
            }

            foreach (CityAdvisor.src.Core.Results.ResultCard card in cards)
            {
                var parts = new List<string> { "<b>" + ResultText(card.Title) + "</b>", ResultText(card.Body) };
                foreach (TextRef note in card.Notes)
                {
                    parts.Add(ServicePanel.Muted(ResultText(note)));
                }
                if (card.Next != null)
                {
                    parts.Add(ResultText(card.Next));
                }
                string text = string.Join("\n", parts);
                float height = measure(text, width - 48f, 28);
                RectTransform row = SGModUIResources.AddRow(rows, height + 12f);
                _ = Para(row, text, 24f, 4f, width - 48f, 28, height);

                RectTransform buttons = SGModUIResources.AddRow(rows, 40f);
                CityAdvisor.src.Core.Results.ResultCard chosen = card;
                AlertButton(buttons, host.Text.Get(CityAdvisor.src.Core.Results.ResultKeys.Dismiss), 24f, 140f, () => host.DismissResult(chosen.Kind, chosen.Key), false);
            }
        }

        /// <summary>1.6.0 §3.4: a card text in the game's language. Tax balances are shown as money.</summary>
        private string ResultText(TextRef text)
        {
            object[] args = text.Args.Select((a, i) =>
                IsMoney(text.Key, i) ? (object)Money(Convert.ToDouble(a)) : a).ToArray();
            return host.Text.Get(text.Key, args);
        }

        /// <summary>The numbers of a result card that are money: the balances of the tax and free-ticket cards, and the tickets of the next step.</summary>
        private static bool IsMoney(string key, int index) =>
            ((key == CityAdvisor.src.Core.Results.ResultKeys.Tax || key == CityAdvisor.src.Core.Results.ResultKeys.Free) && (index == 3 || index == 4))
            || (key == CityAdvisor.src.Core.Results.ResultKeys.NextFree && index == 0);

        private void Line(RectTransform rows, float width, string text)
        {
            float height = measure(text, width - 48f, 28);
            RectTransform row = SGModUIResources.AddRow(rows, height + 12f);
            _ = Para(row, text, 24f, 4f, width - 48f, 28, height);
        }

        private string Money(double value)
        {
            return host.Money((float)value);
        }

        private string Signed(float value)
        {
            return (value >= 0f ? "+" : "−") + Math.Abs(value).ToString("0.0", host.Text.Culture);
        }

        private static string Colored(string text, Color colour)
        {
            return ServicePanel.Colored(text, colour);
        }

        /// <summary>A wrapped text in full: it keeps its size and has the measured height.</summary>
        private static TMPro.TextMeshProUGUI Para(RectTransform parent, string s, float x, float y, float width, int size, float height)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(parent, s, x, y, (int)width, (int)Mathf.Ceil(height), size, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = ServicePanel.Scaled(size);
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
            return label;
        }
    }
}
