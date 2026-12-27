using System;
using System.Collections.Generic;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>
    /// Lines below the top bar. The rules (how long a line stays, when a new one may show, how many at once) are in
    /// MessageBoard. This class sets the texts and the look, and a click moves the camera to the fire and closes the line.
    /// </summary>
    internal sealed class FireMessages
    {
        // Sizes are canvas units of the game (reference 3840 x 2160).
        internal const float TopBarHeight = 200f;
        internal const float LineHeight = 64f;
        internal const float LineGap = 12f;
        private const float IconSize = 44f;
        private const float TextSize = 30f;
        private const float TextStart = 76f;
        private const float TextEnd = 32f;
        private const float LongestText = 1800f;
        private const float StripeWidth = 10f;
        private const float LongestFrame = 0.1f; // a long frame (a load, a pause) does not count as time

        // A new line flashes once, then stays still.
        private const float FlashSeconds = 1.5f;
        private const float PulsesPerFlash = 1f;

        private static readonly Color BackColor = new Color(0.08f, 0.09f, 0.11f, 0.92f);
        private static readonly Color FlashBackColor = new Color(0.22f, 0.24f, 0.28f, 0.92f);
        private static readonly Color RedColor = new Color(0.90f, 0.22f, 0.20f, 1f);
        private static readonly Color AmberColor = new Color(1f, 0.70f, 0.12f, 1f);
        private static readonly Color GreenColor = new Color(0.22f, 0.80f, 0.32f, 1f);

        private readonly MessageBoard board = new MessageBoard();
        private readonly Line[] lines = new Line[MessageBoard.MaxLines];

        // The lines that are shown, with the time they were first shown. A line that is only rebound or changes to
        // its result keeps its entry, so it does not flash again.
        private readonly List<Shown> shown = new List<Shown>(MessageBoard.MaxLines);

        // The clock of the board. It runs only while the city is on screen, so a line waits while a window, menu or tool is open.
        private double clock;
        private bool onScreen;

        internal FireMessages(OverlayCanvas canvas)
        {
            for (int i = 0; i < lines.Length; i++) lines[i] = NewLine(canvas, i);
        }

        internal void OnStarted(ActiveFire fire)
        {
            if (Settings.Current.messages == MessageMode.None) return;
            if (Settings.Current.messages == MessageMode.LossesOnly && fire.WillBeSaved && !fire.Drill) return;
            if (fire.Level == FireLevel.Small) return;
            board.Start(fire, StartKey(fire), clock);
        }

        internal void OnEnded(ActiveFire fire, FireOutcome outcome)
        {
            if (Settings.Current.messages == MessageMode.None) return;
            // The player asked for the drill, so its two messages come with "Only losses" too.
            if (Settings.Current.messages == MessageMode.LossesOnly && outcome == FireOutcome.Saved && !fire.Drill) return;
            board.End(fire, EndKey(fire, outcome), clock);
        }

        /// <summary>Each frame.</summary>
        internal void Tick(ICollection<ActiveFire> active)
        {
            // NowWithoutMaps: the lines stay while the safety map or its panel is open, and hide with a window, menu or tool.
            onScreen = GameScreen.NowWithoutMaps().Equals(GameScreen.City) && MainInterface._.uiCanvas.enabled;
            if (onScreen) clock += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            if (Settings.Current.messages == MessageMode.None) board.Clear();
            board.Tick(clock, active);
            Bind();
            ShowOrHide();
            try
            {
                Animate();
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire message look", ex);
                ResetLook();
            }
        }

        private static string EndKey(ActiveFire fire, FireOutcome outcome)
        {
            if (fire.Drill) return "fd_drill_end";
            switch (outcome)
            {
                case FireOutcome.Saved: return fire.Damage < Damage.Light ? "fd_msg_saved" : "fd_msg_damaged";
                case FireOutcome.Damaged: return "fd_msg_damaged";
                default: return "fd_msg_lost";
            }
        }

        private static string StartKey(ActiveFire fire)
        {
            if (fire.Drill) return "fd_drill_start";
            if (fire.AllBusy) return "fd_msg_busy";
            if (fire.WillBeSaved)
            {
                if (fire.Chain > 1) return "fd_msg_spread";
                return fire.Level >= FireLevel.Large ? "fd_msg_large" : "fd_msg_start";
            }
            switch (fire.NoCover)
            {
                case NoCover.NoStation: return "fd_msg_no_station";
                case NoCover.StationClosed: return "fd_msg_closed";
                case NoCover.NoRoad: return "fd_msg_no_road";
                default: return "fd_msg_far";
            }
        }

        // Line i shows board line i. Only a line whose board line or key changed is set again.
        private void Bind()
        {
            IReadOnlyList<BoardLine> visible = board.Lines;
            for (int i = 0; i < lines.Length; i++)
            {
                Line line = lines[i];
                BoardLine bound = i < visible.Count ? visible[i] : null;
                string key = bound?.Key;
                if (line.Bound == bound && line.Key == key) continue;

                line.Bound = bound;
                line.Key = key;
                if (bound == null) continue;

                // The end of a drill tells the time of the crew: its number comes from the fire, the board keeps only the key.
                line.Text.text = key == "fd_drill_end" ? Texts.Get(key, Math.Round(bound.Fire.Arrival)) : Texts.Get(key);
                float width = Mathf.Min(line.Text.GetPreferredValues(line.Text.text).x, LongestText);
                line.Text.rectTransform.sizeDelta = new Vector2(width, LineHeight);
                line.Root.sizeDelta = new Vector2(TextStart + width + TextEnd, LineHeight);
            }
        }

        // A line shows only while the city is on screen and the line has a message.
        private void ShowOrHide()
        {
            foreach (Line line in lines)
            {
                bool show = line.Bound != null && onScreen;
                if (line.Root.gameObject.activeSelf != show) line.Root.gameObject.SetActive(show);
            }
        }

        private Line NewLine(OverlayCanvas canvas, int slot)
        {
            SGModUIResources kit = SGModUIResources._;
            var host = new GameObject("Fire message", typeof(RectTransform), typeof(Image), typeof(Button));
            host.transform.SetParent(canvas.Root, false);

            var root = (RectTransform)host.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -(TopBarHeight + slot * (LineHeight + LineGap)));

            Image panel = kit.subPanel.GetComponent<Image>();
            Image back = host.GetComponent<Image>();
            back.sprite = panel.sprite;
            back.type = panel.type;
            back.color = BackColor;

            // A plain colour bar at the left edge: an image without a sprite is a solid colour.
            var stripeHost = new GameObject("Fire message stripe", typeof(RectTransform), typeof(Image));
            stripeHost.transform.SetParent(root, false);
            var stripeRect = (RectTransform)stripeHost.transform;
            stripeRect.anchorMin = stripeRect.anchorMax = stripeRect.pivot = new Vector2(0f, 0f);
            stripeRect.anchoredPosition = Vector2.zero;
            stripeRect.sizeDelta = new Vector2(StripeWidth, LineHeight);
            Image stripe = stripeHost.GetComponent<Image>();
            stripe.raycastTarget = false; // a click on the bar still reaches the line's button

            kit.CreateImage(root, Sprites.Fire, 28f, (LineHeight - IconSize) / 2f, IconSize, IconSize);
            TextMeshProUGUI text = kit.CreateLabel(root, "", TextStart, 0f, LongestText, LineHeight, TextSize);
            text.color = Color.white;

            var line = new Line(root, text, back, stripe);
            host.GetComponent<Button>().onClick.AddListener(() => Click(line));
            host.SetActive(false);
            return line;
        }

        // Each frame, after Bind: colour bar and flash of every shown line.
        private void Animate()
        {
            double now = clock;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                if (!IsVisible(shown[i].Line)) shown.RemoveAt(i);
            }

            for (int i = 0; i < lines.Length; i++)
            {
                Line line = lines[i];
                BoardLine bound = line.Bound;
                if (bound == null) continue;

                int index = IndexOfShown(bound);
                if (index < 0)
                {
                    shown.Add(new Shown(bound, bound.Since));
                    index = shown.Count - 1;
                }

                double age = now - shown[index].ShownAt;
                float pulse = age >= 0 && age < FlashSeconds ? Pulse((float)age) : 0f;
                line.Back.color = Color.Lerp(BackColor, FlashBackColor, pulse);

                bool known = TryStripeColor(bound, out Color color);
                if (line.Stripe.gameObject.activeSelf != known) line.Stripe.gameObject.SetActive(known);
                if (known) line.Stripe.color = Color.Lerp(color, Color.white, pulse * 0.6f);
            }
        }

        private void ResetLook()
        {
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i].Back.color = BackColor;
                lines[i].Stripe.gameObject.SetActive(false);
            }
        }

        // Red: a fire that burns, or a damaged or lost result. Amber: a drill. Green: a saved fire.
        // Any other key has no colour, so its bar stays hidden.
        private static bool TryStripeColor(BoardLine bound, out Color color)
        {
            string key = bound.Key;
            if (key == "fd_drill_start" || key == "fd_drill_end")
            {
                color = AmberColor;
                return true;
            }
            if (bound.Started)
            {
                color = RedColor;
                return true;
            }
            if (key == "fd_msg_saved")
            {
                color = GreenColor;
                return true;
            }
            if (key == "fd_msg_damaged" || key == "fd_msg_lost")
            {
                color = RedColor;
                return true;
            }
            color = Color.clear;
            return false;
        }

        // 0 at the start, a peak at each quarter of the flash time, 0 at the end: two pulses.
        private static float Pulse(float age)
        {
            return 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * PulsesPerFlash * age / FlashSeconds);
        }

        private bool IsVisible(BoardLine line)
        {
            IReadOnlyList<BoardLine> visible = board.Lines;
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i] == line) return true;
            }
            return false;
        }

        private int IndexOfShown(BoardLine line)
        {
            for (int i = 0; i < shown.Count; i++)
            {
                if (shown[i].Line == line) return i;
            }
            return -1;
        }

        private void Click(Line line)
        {
            BoardLine bound = line.Bound;
            if (bound == null) return;
            CameraJump.To(bound.Fire.X, bound.Fire.Z);
            board.Close(bound);
            line.Bound = null;
            line.Key = null;
            line.Root.gameObject.SetActive(false);
        }

        private struct Shown
        {
            internal Shown(BoardLine line, double shownAt)
            {
                Line = line;
                ShownAt = shownAt;
            }

            internal BoardLine Line { get; }

            internal double ShownAt { get; }
        }

        private sealed class Line
        {
            internal Line(RectTransform root, TextMeshProUGUI text, Image back, Image stripe)
            {
                Root = root;
                Text = text;
                Back = back;
                Stripe = stripe;
            }

            internal RectTransform Root { get; }

            internal TextMeshProUGUI Text { get; }

            internal Image Back { get; }

            internal Image Stripe { get; }

            internal BoardLine Bound { get; set; }

            internal string Key { get; set; }
        }
    }
}
