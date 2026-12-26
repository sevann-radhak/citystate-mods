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
    }
}
