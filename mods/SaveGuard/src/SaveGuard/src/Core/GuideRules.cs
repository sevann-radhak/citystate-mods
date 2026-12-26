using System.Collections.Generic;

namespace SaveGuard.Core
{
    public static class GuideRules
    {
        // Keep in step with mod.json, the csproj and the README.
        public const string CurrentVersion = "1.1.0";

        // The last version that has a "What's new" window.
        public const string NewsVersion = "1.1.0";

        public static readonly string[] GuideHeads = { "sg_head_1", "sg_head_2", "sg_head_3" };
        public static readonly string[] GuideBodies = { "sg_guide_1", "sg_guide_2", "sg_guide_3" };
        public static readonly string[] NewsHeads = { "sg_new_head" };
        public static readonly string[] NewsBodies = { "sg_new_1" };

        // Only for a player who knows the mod: a new player gets the welcome guide. No version, or not a version: old.
        public static bool NewsDue(bool guideSeen, string seenVersion)
        {
            if (!guideSeen) return false;
            System.Version seen;
            return !System.Version.TryParse(seenVersion, out seen) || seen < System.Version.Parse(NewsVersion);
        }

        public static int Words(IEnumerable<string> texts)
        {
            int count = 0;
            foreach (var text in texts)
            {
                if (string.IsNullOrWhiteSpace(text)) continue;
                count += text.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries).Length;
            }
            return count;
        }

        public static double Seconds(int words, int clicks)
        {
            return words / 4.0 + clicks;
        }
    }
}
