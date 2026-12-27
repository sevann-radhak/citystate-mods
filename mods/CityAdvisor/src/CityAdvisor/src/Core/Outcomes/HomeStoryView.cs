using System;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The story part of the home card: the household, which view is open and the "now" text of the game.</summary>
    public sealed record HomeStoryView(HomeStoryModel Story, bool Open, string Now)
    {
        /// <summary>What the card shows, for its rebuild check. Closed: only the tabs are on the card.</summary>
        /// <param name="view">Null: this home has no story, so no tabs.</param>
        /// <param name="wealthKey">The key of the wealth view.</param>
        /// <param name="tabs">The labels of the two tabs (they change with the language).</param>
        public static string CardKey(HomeStoryView view, string wealthKey, string tabs)
        {
            if (view == null)
            {
                return "wealth|" + wealthKey;
            }
            return view.Open
                ? "story|" + tabs + "|" + view.Story.Key + "|" + view.Now
                : "tabs|" + tabs + "|" + wealthKey;
        }

        /// <summary>Which view opens. A home opened with "Go" from a list starts in Wealth, without changing the saved choice.</summary>
        public static bool Opens(bool saved, bool forced, bool forcedStory) => forced ? forcedStory : saved;
    }

    /// <summary>The household the story card shows, moved by the arrows. It follows the game's list when the building or the list changes.</summary>
    public sealed class StoryCursor
    {
        private int lot = -1;
        private int gamePosition = -1;

        /// <summary>The position in the list of households of the building (from 0).</summary>
        public int Position { get; private set; }

        /// <summary>A new building, or another household chosen in the game's list, moves the card to that household. Otherwise the arrows keep their place.</summary>
        public void Follow(int lotIndex, int gameSelection)
        {
            if (lotIndex != lot || gameSelection != gamePosition)
            {
                lot = lotIndex;
                gamePosition = gameSelection;
                Position = Math.Max(0, gameSelection);
            }
        }

        /// <summary>One step with an arrow. From the last household it goes to the first, and back.</summary>
        public void Move(int delta, int count)
        {
            if (count <= 0)
            {
                return;
            }
            Position = ((Position + delta) % count + count) % count;
        }

        /// <summary>Keeps the position that the reader gave, already fitted to the list.</summary>
        public void Settle(int position)
        {
            Position = position;
        }

        /// <summary>The card opens again on the household the game's list shows: the next Follow starts from nothing.</summary>
        public void Reset()
        {
            lot = -1;
            gamePosition = -1;
            Position = 0;
        }
    }

    /// <summary>
    /// Keeps the card after "See workplace" or "See school": the game closes its panel when the home goes behind the camera.
    /// The card then stays on its home, until the player closes it.
    /// </summary>
    public sealed class HomeCardHold
    {
        /// <summary>The game closes its panel within a few frames. Frames, not seconds: a stall is one long frame.</summary>
        private const int Window = 10;
        private int lot = -1;
        private int startFrame;

        /// <summary>True while the card stands without the game's panel.</summary>
        public bool Active { get; private set; }

        public void Start(int lotIndex, int frame)
        {
            lot = lotIndex;
            startFrame = frame;
            // Active stays: with the panel already closed, a second button must not lose the card
        }

        public void Release()
        {
            lot = -1;
            Active = false;
        }

        /// <summary>The lot of the card: the one of the game's panel, or the held home when the panel closed because of the button. -1: none.</summary>
        public int Resolve(int gameLot, int frame)
        {
            if (gameLot >= 0)
            {
                if (Active || gameLot != lot || frame - startFrame > Window)
                {
                    Release();
                }
                return gameLot;
            }
            if (lot < 0)
            {
                return -1;
            }
            if (!Active && frame - startFrame > Window)
            {
                Release();
                return -1;
            }
            Active = true;
            return lot;
        }
    }
}
