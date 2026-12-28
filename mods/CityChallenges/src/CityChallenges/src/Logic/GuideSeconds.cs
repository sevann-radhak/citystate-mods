using System;
using System.Collections.Generic;
using System.Linq;

namespace CityChallenges.Logic
{
    /// <summary>
    /// How long a player needs to read a welcome guide or a "What's new" card: 4 words in a second and 1 s for each click.
    /// Languages that write without spaces (Japanese, Chinese, Thai) count their signs, not their words.
    /// </summary>
    public static class GuideSeconds
    {
        public const double WordsPerSecond = 4.0;
        public const double ClickSeconds = 1.0;
        private const double LettersPerWord = 2.5;
        private const double ThaiSignsPerWord = 3.6;

        /// <summary>The seconds for the texts of the cards, one click for each card.</summary>
        public static double Seconds(IReadOnlyCollection<string> cards)
        {
            return cards.Sum(Words) / WordsPerSecond + cards.Count * ClickSeconds;
        }

        private static double Words(string text)
        {
            int thai = text.Count(IsThai);
            int packed = text.Count(IsPacked) - thai;
            int words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Count(word => !word.Any(IsPacked));
            return words + packed / LettersPerWord + thai / ThaiSignsPerWord;
        }

        private static bool IsPacked(char c) => IsThai(c) || c >= '\u3040' && c <= '\u30FF' || c >= '\u4E00' && c <= '\u9FFF';

        private static bool IsThai(char c) => c >= '\u0E00' && c <= '\u0E7F';
    }
}
