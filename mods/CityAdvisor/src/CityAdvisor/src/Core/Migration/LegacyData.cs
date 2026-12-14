using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CityAdvisor.src.Core.Migration
{
    /// <summary>
    /// Finds the data of this mod under its old name, Service Finder. The game keeps the settings and the city
    /// data of a mod in folders named by the mod's id, and the renamed mod gets a new id. Files are only read
    /// or copied here; nothing is deleted.
    /// </summary>
    public static class LegacyData
    {
        public const string OldFolderName = "Service Finder";
        public const string SettingsFile = "settings.json";

        private static readonly Regex IdPattern = new("\"id\"\\s*:\\s*\"([0-9A-Za-z_-]+)\"");

        /// <summary>Setting names that only this mod writes together.</summary>
        private static readonly string[] SettingNames = { "\"levelKey\"", "\"ringOpacity\"", "\"subTypes\"" };

        /// <summary>True when the old mod is still installed: the game then loads two copies.</summary>
        public static bool OldModInstalled(string modsFolder)
        {
            return Directory.Exists(Path.Combine(modsFolder, OldFolderName));
        }

        /// <summary>
        /// The old mod's id: from its manifest, or, when the player already deleted the mod, from the saved
        /// settings that have this mod's setting names. Null when there is none.
        /// </summary>
        /// <param name="modsFolder">The game's Mods folder.</param>
        /// <param name="settingsFolder">This mod's own settings folder, inside the folder of all mods' settings.</param>
        public static string FindOldId(string modsFolder, string settingsFolder)
        {
            string manifest = Path.Combine(modsFolder, OldFolderName, "mod.json");
            if (File.Exists(manifest))
            {
                Match match = IdPattern.Match(File.ReadAllText(manifest));
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
            }

            string own = Clean(settingsFolder);
            string root = Path.GetDirectoryName(own);
            return !Directory.Exists(root)
                ? null
                : Directory.GetDirectories(root)
                    .Where(d => !string.Equals(Path.GetFullPath(d), own, StringComparison.OrdinalIgnoreCase))
                    .Where(d => HasOurSettings(Path.Combine(d, SettingsFile)))
                    .OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, SettingsFile)))
                    .Select(d => Path.GetFileName(d))
                    .FirstOrDefault();
        }

        /// <summary>Copies the old settings when this mod has none yet. Returns true when a file was copied.</summary>
        public static bool CopySettings(string settingsFolder, string oldId)
        {
            string target = Path.Combine(settingsFolder, SettingsFile);
            if (string.IsNullOrEmpty(oldId) || File.Exists(target))
            {
                return false;
            }

            string source = Path.Combine(Path.GetDirectoryName(Clean(settingsFolder)), oldId, SettingsFile);
            if (!File.Exists(source))
            {
                return false;
            }

            _ = Directory.CreateDirectory(settingsFolder);
            File.Copy(source, target);
            return true;
        }

        /// <summary>
        /// The old mod's data folder inside a saved city (core/mods/id). Null when this mod already has the file
        /// there, or when the old one is missing.
        /// </summary>
        public static string OldCityFolder(string saveFolder, string ownId, string oldId, string fileName)
        {
            if (string.IsNullOrEmpty(saveFolder) || string.IsNullOrEmpty(oldId))
            {
                return null;
            }

            string mods = Path.Combine(saveFolder, "core", "mods");
            string old = Path.Combine(mods, oldId);
            return !File.Exists(Path.Combine(mods, ownId, fileName)) && File.Exists(Path.Combine(old, fileName)) ? old : null;
        }

        /// <summary>The mod id that a settings folder is named after.</summary>
        public static string IdOf(string settingsFolder)
        {
            return Path.GetFileName(Clean(settingsFolder));
        }

        private static string Clean(string folder)
        {
            return Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static bool HasOurSettings(string path)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            string json = File.ReadAllText(path);
            return SettingNames.All(n => json.Contains(n));
        }
    }
}
