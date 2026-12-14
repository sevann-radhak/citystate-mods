using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CityAdvisor.Tests
{
    /// <summary>Finds and reads the Loc folder of the mod (src/CityAdvisor/Loc under the mod folder).</summary>
    internal static class LocFiles
    {
        public static string Folder()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                string candidate = Path.Combine(dir, "src", "CityAdvisor", "Loc");
                if (Directory.Exists(candidate)) return candidate;
                dir = Directory.GetParent(dir)?.FullName;
            }
            throw new DirectoryNotFoundException("src/CityAdvisor/Loc was not found above " + AppContext.BaseDirectory);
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
