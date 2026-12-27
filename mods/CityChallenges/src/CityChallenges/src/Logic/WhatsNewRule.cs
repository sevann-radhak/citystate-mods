using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>When the "What's new" card is due. Players who come from an older version see it once.</summary>
    public static class WhatsNewRule
    {
        /// <summary>The version of the card, not of the mod: a patch does not show the card again.</summary>
        public const string CardVersion = "1.4";

        /// <summary>
        /// The texts of the card for a player who saw the card of <paramref name="seenVersion"/> before.
        /// A player from 1.3 gets the first text only. A player from 1.2 gets the first two. A player from 1.1, from 1.0 or from an unknown version gets all three.
        /// The card of this version is not due: no texts.
        /// </summary>
        public static string[] KeysFor(string seenVersion)
        {
            if (seenVersion == CardVersion) return new string[0];
            if (seenVersion == "1.3") return new[] { TextKeys.WhatsNew1 };
            if (seenVersion == "1.2") return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewMonuments };
            return new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewMonuments, TextKeys.WhatsNewOlder };
        }

        /// <summary>A player who saw the welcome guide before, and not this card. A new player never sees it.</summary>
        public static bool Due(bool guideSeen, string seenVersion)
        {
            return guideSeen && seenVersion != CardVersion;
        }
    }
}
