using System;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>
    /// A small card after a real fire: the result, the time of the crew and one line of advice. It stands in the middle, below the
    /// three places of the fire messages. A click closes it; the newest card replaces the one before. Not saved.
    /// </summary>
    internal sealed class FireReport
    {
        // Sizes are canvas units of the game (reference 3840 x 2160).
        private const float Top = FireMessages.TopBarHeight + MessageBoard.MaxLines * (FireMessages.LineHeight + FireMessages.LineGap) + 12f;
        private const float Width = 1400f;
        private const float Padding = 44f;
        private const float TextWidth = Width - 2f * Padding;
        private const float Edge = 20f;
        private const float TitleHeight = 64f;
        private const float LineHeight = 90f; // one line of text, or two of a long translation
        private const float StripeWidth = 12f;
        private const float LongestFrame = 0.1f; // a long frame after a load does not count as time to read

        private static readonly Color BackColor = new Color(0.08f, 0.09f, 0.11f, 0.92f);
        private static readonly Color RedColor = new Color(0.90f, 0.22f, 0.20f, 1f);
        private static readonly Color AmberColor = new Color(1f, 0.70f, 0.12f, 1f);
        private static readonly Color GreenColor = new Color(0.22f, 0.80f, 0.32f, 1f);

        private readonly RectTransform root, stripe;
        private readonly Image stripeImage;
        private readonly TextMeshProUGUI title, line, advice;
        private float left; // real seconds that the card still shows; 0: no card

        internal FireReport(OverlayCanvas canvas)
        {
            SGModUIResources kit = SGModUIResources._;
            var host = new GameObject("Fire report", typeof(RectTransform), typeof(Image), typeof(Button));
            host.transform.SetParent(canvas.Root, false);
            root = (RectTransform)host.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -Top);

            Image panel = kit.subPanel.GetComponent<Image>();
            Image back = host.GetComponent<Image>();
            back.sprite = panel.sprite;
            back.type = panel.type;
            back.color = BackColor;

            var stripeHost = new GameObject("Fire report stripe", typeof(RectTransform), typeof(Image));
            stripeHost.transform.SetParent(root, false);
            stripe = (RectTransform)stripeHost.transform;
            stripe.anchorMin = stripe.anchorMax = stripe.pivot = new Vector2(0f, 0f);
            stripe.anchoredPosition = Vector2.zero;
            stripeImage = stripeHost.GetComponent<Image>();
            stripeImage.raycastTarget = false; // a click on the bar still reaches the card's button

            title = Label(kit, Edge, TitleHeight, 44f, false);
            line = Label(kit, Edge + TitleHeight, LineHeight, 36f, false);
            advice = Label(kit, Edge + TitleHeight + LineHeight, LineHeight, 34f, true);
            host.GetComponent<Button>().onClick.AddListener(() => ModLog.Try("Fire report", Close));
            host.SetActive(false);
        }

        /// <summary>A fire ended. Called after it is in the history of the city.</summary>
        internal void OnEnded(FireRunner runner, ActiveFire fire, FireOutcome outcome)
        {
            // The card is off unless the player turns it on. A small fire needs no crew.
            if (!Settings.Current.fireReport || fire.Drill || fire.Level == FireLevel.Small) return;
            MessageMode mode = Settings.Current.messages;
            ReportResult result = ReportCard.Result(outcome, fire.Damage);
            if (!ReportCard.Shows(mode == MessageMode.None, mode == MessageMode.LossesOnly, result)) return;
            var events = runner.State.History.Events;
            if (events.Count == 0) return;

            string kind = Texts.Get(SafetyPanel.KindKey(events[0].Kind));
            Explanation? why = ReportCard.Reason(result, fire.NoCover, fire.AllBusy, fire.Arrival, fire.Control, fire.Limit,
                City.QualityOfStation(fire.StationLot));

            title.text = Texts.Get(TitleKey(result), kind);
            if (fire.NoCover != NoCover.None && why.HasValue) line.text = Texts.Get(ReasonCard.WhyKey(why.Value));
            else
            {
                string key = ReportCard.Arrived(fire.Elapsed, fire.Arrival) ? "fd_report_times" : "fd_report_late";
                line.text = Texts.Get(key, (int)Math.Round(fire.Arrival), (int)Math.Round(fire.Limit));
            }
            string fix = why.HasValue ? ReasonCard.AdviceKey(why.Value.Reason) : null;
            advice.text = fix == null ? "" : Texts.Get(fix);

            float height = 2f * Edge + TitleHeight + LineHeight * (fix == null ? 1f : 2f);
            root.sizeDelta = new Vector2(Width, height);
            stripe.sizeDelta = new Vector2(StripeWidth, height);
            stripeImage.color = result == ReportResult.Saved ? GreenColor : result == ReportResult.Lost ? RedColor : AmberColor;
            left = (float)ReportCard.Seconds;
        }

        /// <summary>Each frame. The card waits while the player has a menu, a tool or a window of the game open.</summary>
        internal void Tick()
        {
            if (left <= 0f) return;
            if (!Settings.Current.fireReport || Settings.Current.messages == MessageMode.None)
            {
                Close();
                return;
            }
            bool visible = GameScreen.Now().Equals(GameScreen.City) && MainInterface._.uiCanvas.enabled;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;

            left -= Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            if (left <= 0f) Close();
        }

        private void Close()
        {
            left = 0f;
            root.gameObject.SetActive(false);
        }

        private static string TitleKey(ReportResult result)
        {
            switch (result)
            {
                case ReportResult.Saved: return "fd_report_saved";
                case ReportResult.Lost: return "fd_report_lost";
                default: return "fd_report_damaged";
            }
        }

        private TextMeshProUGUI Label(SGModUIResources kit, float top, float height, float size, bool soft)
        {
            TextMeshProUGUI text = kit.CreateLabel(root, "", Padding, top, TextWidth, height, size, TextAlignmentOptions.Left, true);
            Texts.Fit(text, soft);
            text.raycastTarget = false; // the click is for the card
            return text;
        }
    }
}
