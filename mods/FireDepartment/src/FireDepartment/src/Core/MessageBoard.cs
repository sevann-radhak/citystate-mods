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
            Until = now + MessageBoard.LineSeconds;
        }

        /// <summary>The fire the line is about.</summary>
        public ActiveFire Fire { get; private set; }

        /// <summary>The text key of the message.</summary>
        public string Key { get; internal set; }

        /// <summary>True for the start message, false for a result.</summary>
        public bool Started { get; internal set; }

        /// <summary>Time when the line is removed. Every line, start or result, stays for 6 s.</summary>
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
    /// The line below the top bar, without Unity. Each line stays for 6 s, also a start line while its fire still burns.
    /// One line at a time. At most 2 messages wait; a third one drops the oldest waiting start message, or else the oldest.
    /// Results go before the waiting start messages, and a waiting start message is dropped when its fire ends.
    /// </summary>
    public sealed class MessageBoard
    {
        public const double LineSeconds = 6.0;
        public const int MaxLines = 1;
        public const int MaxWaiting = 2;

        private readonly List<BoardLine> lines = new List<BoardLine>(); // oldest first
        private readonly List<Message> waiting = new List<Message>(); // results first, then the oldest

        /// <summary>The shown lines, oldest first.</summary>
        public IReadOnlyList<BoardLine> Lines => lines;

        /// <summary>A fire has started. The start message is shown now when the board has room, or waits.</summary>
        public void Start(ActiveFire fire, string key, double now)
        {
            Enqueue(new Message(fire, key, true));
            Fill(now);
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

            Enqueue(new Message(fire, key, false));
            Fill(now);
        }

        /// <summary>Each frame. Removes lines that are done, drops waiting starts of fires that ended, and shows the next message.</summary>
        public void Tick(double now, ICollection<ActiveFire> active)
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].Until <= now) lines.RemoveAt(i);
            }

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                if (waiting[i].Started && !active.Contains(waiting[i].Fire)) waiting.RemoveAt(i);
            }
            Fill(now);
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
        }

        private void Enqueue(Message message)
        {
            if (waiting.Count >= MaxWaiting)
            {
                int drop = waiting.FindIndex(m => m.Started);
                if (drop < 0 && message.Started) return; // only results wait: the new start message is the one dropped
                waiting.RemoveAt(drop >= 0 ? drop : 0);
            }
            if (message.Started) waiting.Add(message);
            else waiting.Insert(Results(), message);
        }

        // Shows the first waiting message while the board has room.
        private void Fill(double now)
        {
            while (lines.Count < MaxLines && waiting.Count > 0)
            {
                Message next = waiting[0];
                waiting.RemoveAt(0);
                lines.Add(new BoardLine(next.Fire, next.Key, next.Started, now));
            }
        }

        private int Results()
        {
            int count = 0;
            while (count < waiting.Count && !waiting[count].Started) count++;
            return count;
        }

        private BoardLine LineOf(ActiveFire fire)
        {
            foreach (BoardLine line in lines)
            {
                if (line.Fire == fire) return line;
            }
            return null;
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
