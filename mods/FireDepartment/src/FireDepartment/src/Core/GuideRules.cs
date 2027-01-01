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
        public const string CurrentVersion = "1.9.1";

        /// <summary>The card of this version (1.9.1): the correction of the stations. Only for players of 1.9.0.</summary>
        public const string ReleaseKey = "fd_new_191";

        /// <summary>The card of 1.9.0: the large explosions first. Players of 1.8.0 and 1.8.1 get only this card.</summary>
        public const string ExplosionsKey = "fd_new_190";

        /// <summary>The fires card of 1.8.0, for every player.</summary>
        public const string FiresKey = "fd_new_180";

        /// <summary>One short card for players of 1.7.1 and older: what they missed, in 14 words at most.</summary>
        public const string SummaryKey = "fd_new_sum";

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
        /// The keys of the "What's new" cards for a seen version, the most important first. Players of 1.9.0 get only the
        /// card of this version, a small correction. Players of 1.8.0 and 1.8.1 get only the card of 1.9.0: it says more to them than the
        /// correction. Older players get that card and the fires card of 1.8.0. Players of 1.7.1 and older, and players
        /// who did not see the landmarks card, also get one short summary card of what they missed. Otherwise, with City Advisor
        /// 2.5.0 or newer, the news card comes. Every window stays under 15 seconds.
        /// </summary>
        public static string[] NewsTexts(string seen, bool landmarks = false, bool advisor = false)
        {
            if (!IsOlder(seen, CurrentVersion)) return Array.Empty<string>();
            if (!IsOlder(seen, "1.9.0")) return new[] { ReleaseKey };
            if (!IsOlder(seen, "1.8.0")) return new[] { ExplosionsKey };
            var cards = new List<string> { ExplosionsKey, FiresKey };
            // Players of 1.7.1 and older, and players who did not see the landmarks card, get one short card
            // that sums up what they missed. It takes the place of the City Advisor card, so the window stays at 15 seconds.
            bool missed = IsOlder(seen, "1.7.2") || (landmarks && IsOlder(seen, "1.7.3"));
            if (missed) cards.Add(SummaryKey);
            else if (advisor) cards.Add(AdvisorNewsKey);
            return cards.ToArray();
        }

        /// <summary>The picture of a "What's new" card, in the Images folder. Null: the card has none, and the text starts at the top.</summary>
        public static string NewsPicture(string key) =>
            key == ReleaseKey ? "whatsnew-191.jpg" : key == ExplosionsKey ? "whatsnew-190.jpg" : null;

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
