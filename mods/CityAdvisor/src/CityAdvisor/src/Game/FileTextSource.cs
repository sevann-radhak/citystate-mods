using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Texts from one of the mod's own Loc files (Loc/Language.json). Used when the player picks a language
    /// for the mod that differs from the game's. Keys missing from the file use the game's texts.
    /// If the file cannot be read, the texts the game already parsed (Loc.modTexts) are tried by reflection.
    /// The reason of a failure is kept in <see cref="Problem"/> and logged by the mod.
    /// </summary>
    public sealed class FileTextSource : ITextSource
    {
        private readonly Dictionary<string, string> texts = new(StringComparer.Ordinal);
        private readonly ITextSource fallback;

        public FileTextSource(string path, string language, ITextSource fallback)
        {
            this.fallback = fallback;
            Path = path;
            try
            {
                if (File.Exists(path))
                {
                    FileExists = true;
                    Load(LocJson.Parse(File.ReadAllText(path)));
                }
                else
                {
                    Problem = "file missing";
                }
            }
            catch (Exception e)
            {
                Problem = "file unreadable: " + CityAdvisor.src.Core.Robustness.PathScrub.Clean(e.Message, Home());
            }

            if (texts.Count == 0)
            {
                // Second source: the texts the game parsed from the same files.
                try
                {
                    Load(GameModTexts(language));
                    if (texts.Count > 0)
                    {
                        UsedGameCopy = true;
                    }
                }
                catch (Exception e)
                {
                    Problem = (Problem ?? "no texts") + "; game copy failed: " + e.GetType().Name;
                }
            }
        }

        /// <summary>Path of the file that was read.</summary>
        public string Path { get; }

        /// <summary>True when the file exists.</summary>
        public bool FileExists { get; }

        /// <summary>Number of texts loaded, from the file or the game copy.</summary>
        public int Count => texts.Count;

        /// <summary>True when the texts came from the game's copy because the file gave none.</summary>
        public bool UsedGameCopy { get; }

        /// <summary>Why the texts are missing or incomplete. Null when all went well.</summary>
        public string Problem { get; }

        public bool TryGet(string key, out string text)
        {
            if (texts.TryGetValue(key, out text))
            {
                return true;
            }

            return fallback != null && fallback.TryGet(key, out text);
        }

        private void Load(Dictionary<string, string> entries)
        {
            foreach (KeyValuePair<string, string> entry in entries)
            {
                texts[entry.Key] = entry.Value;
            }
        }

        /// <summary>
        /// Loc.modTexts: the game's own dictionary of the mod's texts, keyed by language name, then by key.
        /// Read by reflection, so a game update that renames it only drops this source.
        /// </summary>
        private static Dictionary<string, string> GameModTexts(string language)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(language))
            {
                return result;
            }

            FieldInfo field = typeof(Loc).GetField("modTexts", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (field == null || !(field.GetValue(null) is IDictionary all) || !all.Contains(language))
            {
                return result;
            }

            if (all[language] is IDictionary byKey)
            {
                foreach (DictionaryEntry e in byKey)
                {
                    if (e.Key is string k && e.Value is string v)
                    {
                        result[k] = v;
                    }
                }
            }
            return result;
        }

        private static string Home()
        {
            try { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
            catch (Exception) { return null; }
        }
    }
}
