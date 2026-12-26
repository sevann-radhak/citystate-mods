using CityAdvisor.src.Core.Settings;
using System;
using System.IO;
using System.Text;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Reads and writes settings.json in the mod's folder. The text format is <see cref="SettingsJson"/>: the game's JsonUtility
    /// is not used (it loses the lists of the mod's classes).
    /// </summary>
    public static class SettingsStore
    {
        public const string FileName = "settings.json";
        public const string BackupSuffix = ".bak";

        public enum LoadResult
        {
            /// <summary>No file: the defaults. Not a reset.</summary>
            Missing,
            /// <summary>The file was read.</summary>
            Loaded,
            /// <summary>The file exists but cannot be read: the defaults. It is not written again until a setting changes.</summary>
            Damaged,
        }

        /// <summary>2.0.0: the theme of a new player, and of "Reset all": dark (UiTheme.Dark).</summary>
        public const int NewPlayerTheme = 1;

        /// <summary>
        /// 2.0.0: the theme to start with. No file: a new player, so dark. With a file (also a damaged one) the theme of the settings
        /// stays, so an update never changes the look of a player who had light.
        /// </summary>
        public static int StartTheme(LoadResult loaded, int theme)
        {
            return loaded == LoadResult.Missing ? NewPlayerTheme : Math.Max(0, Math.Min(1, theme));
        }

        /// <summary>Fills <paramref name="target"/> from the file of the folder. It never throws.</summary>
        public static LoadResult Load(string folder, CityAdvisorSettings target)
        {
            string path = Path.Combine(folder ?? "", FileName);
            try
            {
                if (!File.Exists(path))
                {
                    return LoadResult.Missing;
                }
                string text = File.ReadAllText(path, Encoding.UTF8);
                return SettingsJson.TryRead(text, target) ? LoadResult.Loaded : LoadResult.Damaged;
            }
            catch (Exception)
            {
                return LoadResult.Damaged;
            }
        }

        /// <summary>
        /// Writes the file the way the game does (SGPackage.TryWriteFile): the folder is made on the first run, and the text goes to a
        /// temporary file first, so a write that stops half way does not damage the settings.
        /// Throws when the disk refuses: the caller writes one line to the log.
        /// </summary>
        /// <param name="folder">SGCodeMod.SettingsFolder.</param>
        /// <param name="settings">The choices to write.</param>
        /// <param name="keepDamaged">True: the file there could not be read. It is copied to settings.json.bak first.</param>
        public static void Save(string folder, CityAdvisorSettings settings, bool keepDamaged = false)
        {
            string path = Path.Combine(folder ?? "", FileName);
            string temp = path + ".tmp";
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }
            if (keepDamaged && File.Exists(path))
            {
                File.Copy(path, path + BackupSuffix, true);
            }
            try
            {
                File.WriteAllText(temp, SettingsJson.Write(settings), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            catch (Exception)
            {
                try { File.Delete(temp); }
                catch (Exception) { /* The first error is the one to report. */ }
                throw;
            }
        }
    }
}
