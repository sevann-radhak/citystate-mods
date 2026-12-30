using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>When the "What's new" card is due. Players who come from an older version see it once.</summary>
    public static class WhatsNewRule
    {
        /// <summary>The version of the card, not of the mod: a patch does not show the card again.</summary>
        public const string CardVersion = "1.7";

        /// <summary>
        /// The texts of the card for a player who saw the card of <paramref name="seenVersion"/> before.
        /// A player from 1.5 gets the first text and the text of 1.5. From 1.4, 1.3 and 1.2 the first text and the text of that version.
        /// From 1.1, 1.0, an empty or an unknown version: the older text. The card of this version is not due: no texts.
        /// </summary>
        public static string[] KeysFor(string seenVersion)
        {
            if (seenVersion == CardVersion) return new string[0];
            if (seenVersion == "1.6") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom16 };
            if (seenVersion == "1.5") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom15 };
            if (seenVersion == "1.4") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom14 };
            if (seenVersion == "1.3") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom13 };
            if (seenVersion == "1.2") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom12 };
            return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewOlder };
        }

        /// <summary>
        /// The picture files of the card: the first card is the Great Pyramid. The second card is the January newspaper
        /// for a player from 1.5, and the picture of 1.4 for every other player.
        /// </summary>
        public static string[] PicturesFor(string seenVersion)
        {
            // 1.7: the first card is new170.jpg. The second: 1.6 gets new170b.jpg, 1.5 gets new160.jpg, the others new150.jpg.
            if (seenVersion == "1.6") return new[] { "new170.jpg", "new170b.jpg" };
            if (seenVersion == "1.5") return new[] { "new170.jpg", "new160.jpg" };
            return new[] { "new170.jpg", "new150.jpg" };
        }

        /// <summary>A player who saw the welcome guide before, and not this card. A new player never sees it.</summary>
        public static bool Due(bool guideSeen, string seenVersion)
        {
            return guideSeen && seenVersion != CardVersion;
        }
    }
}
