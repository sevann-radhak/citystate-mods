using System.Collections.Generic;
using System.Linq;

namespace SaveGuard.Core
{
    public static class EnvironmentDiff
    {
        public const int MaxLines = 10;

        public static List<string> Lines(IList<ModEntry> before, IList<ModEntry> now)
        {
            var result = new List<string>();
            var removed = before.Where(b => !now.Any(n => n.Id == b.Id)).OrderBy(Name, System.StringComparer.Ordinal);
            var changed = now.Where(n => before.Any(b => b.Id == n.Id && b.Version != n.Version))
                .OrderBy(Name, System.StringComparer.Ordinal);
            var added = now.Where(n => !before.Any(b => b.Id == n.Id)).OrderBy(Name, System.StringComparer.Ordinal);

            foreach (var mod in removed) result.Add("- " + Name(mod));
            foreach (var mod in changed)
            {
                var old = before.First(b => b.Id == mod.Id);
                result.Add(Label(old) + " > " + Clean(mod.Version));
            }
            foreach (var mod in added) result.Add("+ " + Label(mod));
            return result.Take(MaxLines).ToList();
        }

        private static string Name(ModEntry mod)
        {
            return string.IsNullOrEmpty(mod.Title) ? (mod.Id ?? "") : mod.Title;
        }

        private static string Label(ModEntry mod)
        {
            string version = Clean(mod.Version);
            return version.Length == 0 ? Name(mod) : Name(mod) + " " + version;
        }

        private static string Clean(string text)
        {
            return text ?? "";
        }
    }
}
