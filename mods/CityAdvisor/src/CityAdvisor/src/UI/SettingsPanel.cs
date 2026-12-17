using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// Options window opened from the gear of the panel: the language of the mod (or the game's own),
    /// the ring strength, the map layers, the icon place and a reset of everything. Choices are applied at once.
    /// The window height follows its content, so every button stays inside the window. The gear toggles it.
    /// </summary>
    public sealed class SettingsPanel
    {
        /// <summary>One on/off choice of the "Map layers" group. A choice that is not available is grey, with a tooltip.</summary>
        public sealed class LayerToggle
        {
            public string Label;
            public Func<bool> IsOn;
            public Action<bool> Set;
            public bool Available = true;
            public string UnavailableTip;
            /// <summary>Toggles with the same group form one row: the group name, then its choices (v8.4 fleets).</summary>
            public string Group;
        }

        /// <summary>The 1.2.1 rows: the theme (Light | Dark, with its NEW chip).</summary>
        public sealed class Extras
        {
            /// <summary>0 = light, 1 = dark.</summary>
            public Func<int> Theme;
            public Action<int> SetTheme;
            public Func<bool> ThemeChipVisible;
            public Action DismissThemeChip;
        }

        private const float Width = 760f;
        private const float Margin = 0f;       // The rows are drawn inside the scroll list: x = 0 is its left edge
        private const float InnerWidth = 590f; // Room for the scroll bar on the right
        private const float Gap = 12f;
        private const float RowHeight = 60f;

        /// <summary>The language buttons are taller: a machine translation says so on a second line.</summary>
        private const float LanguageHeight = 76f;
        private const float LanguagePitch = LanguageHeight + Gap;
        private const float RowPitch = RowHeight + Gap;
        private const float TitleAndFooter = 168f;   // Kit window: title bar above the content, margin below

        private GameObject window;
        private bool confirming;
        private float savedScroll;   // The list keeps its place when the window is built again (text size, theme, layers)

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
        private Func<string> textSizeText;
        private Action<int> onTextStep;
        private IReadOnlyList<LayerToggle> layers = Array.Empty<LayerToggle>();
        private Action onShowTour;
        private Extras extras;

        public bool IsOpen => window != null;

        /// <summary>Closes the window when open, opens it when closed (the gear toggles it).</summary>
        public void Toggle(string title, IReadOnlyList<string> languages, string current,
            Action<string> onLanguage, Action onReset, Action onResetAll, Func<string, string> text,
            Func<string> ringText, Action<int> onRingStep, Func<string> textSizeText, Action<int> onTextStep,
            IReadOnlyList<LayerToggle> layers, Action onShowTour, Extras extras)
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            Open(title, languages, current, onLanguage, onReset, onResetAll, text, ringText, onRingStep, textSizeText, onTextStep, layers, onShowTour, extras);
        }

        /// <param name="current">The language picked now; null = follow the game's language.</param>
        /// <param name="onLanguage">Gets the language name, or null for "same as the game".</param>
        /// <param name="ringText">The current ring strength as text, e.g. "Ring strength: 8 %".</param>
        /// <param name="onRingStep">Gets +1 or -1: one step of the ring strength; 0: the default strength.</param>
        /// <param name="textSizeText">The current text size as text, e.g. "Text size: 100 %".</param>
        /// <param name="onTextStep">Gets +1 or -1: one step of the text size; 0: the default size.</param>
        /// <param name="onResetAll">Restores every setting to its default (after the confirmation line).</param>
        /// <param name="onShowTour">Shows the welcome tour again: the window closes first, then the tour opens.</param>
        public void Open(string title, IReadOnlyList<string> languages, string current,
            Action<string> onLanguage, Action onReset, Action onResetAll, Func<string, string> text,
            Func<string> ringText, Action<int> onRingStep, Func<string> textSizeText, Action<int> onTextStep,
            IReadOnlyList<LayerToggle> layers, Action onShowTour, Extras extras)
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
            this.textSizeText = textSizeText;
            this.onTextStep = onTextStep;
            this.layers = layers ?? Array.Empty<LayerToggle>();
            this.onShowTour = onShowTour;
            this.extras = extras;
            confirming = false;
            savedScroll = 0f;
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
                ScrollRect oldScroll = window.GetComponentInChildren<ScrollRect>(true);
                savedScroll = oldScroll != null ? oldScroll.content.anchoredPosition.y : 0f;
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
            float gridBottom = gridTop + rows * LanguagePitch - Gap;
            float ringTop = gridBottom + 28f;           // Label, value, then the two step buttons
            float ringButtonsTop = ringTop + 96f;
            float textTop = ringButtonsTop + RowPitch + 16f;   // Text size: label, value, then -, + and reset
            float textButtonsTop = textTop + 96f;
            float themeTop = textButtonsTop + RowPitch + 16f;     // Theme: title (with its NEW chip), then Light | Dark
            float themeButtonsTop = themeTop + 52f;
            float layersTop = extras != null ? themeButtonsTop + RowPitch + 16f : textButtonsTop + RowPitch + 16f;   // "Map layers": title, then the choices in two columns
            List<LayerToggle> plain = layers.Where(l => l.Group == null).ToList();
            List<IGrouping<string, LayerToggle>> groups = layers.Where(l => l.Group != null).GroupBy(l => l.Group).ToList();
            int layerRows = (plain.Count + 1) / 2;
            float layersGrid = layersTop + 52f;
            float fleetTop = layersGrid + (layerRows * RowPitch) + 16f;   // "Vehicles on the map": title, then one row per fleet
            float fleetGrid = fleetTop + 52f;
            float layersBottom = groups.Count > 0 ? fleetGrid + (groups.Count * RowPitch) + 16f : fleetTop;
            float tourTop = layers.Count > 0 ? layersBottom : layersTop;   // "Show the welcome tour again"
            float iconTop = tourTop + RowPitch;   // "Reset icon position", under the tour button
            float resetAllTop = iconTop + RowPitch;
            float confirmTop = resetAllTop + RowPitch;  // Only when confirming
            float contentBottom = confirming ? confirmTop + RowHeight * 2f + Gap : resetAllTop + RowHeight;
            float contentHeight = contentBottom + 24f;

            // The window never grows past the game canvas (canvas height - 80): the title bar with the close X stays on
            // screen, and the rows scroll when they do not fit.
            float windowHeight = Mathf.Min(contentHeight + 16f + TitleAndFooter, GameCanvas.Height - PanelLayout.ScreenMargin);
            float areaHeight = windowHeight - TitleAndFooter;

            RectTransform w = kit.CreateWindow(title, Width, windowHeight, out RectTransform shell, () => window = null);
            window = w.gameObject;
            ServicePanel.StyleTitle(w);
            _ = ServicePanel.Box(shell, -48f, -12f, Width, areaHeight + 24f, Palette.Sheet);
            ScrollRect scroll = kit.CreateScrollList(shell, 0f, 0f, Width - 96f, areaHeight, out RectTransform listRows);
            Image scrollBackground = scroll.GetComponent<Image>();
            if (scrollBackground != null)
            {
                scrollBackground.sprite = null;
                scrollBackground.color = Palette.Sheet;
            }
            RectTransform content = SGModUIResources.AddRow(listRows, contentHeight);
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
                float y = gridTop + (i / 2) * LanguagePitch;
                Image bg = ServicePanel.Box(content, x, y, half, LanguageHeight,
                    active ? Palette.ActiveButton : Palette.ButtonBackground, () =>
                    {
                        Close();
                        onLanguage(language);
                    });
                bool machine = LanguageCatalog.IsMachineTranslated(language);
                TMPro.TextMeshProUGUI name = machine
                    ? ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>", 8, 6, (int)half - 16, 40, 28, TMPro.TextAlignmentOptions.Center)
                    : ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>", 8, 0, (int)half - 16, (int)LanguageHeight, 28, TMPro.TextAlignmentOptions.Center);
                name.color = active ? Palette.InkOnActive : Palette.Ink;
                if (machine)
                {
                    // Under the name, smaller: the translation was made by machine from the English text.
                    TMPro.TextMeshProUGUI note = ServicePanel.Text((RectTransform)bg.transform, text(TextKeys.SettingsMachine), 8, 46, (int)half - 16, 26, 20,
                        TMPro.TextAlignmentOptions.Center);
                    note.color = active ? Palette.InkOnActive : Palette.InkMuted;
                }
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
            float resetLeft = (stepWidth + Gap) * 2f;
            Image ringReset = ServicePanel.Box(content, Margin + resetLeft, ringButtonsTop, fullWidth - resetLeft, RowHeight, Palette.ButtonBackground, () =>
            {
                onRingStep(0);
                value.text = ringText();
            });
            Button(ringReset, text(TextKeys.ConfigTextSizeReset));

            // Text size of the panels: the same steps, and a reset. The window is built again in the new size.
            ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigTextSize) + "</b>", Margin, textTop, (int)fullWidth, 44, 32);
            ServicePanel.Text(content, textSizeText(), Margin, textTop + 48f, (int)fullWidth, 40, 28).color = Palette.Ink;
            Image smaller = ServicePanel.Box(content, Margin, textButtonsTop, stepWidth, RowHeight, Palette.ButtonBackground, () => StepText(-1));
            Button(smaller, "-");
            Image larger = ServicePanel.Box(content, Margin + stepWidth + Gap, textButtonsTop, stepWidth, RowHeight, Palette.ButtonBackground, () => StepText(1));
            Button(larger, "+");
            Image textReset = ServicePanel.Box(content, Margin + resetLeft, textButtonsTop, fullWidth - resetLeft, RowHeight, Palette.ButtonBackground,
                () => StepText(0));
            Button(textReset, text(TextKeys.ConfigTextSizeReset));

            // Theme: Light | Dark. The window is built again in the new theme by the host (its windows follow the theme).
            if (extras != null)
            {
                TMPro.TextMeshProUGUI themeLabel = ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigTheme) + "</b>", Margin, themeTop, (int)fullWidth - 130, 44, 32);
                if (extras.ThemeChipVisible != null && extras.ThemeChipVisible())
                {
                    float labelWidth = Mathf.Min(themeLabel.preferredWidth, fullWidth - 260f);
                    ServicePanel.NewChip(content, Margin + labelWidth + 16f, themeTop + 4f, text(TextKeys.NewChip));
                }
                int theme = extras.Theme();
                Image light = ServicePanel.Box(content, Margin, themeButtonsTop, half, RowHeight,
                    theme == 0 ? Palette.ActiveButton : Palette.ButtonBackground, () => ChooseTheme(0));
                Button(light, text(TextKeys.ConfigThemeLight), theme == 0 ? Palette.InkOnActive : null);
                Image dark = ServicePanel.Box(content, Margin + half + Gap, themeButtonsTop, half, RowHeight,
                    theme == 1 ? Palette.ActiveButton : Palette.ButtonBackground, () => ChooseTheme(1));
                Button(dark, text(TextKeys.ConfigThemeDark), theme == 1 ? Palette.InkOnActive : null);
            }

            // Map layers: each one on or off. The window stays open; only the clicked button changes.
            if (layers.Count > 0)
            {
                ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigMapLayers) + "</b>", Margin, layersTop, (int)fullWidth, 44, 32);
                for (int i = 0; i < plain.Count; i++)
                {
                    LayerToggle layer = plain[i];
                    float x = Margin + (i % 2) * (half + Gap);
                    float y = layersGrid + (i / 2) * RowPitch;
                    LayerButton(content, layer, x, y, half);
                }
            }

            // Vehicles: per fleet its name, then show, parked and in the view of all.
            if (groups.Count > 0)
            {
                ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigFleets) + "</b>", Margin, fleetTop, (int)fullWidth, 44, 32);
                const float nameWidth = 210f;
                for (int g = 0; g < groups.Count; g++)
                {
                    float y = fleetGrid + (g * RowPitch);
                    TMPro.TextMeshProUGUI name = ServicePanel.Text(content, "<b>" + groups[g].Key + "</b>", Margin, y, (int)nameWidth, (int)RowHeight, 27,
                        TMPro.TextAlignmentOptions.Left);
                    name.color = Palette.Ink;
                    List<LayerToggle> choices = groups[g].ToList();
                    float width = (fullWidth - nameWidth - (choices.Count * Gap)) / Mathf.Max(1, choices.Count);
                    for (int i = 0; i < choices.Count; i++)
                    {
                        LayerButton(content, choices[i], Margin + nameWidth + Gap + (i * (width + Gap)), y, width, 24);
                    }
                }
            }

            // The welcome tour again: this window closes, the tour opens at its first step.
            Image tour = ServicePanel.Box(content, Margin, tourTop, fullWidth, RowHeight, Palette.ButtonBackground, () =>
            {
                Close();
                onShowTour();
            });
            Button(tour, text(TextKeys.ConfigShowTour));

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

            // Back to where the list was (a rebuild after a click must not jump to the top).
            float maxScroll = Mathf.Max(0f, contentHeight - areaHeight + 16f);
            scroll.content.anchoredPosition = new Vector2(0f, Mathf.Min(savedScroll, maxScroll));
        }

        /// <summary>A click on Light or Dark. The first click on the row also takes the NEW chip away. The host rebuilds this window.</summary>
        private void ChooseTheme(int theme)
        {
            extras.DismissThemeChip?.Invoke();
            if (extras.Theme() == theme)
            {
                Build();   // Same theme: only the chip changes
                return;
            }

            extras.SetTheme(theme);
        }

        private void StepText(int direction)
        {
            onTextStep(direction);
            Build();
        }

        /// <summary>One layer choice: dark when on, light when off, grey when not available.</summary>
        private static void LayerButton(RectTransform content, LayerToggle layer, float x, float y, float width, int size = 28)
        {
            Image bg = null;
            TMPro.TextMeshProUGUI label = null;
            void Paint()
            {
                bool on = layer.Available && layer.IsOn();
                bg.color = !layer.Available ? Palette.Track : on ? Palette.ActiveButton : Palette.ButtonBackground;
                label.text = "<b>" + layer.Label + "</b>";
                label.color = on ? Palette.InkOnActive : !layer.Available ? Palette.InkMuted : Palette.Ink;
            }

            bg = ServicePanel.Box(content, x, y, width, RowHeight, Palette.ButtonBackground, () =>
            {
                if (layer.Available)
                {
                    layer.Set(!layer.IsOn());
                    Paint();
                }
            });
            label = ServicePanel.Text((RectTransform)bg.transform, string.Empty, 8, 0, (int)width - 16, (int)RowHeight, size,
                TMPro.TextAlignmentOptions.Center);
            Paint();
            if (!layer.Available && !string.IsNullOrEmpty(layer.UnavailableTip))
            {
                SGModUIResources.SetTooltip(bg, layer.UnavailableTip);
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
