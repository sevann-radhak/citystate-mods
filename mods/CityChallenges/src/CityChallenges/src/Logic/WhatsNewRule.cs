namespace CityChallenges.Logic
{
    /// <summary>When the "What's new" card is due. Players who come from 1.0.x see it once.</summary>
    public static class WhatsNewRule
    {
        /// <summary>The version of the card, not of the mod: a patch does not show the card again.</summary>
        public const string CardVersion = "1.1";

        /// <summary>A player who saw the welcome guide before, and not this card. A new player never sees it.</summary>
        public static bool Due(bool guideSeen, string seenVersion)
        {
            return guideSeen && seenVersion != CardVersion;
        }
    }
}
