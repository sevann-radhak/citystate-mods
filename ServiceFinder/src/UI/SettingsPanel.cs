using System;
using System.Collections.Generic;
using ServiceFinder.src.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace ServiceFinder.src.UI
{
    /// <summary>
    /// Options window opened from the gear of the panel: the language of the mod (or the game's own),
    /// the ring strength, the icon place and a reset of everything. Choices are applied at once.
    /// The window height follows its content, so every button stays inside the window. The gear toggles it.
    /// </summary>
    public sealed class SettingsPanel
    {
        private const float Width = 720f;
        private const float Margin = -24f;     // The window content starts 48 px in: -24 puts the text 24 px from the edge
        private const float InnerWidth = 672f;
        private const float Gap = 12f;
        private const float RowHeight = 60f;
        private const float RowPitch = RowHeight + Gap;
        private const float TitleAndFooter = 168f;   // Kit window: title bar above the content, margin below

        private GameObject window;
        private bool confirming;

        // The arguments of the last Open, so the window can be rebuilt (confirmation row) in place.
        private string title;
        private IReadOnlyList<string> languages;
        private string current;
        private Action<string> onLanguage;
        private Action onReset;
        private Action onResetAll;
        private Func<string, string> text;
        private Func<string> ringText;
        private Action<int> onRingStep;

        public bool IsOpen => window != null;

        /// <summary>Closes the window when open, opens it when closed (the gear toggles it).</summary>
        public void Toggle(string title, IReadOnlyList<string> languages, string current,
            Action<string> onLanguage, Action onReset, Action onResetAll, Func<string, string> text,
            Func<string> ringText, Action<int> onRingStep)
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            Open(title, languages, current, onLanguage, onReset, onResetAll, text, ringText, onRingStep);
        }

        /// <param name="current">The language picked now; null = follow the game's language.</param>
        /// <param name="onLanguage">Gets the language name, or null for "same as the game".</param>
        /// <param name="ringText">The current ring strength as text, e.g. "Ring strength: 8 %".</param>
        /// <param name="onRingStep">Gets +1 or -1: one step of the ring strength.</param>
        /// <param name="onResetAll">Restores every setting to its default (after the confirmation line).</param>
        public void Open(string title, IReadOnlyList<string> languages, string current,
            Action<string> onLanguage, Action onReset, Action onResetAll, Func<string, string> text,
            Func<string> ringText, Action<int> onRingStep)
        {
            if (window != null || SGModUIResources._ == null)
            {
                return;
            }

            this.title = title;
            this.languages = languages;
            this.current = current;
            this.onLanguage = onLanguage;
            this.onReset = onReset;
            this.onResetAll = onResetAll;
            this.text = text;
            this.ringText = ringText;
            this.onRingStep = onRingStep;
            confirming = false;
            Build();
        }

        public void Close()
        {
            if (window == null)
            {
                return;
            }

            GameObject closing = window;
            window = null;
            SGModUIResources.CloseWindow(closing);
        }

        /// <summary>Builds the window from the stored arguments. The height follows the rows shown.</summary>
        private void Build()
        {
            if (window != null)
            {
                GameObject old = window;
                window = null;
                SGModUIResources.CloseWindow(old);
            }

            SGModUIResources kit = SGModUIResources._;
            int count = languages.Count;
            int rows = (count + 2) / 2;                 // Languages in two columns, plus "follow the game"

            // Vertical layout, computed from the rows so nothing overlaps or leaves the window.
            float languageTitle = 24f;
            float gridTop = languageTitle + 52f;
            float gridBottom = gridTop + rows * RowPitch - Gap;
            float ringTop = gridBottom + 28f;           // Label, value, then the two step buttons
            float ringButtonsTop = ringTop + 96f;
            float iconTop = ringButtonsTop + RowPitch + 16f;
            float resetAllTop = iconTop + RowPitch;
            float confirmTop = resetAllTop + RowPitch;  // Only when confirming
            float contentBottom = confirming ? confirmTop + RowHeight * 2f + Gap : resetAllTop + RowHeight;
            float contentHeight = contentBottom + 24f;

            RectTransform w = kit.CreateWindow(title, Width, contentHeight + TitleAndFooter, out RectTransform content, () => window = null);
            window = w.gameObject;
            ServicePanel.StyleTitle(w);
            _ = ServicePanel.Box(content, -48f, -12f, Width, contentHeight + 24f, Palette.Sheet);
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            float fullWidth = InnerWidth;
            float half = (fullWidth - Gap) / 2f;

            ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigLanguage) + "</b>", Margin, languageTitle, (int)fullWidth, 44, 32);

            // The game's languages in two columns, then "same as the game" as the last choice.
            for (int i = 0; i <= count; i++)
            {
                string language = i < count ? languages[i] : null;
                string label = language ?? text(TextKeys.ConfigFollowGame);
                bool active = language == current;
                float x = Margin + (i % 2) * (half + Gap);
                float y = gridTop + (i / 2) * RowPitch;
                Image bg = ServicePanel.Box(content, x, y, half, RowHeight,
                    active ? Palette.ActiveButton : Palette.ButtonBackground, () =>
                    {
                        Close();
                        onLanguage(language);
                    });
                TMPro.TextMeshProUGUI name = ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>",
                    8, 0, (int)half - 16, (int)RowHeight, 28, TMPro.TextAlignmentOptions.Center);
                name.color = active ? Palette.InkOnActive : Palette.Ink;
            }

            // Ring strength: label, value, and two step buttons.
            ServicePanel.Text(content, "<b>" + text(TextKeys.SettingsRingStrength) + "</b>", Margin, ringTop, (int)fullWidth, 44, 32);
            TMPro.TextMeshProUGUI value = ServicePanel.Text(content, ringText(), Margin, ringTop + 48f, (int)fullWidth, 40, 28);
            value.color = Palette.Ink;
            float stepWidth = 120f;
            Image minus = ServicePanel.Box(content, Margin, ringButtonsTop, stepWidth, RowHeight, Palette.ButtonBackground, () =>
            {
                onRingStep(-1);
                value.text = ringText();
            });
            Button(minus, "-");
            Image plus = ServicePanel.Box(content, Margin + stepWidth + Gap, ringButtonsTop, stepWidth, RowHeight, Palette.ButtonBackground, () =>
            {
                onRingStep(1);
                value.text = ringText();
            });
            Button(plus, "+");

            // Icon place, then reset everything (with a confirmation line).
            Image icon = ServicePanel.Box(content, Margin, iconTop, fullWidth, RowHeight, Palette.ButtonBackground, () => onReset());
            Button(icon, text(TextKeys.ConfigResetIcon));

            Image all = ServicePanel.Box(content, Margin, resetAllTop, fullWidth, RowHeight, Palette.ButtonBackground, () =>
            {
                confirming = true;
                Build();
            });
            Button(all, text(TextKeys.ConfigResetAll));

            if (confirming)
            {
                TMPro.TextMeshProUGUI question = ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigResetConfirm) + "</b>",
                    Margin, confirmTop, (int)fullWidth, (int)RowHeight, 28);
                question.enableWordWrapping = true;
                question.color = Palette.Ink;

                float yesTop = confirmTop + RowHeight + Gap;
                Image yes = ServicePanel.Box(content, Margin, yesTop, half, RowHeight, Palette.ActiveButton, () =>
                {
                    Close();
                    onResetAll();
                });
                Button(yes, text(TextKeys.ConfigResetYes), Palette.InkOnActive);

                Image no = ServicePanel.Box(content, Margin + half + Gap, yesTop, half, RowHeight, Palette.ButtonBackground, () =>
                {
                    confirming = false;
                    Build();
                });
                Button(no, text(TextKeys.ConfigResetNo));
            }
        }

        /// <summary>A centred label that is shrunk, then cut with an ellipsis, so it never leaves its button.</summary>
        private static void Button(Image bg, string label, Color? color = null)
        {
            TMPro.TextMeshProUGUI t = ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>",
                8, 0, (int)bg.rectTransform.sizeDelta.x - 16, (int)bg.rectTransform.sizeDelta.y, 30, TMPro.TextAlignmentOptions.Center);
            t.color = color ?? Palette.Ink;
        }
    }
}
