using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    internal static class Texts
    {
        private const float SmallestSize = 20f;

        // The labels of the game's window kit are grey. These colours are easy to read on the dark windows, also at 1080p.
        private static readonly Color Bright = new Color(0.97f, 0.97f, 0.97f);
        private static readonly Color Soft = new Color(0.92f, 0.94f, 0.94f);

        internal static string Get(string key) => Loc._.Text(key);

        internal static string Get(string key, params object[] values) =>
            string.Format(CultureInfo.CurrentCulture, Loc._.Text(key), values);

        /// <summary>
        /// Makes a text of the window kit easy to read. A long translation gets smaller: the game would cut it with "...".
        /// Soft: for an explanation beside the main texts. It is bold, because the thin font of the game loses its light when it is small.
        /// </summary>
        internal static void Fit(TMP_Text text, bool soft = false)
        {
            text.color = soft ? Soft : Bright;
            if (soft) text.fontStyle |= FontStyles.Bold;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = SmallestSize;
            text.enableAutoSizing = true;
        }

        /// <summary>The same for the text of a button, which is bold too.</summary>
        internal static void Fit(Button button)
        {
            TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
            Fit(text);
            text.fontStyle |= FontStyles.Bold;
        }

        /// <summary>The same for the title. Call it right after the game made the window: the title is then its only text.</summary>
        internal static void FitTitle(RectTransform window) => Fit(window.GetComponentInChildren<TMP_Text>(true));
    }
}
