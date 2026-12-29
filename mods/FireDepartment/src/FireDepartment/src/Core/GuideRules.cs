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
        /// <summary>The guide and "What's new" never come back by themselves: the player closes them for good.</summary>
        public const int MostReturns = 0;

        /// <summary>Version of the mod. Keep in step with the csproj, mod.json and the READMEs.</summary>
        public const string CurrentVersion = "1.8.0";

        /// <summary>The fires card of this version, for every player.</summary>
        public const string FiresKey = "fd_new_180";

        /// <summary>The City Advisor news card, shown only when City Advisor 2.5.0 or newer is active.</summary>
        public const string AdvisorNewsKey = "fd_new_180_news";

        /// <summary>The "What's new" card of this version is due for every player who saw an older version.</summary>
        public static string NewsVersion() => CurrentVersion;

        /// <summary>True when a seen version is older than <paramref name="version"/>. Empty or not a version: 1.0.0, the first one.</summary>
        public static bool IsOlder(string seen, string version)
        {
            return seen != version && Parse(seen) < Parse(version); // each frame: the same text needs no parsing
        }

        private static Version Parse(string text) => Version.TryParse(text, out Version parsed) ? parsed : new Version(1, 0, 0);

        /// <summary>
        /// The keys of the "What's new" cards for a seen version, newest first. Every player gets the fires card.
        /// With City Advisor 2.5.0 or newer the news card comes too. With protected landmarks the card of 1.7.3 comes
        /// when the player has not seen it. Without either, players older than 1.7.2 get the older card of their version.
        /// The newest changes win: an older card is left out when there are more important ones.
        /// </summary>
        public static string[] NewsTexts(string seen, bool landmarks = false, bool advisor = false)
        {
            if (!IsOlder(seen, CurrentVersion)) return Array.Empty<string>();
            var cards = new List<string> { FiresKey };
            if (advisor) cards.Add(AdvisorNewsKey);
            if (landmarks)
            {
                if (IsOlder(seen, "1.7.3")) cards.Add("fd_new_173");
            }
            else if (!advisor && IsOlder(seen, "1.7.2"))
            {
                // Players of 1.7.0 and 1.7.1 saw the card of 1.7.0 already: they get the card of 1.7.2 instead.
                cards.Add(IsOlder(seen, "1.7.0") ? OlderNewsText(seen) : "fd_new_172");
            }
            return cards.ToArray();
        }

        /// <summary>
        /// The text key of the older "What's new" card for a seen version: one card for the players of 1.5.x, one for 1.3.x and 1.4.x,
        /// one for 1.1.x and 1.2.x, one for the first version of the mod, and the card of 1.7.0 for the players of 1.6.0 and later.
        /// </summary>
        private static string OlderNewsText(string seen) =>
            IsOlder(seen, "1.1.0") ? "fd_new_170_first"
            : IsOlder(seen, "1.3.0") ? "fd_new_170_older"
            : IsOlder(seen, "1.5.0") ? "fd_new_170_140"
            : IsOlder(seen, "1.6.0") ? "fd_new_170_150"
            : "fd_new_170";

        /// <summary>Letters that a player reads in the time of one word, for Japanese and Chinese.</summary>
        private const double LettersPerWord = 2.5;

        /// <summary>
        /// Signs in one Thai word. Thai is an alphabet: vowels and tone marks are signs of their own, so a word has more signs
        /// than in Japanese or Chinese. The mean of a large corpus is 3.6 signs, the texts of this mod have 3.7.
        /// </summary>
        private const double ThaiSignsPerWord = 3.6;

        /// <summary>
        /// The player did something else in the game, and the guide closed at this card (0 is the first). It comes back at the same card,
        /// because the player did not read all of it. Two times at most: more is a nuisance. The last card counts as read.
        /// </summary>
        public static bool ComesBack(int card, int cards, int returns) => card < cards - 1 && returns < MostReturns;

        /// <summary>How long a player needs for the guide: 4 words in a second and 1 s for each click.</summary>
        public static double Seconds(IReadOnlyCollection<string> cards) => cards.Sum(Words) / 4.0 + cards.Count;

        private static double Words(string text)
        {
            int thai = text.Count(IsThai);
            int packed = text.Count(IsPacked) - thai;
            int words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Count(word => !word.Any(IsPacked));
            return words + packed / LettersPerWord + thai / ThaiSignsPerWord;
        }

        // Thai, Japanese and Chinese write words without spaces.
        private static bool IsPacked(char c) => IsThai(c) || c >= '\u3040' && c <= '\u30FF' || c >= '\u4E00' && c <= '\u9FFF';

        private static bool IsThai(char c) => c >= '\u0E00' && c <= '\u0E7F';
    }
}
