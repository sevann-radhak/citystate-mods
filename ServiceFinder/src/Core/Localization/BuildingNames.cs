using System;
using System.Collections.Generic;

namespace ServiceFinder.src.Core.Localization
{
    /// <summary>
    /// Short names of the game's building types, for the lists and the map labels. Only the known long names
    /// are shortened; any other name is returned unchanged, so a new or translated name is never cut wrongly.
    /// A trailing number ("#4") is kept as it is.
    /// </summary>
    public static class BuildingNames
    {
        private static readonly Dictionary<string, string> Short = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Educación primaria"] = "Primaria",
            ["Educación secundaria"] = "Secundaria",
            ["Educación universitaria"] = "Universidad",
            ["Comisaría de policía"] = "Policía",
            ["Cochera de autobuses"] = "Cochera",
        };

        /// <summary>The short name of a game type name, e.g. "Educación primaria #4" becomes "Primaria #4".</summary>
        public static string Shorten(string gameName)
        {
            if (string.IsNullOrWhiteSpace(gameName))
            {
                return gameName;
            }

            string name = gameName.Trim();
            int hash = name.LastIndexOf('#');
            string baseName = hash > 0 ? name.Substring(0, hash).TrimEnd() : name;
            string suffix = hash > 0 ? name.Substring(hash) : string.Empty;

            if (!Short.TryGetValue(baseName, out string shortName))
            {
                return gameName;
            }

            return suffix.Length > 0 ? shortName + " " + suffix : shortName;
        }
    }
}
