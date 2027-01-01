using System;

namespace SaveGuard.Game
{
    [Serializable]
    public sealed class GuardSettings
    {
        public bool enabled = true;
        public int limitGb;   // 0: see LimitRules
        public bool maxOn;   // the maximum number of backups is off until the player turns it on
        public int maxBackups = 10;
        public bool safeStart = true;
        public bool guideSeen;
        public string seenVersion = "";
        public bool updateBackup = true;   // a safety copy of every city after a game update
    }
}
