using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>One line on the board: the start of a fire, or its result.</summary>
    public sealed class BoardLine
    {
        internal BoardLine(ActiveFire fire, string key, bool started, double now)
        {
            Fire = fire;
            Key = key;
            Started = started;
            Since = now;
            Until = started ? double.PositiveInfinity : now + MessageBoard.LineSeconds;
        }

        /// <summary>The fire the line is about.</summary>
        public ActiveFire Fire { get; private set; }

        /// <summary>The text key of the message.</summary>
        public string Key { get; internal set; }

        /// <summary>True for the start message, false for a result.</summary>
        public bool Started { get; internal set; }

        /// <summary>Time when a result line is removed. A start line has no end time.</summary>
        public double Until { get; internal set; }

        /// <summary>Time when the line was shown, or when it became a result.</summary>
        public double Since { get; internal set; }

        internal void ShowResult(string key, double now)
        {
            Key = key;
            Started = false;
            Since = now;
            Until = now + MessageBoard.LineSeconds;
        }
    }

    /// <summary>
    /// The lines below the top bar, without Unity. A start line stays while its fire is burning. A result line stays
    /// for 6 s. A new line waits until 5 s after the last new line. At most 3 lines are shown.
    /// </summary>
    public sealed class MessageBoard
    {
        public const double LineSeconds = 6.0;
        public const double NewLineSeconds = 5.0;
        public const int MaxLines = 3;

        private readonly List<BoardLine> lines = new List<BoardLine>(); // oldest first
        private readonly List<Message> waiting = new List<Message>(); // results first, then the oldest
        private double lastNewAt = double.NegativeInfinity;

        /// <summary>The shown lines, oldest first.</summary>
        public IReadOnlyList<BoardLine> Lines => lines;

        /// <summary>A fire has started. The start message is shown now, or waits.</summary>
        public void Start(ActiveFire fire, string key, double now)
        {
            var message = new Message(fire, key, true);
            if (Ready(now)) Show(message, now);
            else waiting.Add(message);
        }

        /// <summary>A fire has ended with a result.</summary>
        public void End(ActiveFire fire, string key, double now)
        {
            waiting.RemoveAll(m => m.Started && m.Fire == fire);

            BoardLine line = LineOf(fire);
            if (line != null)
            {
                line.ShowResult(key, now);
                return;
            }

            var message = new Message(fire, key, false);
            if (Ready(now)) Show(message, now);
            else waiting.Insert(Results(), message);
        }

        /// <summary>Each frame. Removes lines that are done and shows a waiting message when it can.</summary>
        public void Tick(double now, ICollection<ActiveFire> active)
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                BoardLine line = lines[i];
                bool remove = line.Started
                    ? !active.Contains(line.Fire) && now - line.Since >= LineSeconds
                    : line.Until <= now;
                if (remove) lines.RemoveAt(i);
            }

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                if (waiting[i].Started && !active.Contains(waiting[i].Fire)) waiting.RemoveAt(i);
            }
            if (waiting.Count == 0 || !Ready(now)) return;
            Message next = waiting[0];
            waiting.RemoveAt(0);
            Show(next, now);
        }

        private int Results()
        {
            int count = 0;
            while (count < waiting.Count && !waiting[count].Started) count++;
            return count;
        }

        /// <summary>The player has clicked the line. Its fire is not affected.</summary>
        public void Close(BoardLine line)
        {
            lines.Remove(line);
        }

        /// <summary>Removes all lines and the waiting messages.</summary>
        public void Clear()
        {
            lines.Clear();
            waiting.Clear();
            lastNewAt = double.NegativeInfinity;
        }

        private bool Ready(double now) => now - lastNewAt >= NewLineSeconds && HasRoom(now);

        private bool HasRoom(double now) => lines.Count < MaxLines || OldestStartLine(now) != null;

        private BoardLine LineOf(ActiveFire fire)
        {
            foreach (BoardLine line in lines)
            {
                if (line.Fire == fire) return line;
            }
            return null;
        }

        private BoardLine OldestStartLine(double now)
        {
            foreach (BoardLine line in lines)
            {
                if (line.Started && now - line.Since >= LineSeconds) return line;
            }
            return null;
        }

        private void Show(Message message, double now)
        {
            // A start line of a fire that still burns can make room: that fire keeps its flame icon above the building.
            if (lines.Count >= MaxLines) lines.Remove(OldestStartLine(now));
            lines.Add(new BoardLine(message.Fire, message.Key, message.Started, now));
            lastNewAt = now;
        }

        private sealed class Message
        {
            internal Message(ActiveFire fire, string key, bool started)
            {
                Fire = fire;
                Key = key;
                Started = started;
            }

            internal ActiveFire Fire { get; }

            internal string Key { get; }

            internal bool Started { get; }
        }
    }
}
