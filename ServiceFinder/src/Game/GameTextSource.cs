using ServiceFinder.src.Core.Localization;

namespace ServiceFinder.src.Game
{
    /// <summary>
    /// Reads texts from the game's localization (Loc._). The game already applies the current
    /// language, the mod's own files and the English fallback.
    /// </summary>
    public sealed class GameTextSource : ITextSource
    {
        public bool TryGet(string key, out string text)
        {
            text = null;
            if (Loc._ == null)
            {
                return false;
            }

            string value = Loc._.Text(key);
            // The game returns "'key'" when no text exists for the key.
            if (string.IsNullOrEmpty(value) || value == "'" + key + "'")
            {
                return false;
            }

            text = value;
            return true;
        }

        /// <summary>Current game language name, e.g. "Spanish". Null when the game is not ready.</summary>
        public static string CurrentLanguage => Loc._ != null ? Loc._.Language : null;
    }
}
