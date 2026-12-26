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
    /// Options window opened from the gear of the panel (2.0.0 look): three sections, Look (language, theme, text size),
    /// Map (ring strength and one switch per layer) and Vehicles (one row per fleet, open on demand). Then the footer.
    /// Each option row is 118 high: the name on the left, the control on the right. The language list and the fleet list
    /// are closed by default; the window keeps them open or closed when it is built again.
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

        /// <summary>One piece of the list: its height, and how it is drawn at its top. A null Place only takes room.</summary>
        private sealed class Block
        {
            public float Height;
            public Action<RectTransform, float> Place;
        }

        private const float Width = 760f;
        private const float Margin = 8f;       // The scroll list cuts what is at its edge: the borders of the buttons need room
        private const float InnerWidth = 628f; // The list is 696 wide: room for the scroll bar on the right
        private const float ListWidth = 696f;
        private const float Gap = 12f;
        private const float RowHeight = 60f;   // A control: a button, a step button, a fleet choice
        private const float OptionRow = 118f;  // One option: the name on the left, the control on the right, a line below
        private const float SectionHeight = Ui.SectionTitleHeight + 8f;
        private const float SectionGap = 24f;  // Space above a section title, under the line of the last row
        private const float ControlWidth = 280f;
        private const float ControlLeft = Margin + InnerWidth - ControlWidth;
        private const float LabelWidth = InnerWidth - ControlWidth - Gap;
        private const float ArrowSize = 22f;
        private const float ListTop = 8f;      // Space above an open list, under its option row

        /// <summary>The language buttons are taller: a machine translation says so on a second line.</summary>
        private const float LanguageHeight = 84f;
        private const float LanguagePitch = LanguageHeight + Gap;
        private const float RowPitch = RowHeight + Gap;
        private const float FleetNameWidth = 170f;
        private const float TitleAndFooter = 168f;   // Kit window: title bar above the content, margin below
        private const float KeyLinePitch = 80f;
        private const float RuleModsHeight = 160f;

        private GameObject window;
        private bool confirming;
        private bool languageOpen;   // The language list is open (closed by default)
        private bool fleetsOpen;     // The fleet list is open (closed by default)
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
            languageOpen = false;
            fleetsOpen = false;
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
            List<Block> blocks = Blocks();
            float contentHeight = blocks.Sum(b => b.Height) + 24f;

            // The window never grows past the game canvas (canvas height - 80): the title bar with the close X stays on
            // screen, and the rows scroll when they do not fit.
            float windowHeight = Mathf.Min(contentHeight + 16f + TitleAndFooter, GameCanvas.Height - PanelLayout.ScreenMargin);
            float areaHeight = windowHeight - TitleAndFooter;

            RectTransform w = kit.CreateWindow(title, Width, windowHeight, out RectTransform shell, () => window = null);
            window = w.gameObject;
            ServicePanel.StyleTitle(w);
            ScrollRect scroll = kit.CreateScrollList(shell, 0f, 0f, ListWidth, areaHeight, out RectTransform listRows);
            Ui.ClearList(scroll);
            RectTransform content = SGModUIResources.AddRow(listRows, contentHeight);
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            float y = 0f;
            foreach (Block block in blocks)
            {
                block.Place?.Invoke(content, y);
                y += block.Height;
            }

            // Back to where the list was (a rebuild after a click must not jump to the top).
            float maxScroll = Mathf.Max(0f, contentHeight - areaHeight + 16f);
            scroll.content.anchoredPosition = new Vector2(0f, Mathf.Min(savedScroll, maxScroll));
        }

        /// <summary>The whole list, top to bottom. The heights are set here, so the window is sized before anything is drawn.</summary>
        private List<Block> Blocks()
        {
            List<Block> blocks = new();
            void Add(float height, Action<RectTransform, float> place = null) => blocks.Add(new Block { Height = height, Place = place });

            // Look: language, theme, text size.
            Add(16f);
            Add(SectionHeight, (c, y) => Ui.SectionTitle(c, text(TextKeys.ConfigSectionLook), Margin, y, InnerWidth));
            Add(OptionRow, LanguageRow);
            if (languageOpen)
            {
                int rows = (languages.Count + 2) / 2;   // The languages in two columns, plus "follow the game"
                Add(ListTop + (rows * LanguagePitch), LanguageList);
            }
            if (extras != null)
            {
                Add(OptionRow, ThemeRow);
            }
            Add(OptionRow, TextSizeRow);

            // Map: the ring strength, then one switch per layer.
            Add(SectionGap);
            Add(SectionHeight, (c, y) => Ui.SectionTitle(c, text(TextKeys.ConfigSectionMap), Margin, y, InnerWidth));
            Add(OptionRow, RingRow);
            foreach (LayerToggle layer in layers.Where(l => l.Group == null))
            {
                LayerToggle plain = layer;
                Add(OptionRow, (c, y) => LayerRow(c, plain, y));
            }

            // Vehicles: one row with the count shown; the fleets open below it.
            List<IGrouping<string, LayerToggle>> groups = layers.Where(l => l.Group != null).GroupBy(l => l.Group).ToList();
            if (groups.Count > 0)
            {
                // The first choice of a fleet is "show": a fleet counts as shown when that choice is on.
                int shown = groups.Count(g => g.First().IsOn());
                Add(SectionGap);
                Add(SectionHeight, (c, y) => Ui.SectionTitle(c, text(TextKeys.ConfigFleets), Margin, y, InnerWidth));
                Add(OptionRow, (c, y) => FleetsRow(c, y, shown, groups.Count));
                if (fleetsOpen)
                {
                    Add(ListTop + (groups.Count * RowPitch), (c, y) => FleetList(c, y, groups));
                }
            }

            // Footer: the tour, the icon place, reset everything (with a confirmation line).
            Add(16f);
            Add(RowHeight + Gap, (c, y) => _ = ServicePanel.SecondaryButton(c, text(TextKeys.ConfigShowTour), Margin, y, InnerWidth, RowHeight, 30, () =>
            {
                Close();
                onShowTour();
            }));
            // One button per row: the names are long in some languages.
            Add(RowHeight + Gap, (c, y) => _ = ServicePanel.SecondaryButton(c, text(TextKeys.ConfigResetIcon), Margin, y, InnerWidth, RowHeight, 30, () => onReset()));
            Add(RowHeight + Gap, (c, y) => _ = ServicePanel.SecondaryButton(c, text(TextKeys.ConfigResetAll), Margin, y, InnerWidth, RowHeight, 30, () =>
            {
                confirming = true;
                Build();
            }));
            if (confirming)
            {
                Add(RowHeight + Gap, (c, y) =>
                {
                    TMPro.TextMeshProUGUI question = ServicePanel.Text(c, "<b>" + text(TextKeys.ConfigResetConfirm) + "</b>",
                        Margin, y, (int)InnerWidth, (int)RowHeight, 28);
                    question.enableWordWrapping = true;
                    question.color = Palette.Ink;
                });
                Add(RowHeight + Gap, (c, y) =>
                {
                    float half = (InnerWidth - Gap) / 2f;
                    _ = ServicePanel.PrimaryButton(c, text(TextKeys.ConfigResetYes), Margin, y, half, RowHeight, 30, () =>
                    {
                        Close();
                        onResetAll();
                    });
                    _ = ServicePanel.SecondaryButton(c, text(TextKeys.ConfigResetNo), Margin + half + Gap, y, half, RowHeight, 30, () =>
                    {
                        confirming = false;
                        Build();
                    });
                });
            }

            // Bottom of the list: the keys line (2.5), one line per clash (2.5), then the names of the mods that change rules (2.2).
            // Each text has room for two lines. They are read here: a rebuild (language, key) shows the new ones.
            string keysLine = extras?.KeysLine?.Invoke();
            List<string> clashLines = extras?.KeyClashLines?.Invoke();
            IReadOnlyList<string> ruleMods = extras?.RuleMods?.Invoke();
            if (keysLine != null || (clashLines != null && clashLines.Count > 0) || (ruleMods != null && ruleMods.Count > 0))
            {
                Add(16f);
            }
            if (keysLine != null)
            {
                Add(KeyLinePitch, (c, y) => KeyText(c, keysLine, y));
            }
            foreach (string clash in clashLines ?? new List<string>())
            {
                string line = clash;
                Add(KeyLinePitch, (c, y) => KeyText(c, line, y));
            }
            if (ruleMods != null && ruleMods.Count > 0)
            {
                string names = string.Join(", ", ruleMods);
                Add(RuleModsHeight, (c, y) =>
                {
                    // "Mods that change rules City Advisor uses: X." and the tooltip text as a second, smaller line.
                    TMPro.TextMeshProUGUI rules = ServicePanel.Text(c, string.Format(text(TextKeys.ConfigRuleMods), names),
                        Margin, y, (int)InnerWidth, 76, 28);
                    rules.enableWordWrapping = true;
                    rules.color = Palette.Ink;
                    TMPro.TextMeshProUGUI tip = ServicePanel.Text(c, text(TextKeys.ConfigRuleModsTooltip), Margin, y + 80f, (int)InnerWidth, 78, 22);
                    tip.enableWordWrapping = true;
                    tip.color = Palette.Ink;
                });
            }
            Add(8f);
            return blocks;
        }

        private static void KeyText(RectTransform c, string line, float y)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(c, line, Margin, y, (int)InnerWidth, 72, 26);
            label.enableWordWrapping = true;
            label.color = Palette.Ink;
        }

        // ---------- Option rows ----------

        /// <summary>The top of a control in an option row: centred on the row.</summary>
        private static float ControlTop(float y) => y + ((OptionRow - RowHeight) / 2f);

        /// <summary>The name of an option, on the left, centred on the row.</summary>
        private static TMPro.TextMeshProUGUI RowLabel(RectTransform c, string s, float y)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(c, s, Margin, ControlTop(y), (int)LabelWidth, (int)RowHeight, 30,
                TMPro.TextAlignmentOptions.MidlineLeft);
            label.color = Palette.Ink;
            return label;
        }

        /// <summary>The line under an option row.</summary>
        private static void RowDivider(RectTransform c, float y)
        {
            _ = Ui.Divider(c, Margin, y + OptionRow - 2f, InnerWidth);
        }

        /// <summary>
        /// A number: its name at the left, then "-", its value and "+". A click on the value takes the default back (its tooltip says so).
        /// <paramref name="shown"/> has the name and the value in one text ("Text size: 100%"); without a colon it stays whole, at the left.
        /// </summary>
        private void StepRow(RectTransform c, float y, string shown, Action<int> step)
        {
            int colon = shown.LastIndexOfAny(new[] { ':', '\uFF1A' });
            _ = RowLabel(c, colon > 0 ? shown.Substring(0, colon).TrimEnd() : shown, y);
            string value = colon > 0 ? shown.Substring(colon + 1).Trim() : text(TextKeys.ConfigTextSizeReset);

            float top = ControlTop(y);
            _ = ServicePanel.SecondaryButton(c, "\u2212", ControlLeft, top, RowHeight, RowHeight, 30, () => step(-1));
            _ = ServicePanel.SecondaryButton(c, "+", ControlLeft + ControlWidth - RowHeight, top, RowHeight, RowHeight, 30, () => step(1));
            const float valueWidth = ControlWidth - (2f * RowHeight);
            Image reset = ServicePanel.Box(c, ControlLeft + RowHeight, top, valueWidth, RowHeight, Color.clear, () => step(0));
            SGModUIResources.SetTooltip(reset, text(TextKeys.ConfigTextSizeReset));
            TMPro.TextMeshProUGUI label = ServicePanel.Text(reset.transform, "<b>" + value + "</b>", 4f, 0f, (int)valueWidth - 8, (int)RowHeight, 30,
                TMPro.TextAlignmentOptions.Center);
            label.color = Palette.Ink;
            RowDivider(c, y);
        }

        private void LanguageRow(RectTransform c, float y)
        {
            _ = RowLabel(c, text(TextKeys.ConfigLanguage), y);
            string shown = current ?? text(TextKeys.ConfigFollowGame);
            Image button = ServicePanel.SecondaryButton(c, null, ControlLeft, ControlTop(y), ControlWidth, RowHeight, 28, () =>
            {
                languageOpen = !languageOpen;
                Build();
            });
            // The name ends before the arrow.
            TMPro.TextMeshProUGUI name = ServicePanel.Text(button.transform, "<b>" + shown + "</b>", 18f, 0f, (int)(ControlWidth - ArrowSize - 48f),
                (int)(RowHeight - (2f * ServicePanel.BorderWidth)), 28, TMPro.TextAlignmentOptions.MidlineLeft);
            name.color = Palette.Ink;
            // The arrow shows whether the list is open. It is not a click of its own: the button takes it.
            _ = ServicePanel.Box(button.transform, ControlWidth - (2f * ServicePanel.BorderWidth) - ArrowSize - 14f,
                (RowHeight - (2f * ServicePanel.BorderWidth) - ArrowSize) / 2f, ArrowSize, ArrowSize, Palette.Accent, null,
                languageOpen ? UiSprites.ArrowUp : UiSprites.ArrowDown);
            RowDivider(c, y);
        }

        /// <summary>The languages in two columns, then "same as the game" as the last choice.</summary>
        private void LanguageList(RectTransform c, float y)
        {
            int count = languages.Count;
            float half = (InnerWidth - Gap) / 2f;
            for (int i = 0; i <= count; i++)
            {
                string language = i < count ? languages[i] : null;
                string label = language ?? text(TextKeys.ConfigFollowGame);
                bool active = language == current;
                float x = Margin + (i % 2) * (half + Gap);
                float top = y + ListTop + ((i / 2) * LanguagePitch);
                Image bg = ServicePanel.MakeButton(c, null, x, top, half, LanguageHeight, 28, () =>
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
        }

        private void ThemeRow(RectTransform c, float y)
        {
            TMPro.TextMeshProUGUI label = RowLabel(c, text(TextKeys.ConfigTheme), y);
            if (extras.ThemeChipVisible != null && extras.ThemeChipVisible())
            {
                float labelWidth = Mathf.Min(label.preferredWidth, LabelWidth - 60f);
                ServicePanel.NewChip(c, Margin + labelWidth + 16f, ControlTop(y) + 4f, text(TextKeys.NewChip));
            }

            // Dark first, then light, as in the 2.0.0 mock-up. The first click on the row also takes the NEW chip away.
            int theme = extras.Theme();
            float half = (ControlWidth - Gap) / 2f;
            _ = ServicePanel.MakeButton(c, text(TextKeys.ConfigThemeDark), ControlLeft, ControlTop(y), half, RowHeight, 28, () => ChooseTheme(1), theme == 1);
            _ = ServicePanel.MakeButton(c, text(TextKeys.ConfigThemeLight), ControlLeft + half + Gap, ControlTop(y), half, RowHeight, 28, () => ChooseTheme(0),
                theme == 0);
            RowDivider(c, y);
        }

        private void TextSizeRow(RectTransform c, float y) => StepRow(c, y, textSizeText(), StepText);

        private void RingRow(RectTransform c, float y) => StepRow(c, y, ringText(), StepRing);

        /// <summary>One layer: its name, and a switch. Grey (with its tooltip) when the layer is not available.</summary>
        private void LayerRow(RectTransform c, LayerToggle layer, float y)
        {
            TMPro.TextMeshProUGUI label = RowLabel(c, layer.Label, y);
            if (!layer.Available)
            {
                label.color = Palette.TextInk(Palette.InkMuted);
            }
            Image track = Ui.Switch(c, ControlLeft + ControlWidth - Ui.SwitchWidth, y + ((OptionRow - Ui.SwitchHeight) / 2f),
                layer.Available && layer.IsOn(), layer.Available, () =>
                {
                    layer.Set(!layer.IsOn());
                    Build();   // The switch is drawn again by the new window
                });
            if (!layer.Available && !string.IsNullOrEmpty(layer.UnavailableTip))
            {
                SGModUIResources.SetTooltip(track, layer.UnavailableTip);
            }
            RowDivider(c, y);
        }

        /// <summary>The count of fleets shown, with the arrow that opens the list of fleets.</summary>
        private void FleetsRow(RectTransform c, float y, int shown, int total)
        {
            _ = RowLabel(c, string.Format(text(TextKeys.ConfigFleetsVisible), shown, total), y);
            _ = Ui.RoundButton(c, ControlLeft + ControlWidth - RowHeight, ControlTop(y), RowHeight, fleetsOpen ? UiSprites.ArrowUp : UiSprites.ArrowDown,
                () =>
                {
                    fleetsOpen = !fleetsOpen;
                    Build();
                }, null);
            RowDivider(c, y);
        }

        /// <summary>Per fleet its name, then show, parked and in the view of all.</summary>
        private void FleetList(RectTransform c, float y, List<IGrouping<string, LayerToggle>> groups)
        {
            for (int g = 0; g < groups.Count; g++)
            {
                float top = y + ListTop + (g * RowPitch);
                TMPro.TextMeshProUGUI name = ServicePanel.Text(c, "<b>" + groups[g].Key + "</b>", Margin, top, (int)FleetNameWidth, (int)RowHeight, 27,
                    TMPro.TextAlignmentOptions.Left, wrap: true);
                name.color = Palette.Ink;
                List<LayerToggle> choices = groups[g].ToList();
                float width = (InnerWidth - FleetNameWidth - (choices.Count * Gap)) / Mathf.Max(1, choices.Count);
                for (int i = 0; i < choices.Count; i++)
                {
                    LayerButton(c, choices[i], Margin + FleetNameWidth + Gap + (i * (width + Gap)), top, width, 26);
                }
            }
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

        private void StepRing(int direction)
        {
            onRingStep(direction);
            Build();
        }

        /// <summary>One fleet choice: dark when on, light when off, grey when not available.</summary>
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
