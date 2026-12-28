using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>When the "What's new" card is due. Players who come from an older version see it once.</summary>
    public static class WhatsNewRule
    {
        /// <summary>The version of the card, not of the mod: a patch does not show the card again.</summary>
        public const string CardVersion = "1.5";

        /// <summary>
        /// The texts of the card for a player who saw the card of <paramref name="seenVersion"/> before.
        /// A player from 1.4 gets the first text and the income text. From 1.3 and from 1.2 the text for that version. From 1.1, 1.0,
        /// an empty or an unknown version: the older text. The card of this version is not due: no texts.
        /// </summary>
        public static string[] KeysFor(string seenVersion)
        {
            if (seenVersion == CardVersion) return new string[0];
            if (seenVersion == "1.4") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewIncome };
            if (seenVersion == "1.3") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom13 };
            if (seenVersion == "1.2") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom12 };
            return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewOlder };
        }

        /// <summary>The picture files of the card: the first card the new factory, the second the Tower of Pisa.</summary>
        public static readonly string[] Pictures = { "new150.jpg", "new150b.jpg" };

        /// <summary>A player who saw the welcome guide before, and not this card. A new player never sees it.</summary>
        public static bool Due(bool guideSeen, string seenVersion)
        {
            return guideSeen && seenVersion != CardVersion;
        }
    }
}
