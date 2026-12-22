using System;
using System.Globalization;

namespace SaveGuard.UI
{
    public static class Texts
    {
        private const long Gb = 1024L * 1024 * 1024;
        private const double Mb = 1024.0 * 1024;

        public static string Get(string key) => Loc._.Text(key);

        public static string Get(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Loc._.Text(key), args);

        // Text from files: a "<" would start a rich text tag.
        public static string Plain(string text) => text == null ? "" : text.Replace('<', '(');

        // A line of EnvironmentDiff: "+ " added mod, "- " removed mod, "= " version of the game, else a mod with another version.
        public static string Change(string line)
        {
            string key = line.StartsWith("+ ", StringComparison.Ordinal) ? "sg_change_added"
                : line.StartsWith("- ", StringComparison.Ordinal) ? "sg_change_removed"
                : line.StartsWith("= ", StringComparison.Ordinal) ? "sg_change_game"
                : null;
            return key == null ? Plain(line) : Get(key, Plain(line.Substring(2)));
        }

        public static string Size(long bytes) => bytes >= Gb
            ? (bytes / (double)Gb).ToString("0.0", CultureInfo.CurrentCulture) + " GB"
            : (bytes / Mb).ToString("0", CultureInfo.CurrentCulture) + " MB";

        public static string RestoreFailure(string detail)
        {
            if (detail == "damaged") return Get("sg_msg_restore_damaged");
            if (detail == "space") return Get("sg_msg_restore_space");
            return Get("sg_msg_restore_error");
        }
    }
}
