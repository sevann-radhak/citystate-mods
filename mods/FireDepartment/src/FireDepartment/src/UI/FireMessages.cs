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
        private const float TopBarHeight = 200f;
        private const float LineHeight = 84f;
        private const float LineGap = 12f;
        private const float IconSize = 56f;
        private const float TextSize = 38f;
        private const float TextStart = 100f;
        private const float TextEnd = 44f;
        private const float LongestText = 1800f;

        private static readonly Color BackColor = new Color(0.08f, 0.09f, 0.11f, 0.92f);

        private readonly MessageBoard board = new MessageBoard();
        private readonly Line[] lines = new Line[MessageBoard.MaxLines];

        internal FireMessages(OverlayCanvas canvas)
        {
            for (int i = 0; i < lines.Length; i++) lines[i] = NewLine(canvas, i);
        }

        internal void OnStarted(ActiveFire fire)
        {
            if (Settings.Current.messages == MessageMode.None) return;
            if (Settings.Current.messages == MessageMode.LossesOnly && fire.WillBeSaved && !fire.Drill) return;
            if (fire.Level == FireLevel.Small) return;
            board.Start(fire, StartKey(fire), Time.unscaledTime);
        }

        internal void OnEnded(ActiveFire fire, FireOutcome outcome)
        {
            if (Settings.Current.messages == MessageMode.None) return;
            // The player asked for the drill, so its two messages come with "Only losses" too.
            if (Settings.Current.messages == MessageMode.LossesOnly && outcome == FireOutcome.Saved && !fire.Drill) return;
            board.End(fire, EndKey(fire, outcome), Time.unscaledTime);
        }

        /// <summary>Each frame.</summary>
        internal void Tick(ICollection<ActiveFire> active)
        {
            if (Settings.Current.messages == MessageMode.None) board.Clear();
            board.Tick(Time.unscaledTime, active);
            Bind();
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
                if (bound == null)
                {
                    line.Root.gameObject.SetActive(false);
                    continue;
                }

                // The end of a drill tells the time of the crew: its number comes from the fire, the board keeps only the key.
                line.Text.text = key == "fd_drill_end" ? Texts.Get(key, Math.Round(bound.Fire.Arrival)) : Texts.Get(key);
                float width = Mathf.Min(line.Text.GetPreferredValues(line.Text.text).x, LongestText);
                line.Text.rectTransform.sizeDelta = new Vector2(width, LineHeight);
                line.Root.sizeDelta = new Vector2(TextStart + width + TextEnd, LineHeight);
                line.Root.gameObject.SetActive(true);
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
            BoardLine bound = line.Bound;
            if (bound == null) return;
            CameraJump.To(bound.Fire.X, bound.Fire.Z);
            board.Close(bound);
            line.Bound = null;
            line.Key = null;
            line.Root.gameObject.SetActive(false);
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

            internal BoardLine Bound { get; set; }

            internal string Key { get; set; }
        }
    }
}
