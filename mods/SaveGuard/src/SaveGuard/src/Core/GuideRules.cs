using System.Collections.Generic;

namespace SaveGuard.Core
{
    public static class GuideRules
    {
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
