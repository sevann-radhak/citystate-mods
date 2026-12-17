using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// The game languages and their number formatting. The names are the game's own names,
    /// which are also the file names in the Loc folder (Loc/&lt;Name&gt;.json).
    /// </summary>
    public static class LanguageCatalog
    {
        /// <summary>Language used when the game language has no file.</summary>
        public const string Fallback = "English";

        public static readonly IReadOnlyList<string> Languages = new[]
        {
            "English",
            "French",
            "Portuguese Brazil",
            "Simplified Chinese",
            "Russian",
            "German",
            "Spanish",
            "Japanese",
            "Italian",
            "Polish",
            "Korean",
            "Turkish",
            "Dutch",
            "Thai",
        };

        /// <summary>
        /// True when the translation was made by machine from the English text (every language but English and Spanish).
        /// The settings window says so under the language name.
        /// </summary>
        public static bool IsMachineTranslated(string language)
        {
            return language != null && language != "English" && language != "Spanish";
        }

        /// <summary>True when the mod ships a translation file for this game language.</summary>
        public static bool IsSupported(string language)
        {
            return language != null && Languages.Contains(language);
        }

        /// <summary>
        /// The language the player picked, or null for the game's language. The settings file stores null as an empty text.
        /// </summary>
        public static string PickedOrNull(string saved)
        {
            return string.IsNullOrWhiteSpace(saved) ? null : saved;
        }

        /// <summary>Culture used for number formatting. Unknown languages use the invariant culture.</summary>
        public static CultureInfo CultureFor(string language)
        {
            return language switch
            {
                "English" => Make("en-US"),
                "Spanish" => Make("es-ES"),
                "French" => Make("fr-FR"),
                "Portuguese Brazil" => Make("pt-BR"),
                "Simplified Chinese" => Make("zh-CN"),
                "Russian" => Make("ru-RU"),
                "German" => Make("de-DE"),
                "Japanese" => Make("ja-JP"),
                "Italian" => Make("it-IT"),
                "Polish" => Make("pl-PL"),
                "Korean" => Make("ko-KR"),
                "Turkish" => Make("tr-TR"),
                "Dutch" => Make("nl-NL"),
                "Thai" => Make("th-TH"),
                _ => CultureInfo.InvariantCulture,
            };
        }

        private static readonly Dictionary<string, CultureInfo> Cache = new();

        private static CultureInfo Make(string name)
        {
            if (Cache.TryGetValue(name, out CultureInfo culture))
            {
                return culture;
            }

            try { culture = new CultureInfo(name); }
            catch (CultureNotFoundException) { culture = CultureInfo.InvariantCulture; }
            Cache[name] = culture;
            return culture;
        }
    }
}
