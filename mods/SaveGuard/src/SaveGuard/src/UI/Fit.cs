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
        private static readonly Color Bright = new Color(0.97f, 0.97f, 0.97f);
        private static readonly Color Soft = new Color(0.92f, 0.94f, 0.94f);

        public static void MainText(TMP_Text text)
        {
            text.color = Bright;
            Text(text);
        }

        // The font of the kit is thin: at 1080p a small text is only clear in bold.
        public static void SmallText(TMP_Text text)
        {
            text.color = Soft;
            text.fontStyle |= FontStyles.Bold;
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

        // The game fades the label of a button that cannot be used: no other color is needed.
        public static Button Label(Button button, bool selected = false)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            Text(label);
            label.color = selected ? Color.black : Bright;
            label.fontStyle |= FontStyles.Bold;
            return button;
        }

        // Every text of the window becomes bright, except the black ones (they are on a light background).
        public static void Readable(RectTransform root)
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.fontStyle |= FontStyles.Bold;
                Color c = text.color;
                if (c.r < 0.2f && c.g < 0.2f && c.b < 0.2f) continue;
                text.color = Bright;
            }
        }
    }
}
