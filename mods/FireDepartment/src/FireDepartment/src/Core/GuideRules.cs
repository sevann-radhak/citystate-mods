using System;
using System.Collections.Generic;
using System.Linq;

namespace FireDepartment.Core
{
    /// <summary>The rules of the welcome guide.</summary>
    public static class GuideRules
    {
        public const double MaxSeconds = 30.0;
        public const double MaxNewsSeconds = 15.0;
        public const int MostReturns = 2;

        /// <summary>Version of the mod. Keep in step with the csproj, mod.json and the READMEs.</summary>
        public const string CurrentVersion = "1.4.0";

        /// <summary>The last version with a "What's new" card: players who saw it do not get it again.</summary>
        public const string NewsVersion = "1.4.0";

        /// <summary>True when a seen version is older than <paramref name="version"/>. Empty or not a version: 1.0.0, the first one.</summary>
        public static bool IsOlder(string seen, string version)
        {
            return seen != version && Parse(seen) < Parse(version); // each frame: the same text needs no parsing
        }

        private static Version Parse(string text) => Version.TryParse(text, out Version parsed) ? parsed : new Version(1, 0, 0);

        /// <summary>
        /// The text key of the "What's new" card for a seen version: one card for the players of 1.3.2, one for 1.3.0 and 1.3.1,
        /// one for 1.2.x, one for 1.1.x, and one for the first version of the mod.
        /// </summary>
        public static string NewsText(string seen) =>
            IsOlder(seen, "1.1.0") ? "fd_new_140_first"
            : IsOlder(seen, "1.2.0") ? "fd_new_140_older"
            : IsOlder(seen, "1.3.0") ? "fd_new_140_120"
            : IsOlder(seen, "1.3.2") ? "fd_new_140_130"
            : "fd_new_140";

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
