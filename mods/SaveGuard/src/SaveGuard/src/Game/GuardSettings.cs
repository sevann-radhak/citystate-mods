using System;

namespace SaveGuard.Game
{
    [Serializable]
    public sealed class GuardSettings
    {
        public bool enabled = true;
        public int limitGb;   // 0: see LimitRules
        public bool safeStart = true;
        public bool guideSeen;
        public string seenVersion = "";
    }
}
