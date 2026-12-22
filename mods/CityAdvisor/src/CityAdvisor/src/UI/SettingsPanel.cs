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

            /// <summary>Names of the other mods that patch a watched game method (design 2.2). Null or empty: no line.</summary>
            public Func<IReadOnlyList<string>> RuleMods;

            /// <summary>Design 2.5: the line with City Advisor's keys and where they are changed. Null: no line.</summary>
            public Func<string> KeysLine;

            /// <summary>Design 2.5: one line per City Advisor key that another mod also uses. Null or empty: none.</summary>
            public Func<List<string>> KeyClashLines;
        }

        private const float Width = 760f;
        private const float Margin = 8f;       // The scroll list cuts what is at its edge: the borders of the buttons need room
        private const float InnerWidth = 582f; // Room for the scroll bar on the right
        private const float Gap = 12f;
        private const float RowHeight = 60f;

        /// <summary>The language buttons are taller: a machine translation says so on a second line.</summary>
        private const float LanguageHeight = 84f;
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

        /// <summary>1.7.0 A5/A7: the window's transform, or null when it is closed.</summary>
        public RectTransform WindowRect => window != null ? window.transform as RectTransform : null;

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
            // Bottom of the list: the keys line (2.5), one line per clash (2.5), then the names of the mods that change rules (2.2).
            // Each text has room for two lines. They are read here: a rebuild (language, key) shows the new ones.
            const float KeyLinePitch = 80f;
            string keysLine = extras?.KeysLine?.Invoke();
            List<string> clashLines = extras?.KeyClashLines?.Invoke();
            IReadOnlyList<string> ruleMods = extras?.RuleMods?.Invoke();
            bool showKeys = keysLine != null;
            int clashCount = clashLines?.Count ?? 0;
            bool showRuleMods = ruleMods != null && ruleMods.Count > 0;
            float keysTop = contentBottom + 16f;
            float clashTop = keysTop + (showKeys ? KeyLinePitch : 0f);
            float ruleModsTop = clashTop + (clashCount * KeyLinePitch);
            if (showKeys || clashCount > 0 || showRuleMods)
            {
                contentBottom = ruleModsTop + (showRuleMods ? 160f : 0f) + 8f;
            }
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
                Image bg = ServicePanel.MakeButton(content, null, x, y, half, LanguageHeight, 28, () =>
                    {
                        Close();
                        onLanguage(language);
                    }, active);
                bool machine = LanguageCatalog.IsMachineTranslated(language);
                TMPro.TextMeshProUGUI name = machine
                    ? ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>", 6, 3, (int)half - 16, 40, 28, TMPro.TextAlignmentOptions.Center)
                    : ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>", 6, 0, (int)half - 16, (int)LanguageHeight - 4, 28, TMPro.TextAlignmentOptions.Center);
                name.color = active ? Palette.InkOnActive : Palette.Ink;
                if (machine)
                {
                    // Under the name, smaller: the translation was made by machine from the English text.
                    TMPro.TextMeshProUGUI note = ServicePanel.Text((RectTransform)bg.transform, text(TextKeys.SettingsMachine), 6, 42, (int)half - 16, 34, 26,
                        TMPro.TextAlignmentOptions.Center);
                    note.color = active ? Palette.InkOnActive : Palette.Ink;
                }
            }

            // Ring strength: label, value, and two step buttons.
            ServicePanel.Text(content, "<b>" + text(TextKeys.SettingsRingStrength) + "</b>", Margin, ringTop, (int)fullWidth, 44, 32);
            TMPro.TextMeshProUGUI value = ServicePanel.Text(content, ringText(), Margin, ringTop + 48f, (int)fullWidth, 40, 28);
            value.color = Palette.Ink;
            float stepWidth = 120f;
            _ = ServicePanel.SecondaryButton(content, "-", Margin, ringButtonsTop, stepWidth, RowHeight, 30, () =>
            {
                onRingStep(-1);
                value.text = ringText();
            });
            _ = ServicePanel.SecondaryButton(content, "+", Margin + stepWidth + Gap, ringButtonsTop, stepWidth, RowHeight, 30, () =>
            {
                onRingStep(1);
                value.text = ringText();
            });
            float resetLeft = (stepWidth + Gap) * 2f;
            _ = ServicePanel.SecondaryButton(content, text(TextKeys.ConfigTextSizeReset), Margin + resetLeft, ringButtonsTop, fullWidth - resetLeft, RowHeight, 30, () =>
            {
                onRingStep(0);
                value.text = ringText();
            });

            // Text size of the panels: the same steps, and a reset. The window is built again in the new size.
            ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigTextSize) + "</b>", Margin, textTop, (int)fullWidth, 44, 32);
            ServicePanel.Text(content, textSizeText(), Margin, textTop + 48f, (int)fullWidth, 40, 28).color = Palette.Ink;
            _ = ServicePanel.SecondaryButton(content, "-", Margin, textButtonsTop, stepWidth, RowHeight, 30, () => StepText(-1));
            _ = ServicePanel.SecondaryButton(content, "+", Margin + stepWidth + Gap, textButtonsTop, stepWidth, RowHeight, 30, () => StepText(1));
            _ = ServicePanel.SecondaryButton(content, text(TextKeys.ConfigTextSizeReset), Margin + resetLeft, textButtonsTop, fullWidth - resetLeft, RowHeight, 30,
                () => StepText(0));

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
                _ = ServicePanel.MakeButton(content, text(TextKeys.ConfigThemeLight), Margin, themeButtonsTop, half, RowHeight, 30, () => ChooseTheme(0), theme == 0);
                _ = ServicePanel.MakeButton(content, text(TextKeys.ConfigThemeDark), Margin + half + Gap, themeButtonsTop, half, RowHeight, 30, () => ChooseTheme(1), theme == 1);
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
                const float nameWidth = 170f;   // A long fleet name takes two lines, so the buttons have room
                for (int g = 0; g < groups.Count; g++)
                {
                    float y = fleetGrid + (g * RowPitch);
                    TMPro.TextMeshProUGUI name = ServicePanel.Text(content, "<b>" + groups[g].Key + "</b>", Margin, y, (int)nameWidth, (int)RowHeight, 27,
                        TMPro.TextAlignmentOptions.Left, wrap: true);
                    name.color = Palette.Ink;
                    List<LayerToggle> choices = groups[g].ToList();
                    float width = (fullWidth - nameWidth - (choices.Count * Gap)) / Mathf.Max(1, choices.Count);
                    for (int i = 0; i < choices.Count; i++)
                    {
                        LayerButton(content, choices[i], Margin + nameWidth + Gap + (i * (width + Gap)), y, width, 26);
                    }
                }
            }

            // The welcome tour again: this window closes, the tour opens at its first step.
            _ = ServicePanel.SecondaryButton(content, text(TextKeys.ConfigShowTour), Margin, tourTop, fullWidth, RowHeight, 30, () =>
            {
                Close();
                onShowTour();
            });

            // Icon place, then reset everything (with a confirmation line).
            _ = ServicePanel.SecondaryButton(content, text(TextKeys.ConfigResetIcon), Margin, iconTop, fullWidth, RowHeight, 30, () => onReset());

            _ = ServicePanel.SecondaryButton(content, text(TextKeys.ConfigResetAll), Margin, resetAllTop, fullWidth, RowHeight, 30, () =>
            {
                confirming = true;
                Build();
            });

            if (confirming)
            {
                TMPro.TextMeshProUGUI question = ServicePanel.Text(content, "<b>" + text(TextKeys.ConfigResetConfirm) + "</b>",
                    Margin, confirmTop, (int)fullWidth, (int)RowHeight, 28);
                question.enableWordWrapping = true;
                question.color = Palette.Ink;

                float yesTop = confirmTop + RowHeight + Gap;
                _ = ServicePanel.PrimaryButton(content, text(TextKeys.ConfigResetYes), Margin, yesTop, half, RowHeight, 30, () =>
                {
                    Close();
                    onResetAll();
                });

                _ = ServicePanel.SecondaryButton(content, text(TextKeys.ConfigResetNo), Margin + half + Gap, yesTop, half, RowHeight, 30, () =>
                {
                    confirming = false;
                    Build();
                });
            }

            if (showKeys)
            {
                TMPro.TextMeshProUGUI keys = ServicePanel.Text(content, keysLine, Margin, keysTop, (int)fullWidth, 72, 26);
                keys.enableWordWrapping = true;
                keys.color = Palette.Ink;
            }

            for (int c = 0; c < clashCount; c++)
            {
                TMPro.TextMeshProUGUI clash = ServicePanel.Text(content, clashLines[c], Margin, clashTop + (c * KeyLinePitch), (int)fullWidth, 72, 26);
                clash.enableWordWrapping = true;
                clash.color = Palette.Ink;
            }

            if (showRuleMods)
            {
                // "Mods that change rules City Advisor uses: X." and the tooltip text as a second, smaller line.
                TMPro.TextMeshProUGUI names = ServicePanel.Text(content, string.Format(text(TextKeys.ConfigRuleMods), string.Join(", ", ruleMods)),
                    Margin, ruleModsTop, (int)fullWidth, 76, 28);
                names.enableWordWrapping = true;
                names.color = Palette.Ink;
                TMPro.TextMeshProUGUI tip = ServicePanel.Text(content, text(TextKeys.ConfigRuleModsTooltip), Margin, ruleModsTop + 80f, (int)fullWidth, 78, 22);
                tip.enableWordWrapping = true;
                tip.color = Palette.Ink;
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
                label.color = on ? Palette.InkOnActive : !layer.Available ? Palette.TextInk(Palette.InkMuted) : Palette.Ink;
            }

            bg = ServicePanel.BorderedBox(content, x, y, width, RowHeight, Palette.ButtonBackground, Palette.Border, () =>
            {
                if (layer.Available)
                {
                    layer.Set(!layer.IsOn());
                    Paint();
                }
            });
            label = ServicePanel.Text((RectTransform)bg.transform, string.Empty, 6, 0, (int)width - 16, (int)RowHeight - 4, size,
                TMPro.TextAlignmentOptions.Center);
            Paint();
            if (!layer.Available && !string.IsNullOrEmpty(layer.UnavailableTip))
            {
                SGModUIResources.SetTooltip(bg, layer.UnavailableTip);
            }
        }
    }
}
