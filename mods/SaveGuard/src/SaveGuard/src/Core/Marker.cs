using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SaveGuard.Core
{
    // The loading marker: written before a load, removed when the load is confirmed or has failed.
    // A marker that a session finds at its start stays until the first scene is ready.
    internal static class Marker
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public static void Write(string path, OpeningSave save)
        {
            var sb = new StringBuilder();
            sb.Append("slot=").Append(Clean(save.Slot)).Append('\n');
            sb.Append("city=").Append(Clean(save.City)).Append('\n');
            sb.Append("ticks=").Append(save.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (save.Quit) sb.Append("quit=1\n");
            foreach (var change in save.Changes) sb.Append("change=").Append(Clean(change)).Append('\n');
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AtomicFile.Write(path, Utf8.GetBytes(sb.ToString()));
        }

        // A marker that cannot be read gives City "": the game starts without a city.
        public static OpeningSave Read(string path)
        {
            var result = new OpeningSave();
            try
            {
                var lines = Utf8.GetString(File.ReadAllBytes(path)).Split('\n');
                var changes = new List<string>();
                long ticks;
                bool hasTicks = false;
                foreach (var raw in lines)
                {
                    string line = raw.TrimEnd('\r');
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string key = line.Substring(0, eq);
                    string value = line.Substring(eq + 1);
                    if (key == "slot") result.Slot = value;
                    else if (key == "city") result.City = value;
                    else if (key == "ticks")
                    {
                        hasTicks = long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out ticks);
                        result.Ticks = hasTicks ? ticks : 0;
                    }
                    else if (key == "quit") result.Quit = value == "1";
                    else if (key == "change") changes.Add(value);
                }
                result.Changes = changes.ToArray();
                if (!hasTicks || result.City.Length == 0) result.City = "";
            }
            catch (IOException) { result.City = ""; }
            catch (UnauthorizedAccessException) { result.City = ""; }
            return result;
        }

        private static string Clean(string text)
        {
            if (text == null) return "";
            return text.Replace('\r', ' ').Replace('\n', ' ');
        }
    }
}
