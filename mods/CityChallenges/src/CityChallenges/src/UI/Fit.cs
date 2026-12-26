using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityChallenges.UI
{
    /// <summary>
    /// A text that is too long for its place gets smaller. The game would cut it with "...".
    /// The main texts are bright and bold: the grey text of the game's kit is hard to read at 1080p.
    /// </summary>
    internal static class Fit
    {
        private const float Smallest = 18f;

        private static readonly Color Bright = new Color(0.97f, 0.97f, 0.97f);
        private static readonly Color Soft = new Color(0.92f, 0.94f, 0.94f);

        internal static void MainText(TMP_Text text)
        {
            text.color = Bright;
            text.fontStyle |= FontStyles.Bold;
            Shrink(text);
        }

        internal static void SmallText(TMP_Text text)
        {
            text.color = Soft;
            text.fontStyle |= FontStyles.Bold;
            Shrink(text);
        }

        /// <summary>A bold, bright label for a button. A selected button has black text (it is on a light background).</summary>
        internal static Button Label(Button button, bool selected = false)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            Shrink(label);
            label.color = selected ? Color.black : Bright;
            label.fontStyle |= FontStyles.Bold;
            return button;
        }

        /// <summary>Every text of the window becomes bright, except the black ones (they are on a light background).</summary>
        internal static void Readable(RectTransform root)
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.fontStyle |= FontStyles.Bold;
                Color c = text.color;
                if (c.r < 0.2f && c.g < 0.2f && c.b < 0.2f) continue;
                text.color = Bright;
            }
        }

        private static void Shrink(TMP_Text text)
        {
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Smallest;
            text.enableAutoSizing = true;
        }
    }
}
