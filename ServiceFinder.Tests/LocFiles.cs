using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ServiceFinder.Tests
{
    /// <summary>Finds and reads the Loc folder of the mod (ServiceFinder/Loc next to this project's parent).</summary>
    internal static class LocFiles
    {
        public static string Folder()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                string candidate = Path.Combine(dir, "ServiceFinder", "Loc");
                if (Directory.Exists(candidate)) return candidate;
                dir = Directory.GetParent(dir)?.FullName;
            }
            throw new DirectoryNotFoundException("ServiceFinder/Loc was not found above " + AppContext.BaseDirectory);
        }

        /// <summary>Reads one language file into a key → text dictionary. Throws when the JSON is not valid.</summary>
        public static Dictionary<string, string> Load(string fileName)
        {
            string json = File.ReadAllText(Path.Combine(Folder(), fileName));
            using JsonDocument doc = JsonDocument.Parse(json);
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (JsonElement entry in doc.RootElement.GetProperty("entries").EnumerateArray())
            {
                result[entry.GetProperty("key").GetString()] = entry.GetProperty("text").GetString();
            }
            return result;
        }

        public static IEnumerable<string> AllFiles()
        {
            foreach (string path in Directory.GetFiles(Folder(), "*.json"))
            {
                yield return Path.GetFileName(path);
            }
        }
    }
}
