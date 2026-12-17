using System;
using System.Text.RegularExpressions;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>Removes the Windows user name from log lines.</summary>
    public static class PathScrub
    {
        private static readonly Regex Users = new(@"\b([A-Za-z]:[\\/]+Users[\\/]+)[^\\/\s]+", RegexOptions.Compiled);

        public static string Clean(string text, string home)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            if (!string.IsNullOrEmpty(home))
            {
                string back = home.Replace('/', '\\');
                string slash = home.Replace('\\', '/');
                text = text.Replace(back, "~", StringComparison.OrdinalIgnoreCase);
                text = text.Replace(slash, "~", StringComparison.OrdinalIgnoreCase);
            }
            return Users.Replace(text, "$1<user>");
        }
    }
}
