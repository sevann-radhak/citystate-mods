using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// What the host does with the startup window during one game session (1.2.1, round 3). The "What's new" window shows once per update:
    /// the version is marked as seen (and the file saved at once) at the moment the window is first shown, not when it is closed.
    /// Closing the game, the window, a game tool, a scene change or a crash can then never make it come back after a restart. Only a game
    /// tool that closes the window in the same session reopens it, at most <see cref="WhatsNew.MaxInterrupts"/> times, with the same cards.
    /// Pure logic: the host gives the settings and applies <c>markSeen</c>.
    /// </summary>
    public sealed class NewsSession
    {
        private IReadOnlyList<WhatsNewCard> cards;
        private int interrupts;
        private bool paused;
        private string pendingMark;   // 1.7.1: the version to store once the window is really on screen (see TakeMark)

        /// <summary>True while the cards of this session were shown and not finished.</summary>
        public bool Active => cards != null;

        /// <summary>
        /// True while a card button (Show) put the window aside to show its feature in the panel. The window stays closed until
        /// the host calls <see cref="Resume"/> (the player closed the panel), then it opens again at the next card.
        /// </summary>
        public bool Paused => cards != null && paused;

        /// <summary>Times a game tool closed the window in this session.</summary>
        public int Interrupts => interrupts;

        /// <summary>
        /// What to open now. <paramref name="markSeen"/> is not null only at the first show of the news: the host stores it as
        /// <c>lastSeenVersion</c> and saves the settings at once. A reopening after an interruption gives the same cards and no mark.
        /// </summary>
        public StartupWindow Decide(bool welcomeDone, string lastSeenVersion, out IReadOnlyList<WhatsNewCard> shown, out string markSeen,
            string currentVersion = WhatsNew.CurrentVersion)
        {
            shown = null;
            markSeen = null;
            if (cards != null)
            {
                if (paused || interrupts > WhatsNew.MaxInterrupts)
                {
                    return StartupWindow.None;
                }

                shown = cards;
                return StartupWindow.News;
            }

            StartupWindow window = WhatsNew.Startup(welcomeDone, lastSeenVersion, currentVersion);
            if (window == StartupWindow.News)
            {
                cards = WhatsNew.CardsFor(WhatsNew.EffectiveLastSeen(welcomeDone, lastSeenVersion), currentVersion);
                shown = cards;
                markSeen = currentVersion;
                pendingMark = currentVersion;
            }
            return window;
        }

        /// <summary>
        /// 1.7.1: the version to store as seen. Only when the window is really on screen (<paramref name="shown"/>): the host opens it
        /// and asks again. Null before that, and once after. A window that did not open (the game's UI kit not ready, another window
        /// of the mod open) stays unmarked, so the news come back at the next city and after a restart.
        /// </summary>
        public string TakeMark(bool shown)
        {
            if (!shown || pendingMark == null)
            {
                return null;
            }

            string mark = pendingMark;
            pendingMark = null;
            return mark;
        }

        /// <summary>A game tool closed the window.</summary>
        public void Interrupted()
        {
            if (cards != null)
            {
                interrupts++;
            }
        }

        /// <summary>A card button showed its feature: the window waits until <see cref="Resume"/>. Not an interruption.</summary>
        public void Pause()
        {
            if (cards != null)
            {
                paused = true;
            }
        }

        /// <summary>The player is done with the feature (closed the panel): the window may open again.</summary>
        public void Resume()
        {
            paused = false;
        }

        /// <summary>The player closed the window (Close, the X, a card button on the last card).</summary>
        public void Finished()
        {
            cards = null;
            interrupts = 0;
            paused = false;
        }

        /// <summary>The scene unloads: this session does not reopen the window any more (the version is marked already).</summary>
        public void Reset()
        {
            Finished();
        }
    }
}
