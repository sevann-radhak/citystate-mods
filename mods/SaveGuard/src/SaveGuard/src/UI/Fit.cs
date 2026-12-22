using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SaveGuard.UI
{
    // A text that is too long for its place gets smaller. The game would cut it with "...".
    internal static class Fit
    {
        private const float Smallest = 18f;

        // The labels of the game's kit are grey. The main texts are as bright as the lists of the game: easy to read at 1080p.
        private static readonly Color Bright = new Color(0.9f, 0.9f, 0.9f);

        public static void MainText(TMP_Text text)
        {
            text.color = Bright;
            Text(text);
        }

        public static void Text(TMP_Text text)
        {
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Smallest;
            text.enableAutoSizing = true;
        }

        public static Button Text(Button button)
        {
            Text(button.GetComponentInChildren<TMP_Text>(true));
            return button;
        }
    }
}
