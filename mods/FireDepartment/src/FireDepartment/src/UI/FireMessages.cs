using System.Collections.Generic;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>
    /// Lines below the top bar. Each stays 6 s, at most 3 at once, a new one every 5 s at the earliest. A fire that comes sooner
    /// waits, and a newer one replaces it. A click moves the camera to the fire and closes the line.
    /// </summary>
    internal sealed class FireMessages
    {
        private const float LineSeconds = 6f;
        private const float NewLineSeconds = 5f;
        private const int MaxLines = 3;

        // Sizes are canvas units of the game (reference 3840 x 2160).
        private const float TopBarHeight = 200f;
        private const float LineHeight = 84f;
        private const float LineGap = 12f;
        private const float IconSize = 56f;
        private const float TextSize = 38f;
        private const float TextStart = 100f;
        private const float TextEnd = 44f;
        private const float LongestText = 1800f;

        private static readonly Color BackColor = new Color(0.08f, 0.09f, 0.11f, 0.92f);

        private readonly OverlayCanvas canvas;
        private readonly Line[] lines = new Line[MaxLines];
        private readonly List<Line> shown = new List<Line>(); // oldest first
        private Message waiting;
        private float nextLineAt;

        internal FireMessages(OverlayCanvas canvas)
        {
            this.canvas = canvas;
            for (int i = 0; i < lines.Length; i++) lines[i] = NewLine();
        }

        internal void OnStarted(ActiveFire fire)
        {
            if (Settings.Current.messages == MessageMode.None) return;
            if (Settings.Current.messages == MessageMode.LossesOnly && fire.WillBeSaved) return;
            Enqueue(new Message(Texts.Get(StartKey(fire)), fire));
        }

        internal void OnEnded(ActiveFire fire, FireOutcome outcome)
        {
            if (Settings.Current.messages == MessageMode.None) return;
            if (Settings.Current.messages == MessageMode.LossesOnly && outcome == FireOutcome.Saved) return;
            Enqueue(new Message(Texts.Get(EndKey(outcome)), fire));
        }

        /// <summary>Each frame.</summary>
        internal void Tick()
        {
            float now = Time.unscaledTime;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                if (shown[i].Until <= now) Close(shown[i]);
            }
            if (waiting != null && Ready(now))
            {
                Show(waiting, now);
                waiting = null;
            }
        }

        private static string EndKey(FireOutcome outcome)
        {
            switch (outcome)
            {
                case FireOutcome.Saved: return "fd_msg_saved";
                case FireOutcome.Damaged: return "fd_msg_damaged";
                default: return "fd_msg_lost";
            }
        }

        private static string StartKey(ActiveFire fire)
        {
            if (fire.WillBeSaved) return "fd_msg_start";
            switch (fire.NoCover)
            {
                case NoCover.NoStation: return "fd_msg_no_station";
                case NoCover.StationClosed: return "fd_msg_closed";
                case NoCover.NoRoad: return "fd_msg_no_road";
                default: return "fd_msg_far";
            }
        }

        private bool Ready(float now) => now >= nextLineAt && shown.Count < MaxLines;

        private void Enqueue(Message message)
        {
            if (Ready(Time.unscaledTime)) Show(message, Time.unscaledTime);
            else waiting = message;
        }

        private void Show(Message message, float now)
        {
            Line line = FreeLine();
            line.Message = message;
            line.Until = now + LineSeconds;
            line.Text.text = message.Text;
            float width = Mathf.Min(line.Text.GetPreferredValues(message.Text).x, LongestText);
            line.Text.rectTransform.sizeDelta = new Vector2(width, LineHeight);
            line.Root.sizeDelta = new Vector2(TextStart + width + TextEnd, LineHeight);
            line.Root.gameObject.SetActive(true);
            shown.Add(line);
            nextLineAt = now + NewLineSeconds;
            Arrange();
        }

        // Ready() has checked that there is one.
        private Line FreeLine()
        {
            foreach (Line line in lines)
            {
                if (!shown.Contains(line)) return line;
            }
            return null;
        }

        private void Close(Line line)
        {
            shown.Remove(line);
            line.Root.gameObject.SetActive(false);
            Arrange();
        }

        private void Arrange()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                shown[i].Root.anchoredPosition = new Vector2(0f, -(TopBarHeight + i * (LineHeight + LineGap)));
            }
        }

        private Line NewLine()
        {
            SGModUIResources kit = SGModUIResources._;
            var host = new GameObject("Fire message", typeof(RectTransform), typeof(Image), typeof(Button));
            host.transform.SetParent(canvas.Root, false);

            var root = (RectTransform)host.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);

            Image panel = kit.subPanel.GetComponent<Image>();
            Image back = host.GetComponent<Image>();
            back.sprite = panel.sprite;
            back.type = panel.type;
            back.color = BackColor;

            kit.CreateImage(root, Sprites.Fire, 28f, (LineHeight - IconSize) / 2f, IconSize, IconSize);
            TextMeshProUGUI text = kit.CreateLabel(root, "", TextStart, 0f, LongestText, LineHeight, TextSize);
            text.color = Color.white;

            var line = new Line(root, text);
            host.GetComponent<Button>().onClick.AddListener(() => Click(line));
            host.SetActive(false);
            return line;
        }

        private void Click(Line line)
        {
            CameraJump.To(line.Message.X, line.Message.Z);
            Close(line);
        }

        private sealed class Message
        {
            internal Message(string text, ActiveFire fire)
            {
                Text = text;
                X = fire.X;
                Z = fire.Z;
            }

            internal string Text { get; }

            internal float X { get; }

            internal float Z { get; }
        }

        private sealed class Line
        {
            internal Line(RectTransform root, TextMeshProUGUI text)
            {
                Root = root;
                Text = text;
            }

            internal RectTransform Root { get; }

            internal TextMeshProUGUI Text { get; }

            internal Message Message { get; set; }

            internal float Until { get; set; }
        }
    }
}
