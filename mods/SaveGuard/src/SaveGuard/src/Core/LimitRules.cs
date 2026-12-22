using System;

namespace SaveGuard.Core
{
    // The disk limit in settings.json. The game gives default values, without an error, when it cannot read the file.
    // The default is 0 and the mod never writes 0: then the mod knows it, and it does not remove backups with a wrong limit.
    public static class LimitRules
    {
        public const int StandardGb = 5, SmallestGb = 2, LargestGb = 50;

        public static bool Unreadable(int limitGb, bool fileExists) => limitGb == 0 && fileExists;

        public static int Limit(int limitGb, bool fileExists)
        {
            if (limitGb == 0) return fileExists ? LargestGb : StandardGb;
            return Math.Max(SmallestGb, Math.Min(LargestGb, limitGb));
        }
    }
}
