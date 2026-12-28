using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// Names of the game's code that may show its own fires. Pure: the names come from the game, see GameFireCode.
    /// Words of fireworks and of coincidence are not fires.
    /// </summary>
    public static class FireSigns
    {
        private static readonly string[] Words = { "fire", "burn", "blaze", "disaster", "incident" };

        private static readonly string[] NotFires = { "firework", "coincident" };

        /// <summary>The names that contain a fire word, without regard to case. Each name once, sorted ordinal.</summary>
        public static List<string> Find(IEnumerable<string> names)
        {
            var found = new SortedSet<string>(StringComparer.Ordinal);
            if (names == null) return new List<string>();
            foreach (string name in names)
            {
                if (string.IsNullOrEmpty(name)) continue;
                string rest = name;
                foreach (string word in NotFires) rest = rest.Replace(word, "", StringComparison.OrdinalIgnoreCase);
                foreach (string word in Words)
                {
                    if (rest.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        found.Add(name);
                        break;
                    }
                }
            }
            return new List<string>(found);
        }
    }
}
