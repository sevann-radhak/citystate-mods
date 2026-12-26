using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using CityChallenges.Core;

namespace CityChallenges.Game
{
    /// <summary>
    /// The texts of the mod. Reads Loc/&lt;game language&gt;.json, or English.json when that file is missing or bad.
    /// A key missing in the language file is taken from English. Reloaded when the game language changes.
    /// </summary>
    internal static class ModTexts
    {
        private const string FallbackFile = "English.json";

        private static string folder;
        private static TextTable english;
        private static TextTable table;

        /// <summary>The texts in use: the game language, with English for any key the language file lacks.</summary>
        internal static TextTable Table
        {
            get { return table ?? (table = new TextTable(new Dictionary<string, string>())); }
        }

        /// <summary>Reads the English file and the language file. Call it at load and at each scene start.</summary>
        internal static void Load(string modFolder)
        {
            folder = modFolder;
            english = ReadFile(FallbackFile);
            Reload();
        }

        /// <summary>Reads the file of the language the game uses now. Keeps English when the language file cannot be read.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Reload()
        {
            if (english == null) english = ReadFile(FallbackFile);
            string language = GameLanguage();
            TextTable languageTable = string.IsNullOrEmpty(language) ? null : ReadFile(language + ".json");

            var merged = new Dictionary<string, string>();
            if (english != null)
            {
                foreach (string key in english.Keys) merged[key] = english.Get(key);
            }
            if (languageTable != null)
            {
                foreach (string key in languageTable.Keys) merged[key] = languageTable.Get(key);
            }
            table = new TextTable(merged);
        }

        /// <summary>The text of a key with its placeholders filled. "[key]" when no file has the key.</summary>
        internal static string Get(string key, params object[] args)
        {
            return Table.Get(key, args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GameLanguage()
        {
            return Loc._ != null ? Loc._.Language : null;
        }

        /// <summary>A language file of the mod's Loc folder. Null when it is missing or bad (the reason is logged).</summary>
        private static TextTable ReadFile(string fileName)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            string path = Path.Combine(folder, "Loc", fileName);
            try
            {
                if (!File.Exists(path)) return null;
                return TextTable.Parse(File.ReadAllText(path));
            }
            catch (Exception error)
            {
                ModLog.Warning("City Challenges: the texts in " + fileName + " could not be read (" + error.GetType().Name + ").");
                return null;
            }
        }
    }
}
