using System;
using System.Collections.Generic;
using System.Linq;

namespace FireDepartment.Core
{
    /// <summary>The rules of the welcome guide.</summary>
    public static class GuideRules
    {
        public const double MaxSeconds = 30.0;
        public const int MostReturns = 2;

        /// <summary>Letters that a player reads in the time of one word, for languages without spaces.</summary>
        private const double LettersPerWord = 2.5;

        /// <summary>
        /// The player did something else in the game, and the guide closed at this card (0 is the first). It comes back at the same card,
        /// because the player did not read all of it. Two times at most: more is a nuisance. The last card counts as read.
        /// </summary>
        public static bool ComesBack(int card, int cards, int returns) => card < cards - 1 && returns < MostReturns;

        /// <summary>How long a player needs for the guide: 4 words in a second and 1 s for each click.</summary>
        public static double Seconds(IReadOnlyCollection<string> cards) => cards.Sum(Words) / 4.0 + cards.Count;

        private static double Words(string text)
        {
            int packed = text.Count(IsPacked);
            int words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Count(word => !word.Any(IsPacked));
            return words + packed / LettersPerWord;
        }

        // Thai, Japanese and Chinese write words without spaces.
        private static bool IsPacked(char c) => c >= '\u0E00' && c <= '\u0E7F' || c >= '\u3040' && c <= '\u30FF' || c >= '\u4E00' && c <= '\u9FFF';
    }
}
