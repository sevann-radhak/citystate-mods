using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CityChallenges.Game
{
    /// <summary>
    /// Shows the medal notices one at a time. The game shows one tooltip-style notice at a time: a second one replaces the first.
    /// So each notice waits until the last one has been on screen, and while the player reads a tooltip.
    /// </summary>
    internal sealed class NoticeQueue
    {
        /// <summary>Seconds each notice stays on screen.</summary>
        internal const float Seconds = 6f;

        /// <summary>A short pause between two notices.</summary>
        private const float Gap = 0.5f;

        private readonly Queue<string> items = new Queue<string>();
        private float nextAt;

        internal int Count
        {
            get { return items.Count; }
        }

        internal void Add(string text)
        {
            items.Enqueue(text);
        }

        /// <summary>Drops every waiting notice. Called when the city unloads.</summary>
        internal void Clear()
        {
            items.Clear();
            nextAt = 0f;
        }

        /// <summary>Called each frame with the unscaled time. Does nothing while the queue is empty.</summary>
        internal void Tick(float now)
        {
            if (items.Count == 0 || now < nextAt) return;
            if (PlayerIsReadingTooltip()) return;

            string text = items.Dequeue();
            nextAt = now + Seconds + Gap;
            ModLog.Try("Notice", () => SGModAPI.Notify(text, Seconds));
        }

        // The tooltip is busy while the player hovers a button that has one; a notice would replace it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PlayerIsReadingTooltip()
        {
            ToolTip tip = ToolTip._;
            return tip == null || tip.hovered != null;
        }
    }
}
