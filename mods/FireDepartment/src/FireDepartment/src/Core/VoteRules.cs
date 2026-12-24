namespace FireDepartment.Core
{
    /// <summary>When the player is asked for a vote on Steam.</summary>
    public static class VoteRules
    {
        /// <summary>
        /// True for a real, saved fire that is not small, when the player gets the messages, was not asked before,
        /// and no guide or "What's new" card was shown in this session.
        /// </summary>
        public static bool Asks(bool asked, bool cardShownInThisSession, bool drill, FireLevel level, bool saved, bool messagesOn)
        {
            return !asked && !cardShownInThisSession && !drill && level != FireLevel.Small && saved && messagesOn;
        }
    }
}
