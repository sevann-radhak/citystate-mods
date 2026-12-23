using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The window: category cards (filters), sub-type chips, two tabs (Problems first), and a detail box
    /// for the selected building. It reads the report through <see cref="IPanelHost"/>.
    /// </summary>
    public sealed class ServicePanel
    {
        // The kit window leaves 48 units on the sides and at the bottom, and 120 at the top (title).
        private const float WindowWidth = 1400f;
        private const float Width = WindowWidth - 96f;

        // U-03: the height follows the game canvas (min(1900, canvas height - 80)); the list takes what the fixed parts leave.
        private float windowHeight = PanelLayout.MaxWindowHeight;
        private float Height => windowHeight - 168f;
        private float FooterTop => Height - 48f;
        private float EmptyDetailTop => FooterTop - 64f;

        // Vertical layout inside the content area (Services mode). The last element must end before Height.
        private const float CardsTop = 136f;    // Category cards, below the title, the levels and the staff line
        private const float CardHeight = 176f;
        private const float CardGap = 12f;      // Vertical gap between the two card rows
        private const float FilterTop = 512f;   // What is shown, and the filter buttons
        private const float ChipTop = 576f;     // Sub-type chips (only with a category that has them)
        private const float TabHeight = 60f;    // Tabs; their top is 640 with a chip row, else 576
        private const float DetailHeight = 280f;
        private const float CityListTop = 112f;  // City mode: the list starts under the header

        // The list is placed again on every refresh; these are only its first size.
        private const float FirstListTop = 648f;
        private const float FirstListHeight = 400f;

        // With no building selected, the detail is one short line at the foot, and the list takes the rest.
        private const float EmptyDetailHeight = 56f;

        private const float CardWidth = 311f;
        private const float RowWidth = Width - 56f;   // Space for the scroll bar
        private const float BuildingsSide = 24f;      // 1.7.1: left margin of the Buildings tab (its rows and chips), so they do not touch the edge
        private const float MinTextScale = 0.7f;      // Long translations shrink down to this, then cut
        private const float HelpSize = 34f;           // The (?) sign
        private const float HelpWidth = 900f;         // The card with the explanation
        private const float PlanLineHeight = 38f;     // One line of a proposal

        // Problem cards: title, then cause, note and fix in full (they wrap), and the buttons in a column on the right.
        private const int CardTitleSize = 35;
        private const int CardTextSize = 30;
        private const int PlanLineSize = 29;
        private const float BlockGap = 8f;            // Between the text blocks of a card
        private const float SeverityBar = 6f;         // The bar at the left of a row
        private const float ActionWidth = 250f;
        private const float ActionHeight = 60f;
        private const float ActionGap = 10f;
        private const float ActionsLeft = RowWidth - 270f;
        private const float ActionsTop = 16f;

        private const int TabProblems = 0;
        private const int TabBuildings = 1;

        private GameObject window;
        private RectTransform top, listRows, detail;
        private int tab = TabProblems;
        private readonly HashSet<string> expanded = new();
        private readonly HelpState help = new();
        private readonly List<HelpArea> helpAreas = new();   // Made again on each refresh
        private RectTransform content, helpCard;
        private string shownHelp;
        private IPanelHost host;
        private CityTab cityTab;
        private bool scrollToTop = true;        // Next refresh starts the list at the top (tab, filter, sort, open)
        private bool scrollToSelected;           // Next refresh puts the selected building's row at the top (a new selection)
        /// <summary>Time of the last click or scroll in the panel (realtimeSinceStartup). A scan does not rebuild the panel just after it.</summary>
        internal static float LastInteraction = -100f;
        private bool refreshing;                  // Our own redraw moves the scroll: it is no interaction
        private string scrollToGoalKey;           // OpenCityGoal: the goal row that goes to the top
        private RectTransform selectedRow;       // The row of the selected building in the list just drawn; null when none
        private readonly Dictionary<string, RectTransform> cardRows = new();   // The row of each card of the list just drawn (by advice id)
        private string revealCardId;             // A card button was pressed: the next list build puts this card at the top
        private float revealAt;                  // ...if it comes within RevealSeconds
        private const float RevealSeconds = 2f;
        private bool goalsSeeded;                // The first goal that is not met starts open, once per opening of the panel
        private bool cityMode;                   // Services | City: not saved, the panel opens in Services
        private const int BuildingPage = 60;    // Buildings tab: rows drawn at once (audit A-04); "Show more" adds a page
        private int buildingLimit = BuildingPage;
        private float detailTop;
        private float detailHeight = EmptyDetailHeight;
        private TMPro.TextMeshProUGUI measurer;   // Hidden label: the height of a wrapped text before its row is made

        private const float FooterTextWidth = Width - (2f * FooterIcon) - 8f - 12f;
        private const float FooterIcon = 56f;   // The gear and the theme button

        /// <summary>Size of every text of the mod's windows (options: text size). 1 = the normal size.</summary>
        public static float TextScale { get; set; } = 1f;

        public bool IsOpen => window != null;

        /// <summary>The window's rectangle, or null when it is closed.</summary>
        public RectTransform WindowRect => window != null ? window.transform as RectTransform : null;

        /// <summary>True when the window is open and shown (not hidden by a game tool).</summary>
        public bool IsVisible => window != null && window.activeSelf;

        /// <summary>Shows or hides the open window without closing it. Does nothing when closed.</summary>
        public void SetVisible(bool visible)
        {
            if (window != null && window.activeSelf != visible)
            {
                window.SetActive(visible);
            }
        }

        public void Open(IPanelHost panelHost, string title)
        {
            if (window != null)
            {
                return;
            }

            host = panelHost;
            cityTab = new CityTab(panelHost, Measure, (parent, id, key, body, x, y) => Help(parent, id, key, x, y, x, HelpSize, body),
                key => expanded.Contains(key),
                key =>
                {
                    if (!expanded.Remove(key))
                    {
                        _ = expanded.Add(key);
                    }

                    Refresh();
                },
                a => AdviceCard(a, host.Texts, false, true),
                (id, row) => cardRows[id] = row, RevealCard);
            goalsSeeded = false;
            scrollToTop = true;
            scrollToSelected = false;
            cityMode = false;
            SGModUIResources kit = SGModUIResources._;
            windowHeight = PanelLayout.WindowHeight(GameCanvas.Height);
            RectTransform w = kit.CreateWindow(title, WindowWidth, windowHeight, out content, OnWindowClosed);
            window = w.gameObject;
            StyleTitle(w);

            // Right side of the screen, so the map stays visible.
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            _ = Box(content, -20f, -12f, Width + 40f, Height + 24f, Palette.Sheet);
            top = NewContainer(content, 0f, 0f, Width, FirstListTop);
            ScrollRect list = kit.CreateScrollList(content, 0f, FirstListTop, Width, FirstListHeight, out listRows);
            list.onValueChanged.AddListener(_ =>
            {
                if (!refreshing)
                {
                    LastInteraction = Time.realtimeSinceStartup;
                }
            });
            Image listBackground = list.GetComponent<Image>();
            if (listBackground != null)
            {
                listBackground.sprite = null;
                listBackground.color = Palette.ListBackground;
            }

            detail = NewContainer(content, 0f, EmptyDetailTop, Width, EmptyDetailHeight);
            _ = Text(content, Muted(host.Text.Get(TextKeys.PanelFooter, host.KeyLabels.Markers, host.KeyLabels.Panel)), 0, FooterTop, (int)FooterTextWidth, 40, 28);

            // The theme button (a moon in the light theme, a sun in the dark one), then the gear.
            PaintIcon(kit.CreateIconButton(content, Palette.IsDark ? UiSprites.Sun : UiSprites.Moon, Width - (2f * FooterIcon) - 8f, FooterTop - 4f, FooterIcon,
                ToggleTheme, host.Text.Get(TextKeys.ConfigTheme)));
            PaintIcon(kit.CreateIconButton(content, UiSprites.Gear, Width - FooterIcon, FooterTop - 4f, FooterIcon,
                () => host.OpenSettings(), host.Text.Get(TextKeys.ConfigTooltip)));
            Refresh();
        }

        /// <summary>A disc in the body ink behind a symbol in the colour of the sheet: it reads in both themes.</summary>
        private static void PaintIcon(Button button)
        {
            Image back = button.GetComponent<Image>();
            if (back != null)
            {
                back.color = Palette.Ink;
            }
            foreach (Image part in button.GetComponentsInChildren<Image>(true))
            {
                if (part != back)
                {
                    part.color = Palette.Sheet;
                }
            }
        }

        /// <summary>The other theme. The host builds the window again, in Services mode: the mode and the tab of the player come back.</summary>
        private void ToggleTheme()
        {
            LastInteraction = Time.realtimeSinceStartup;
            bool wasCity = cityMode;
            int wasTab = tab;
            host.ToggleTheme();
            if (window != null && (cityMode != wasCity || tab != wasTab))
            {
                cityMode = wasCity;
                tab = wasTab;
                scrollToTop = true;
                Refresh();
            }
        }

        /// <summary>The kit's title bar is transparent. Give it the game's teal, with light text, so it stands out.</summary>
        internal static void StyleTitle(RectTransform window)
        {
            Transform title = FindChild(window, "Title");
            if (title == null)
            {
                return;
            }

            Image bar = title.GetComponent<Image>();
            if (bar == null)
            {
                bar = title.gameObject.AddComponent<Image>();
            }
            bar.color = Palette.Header;
            bar.raycastTarget = true;

            foreach (TMPro.TextMeshProUGUI label in title.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                label.color = Palette.HeaderInk;

                // A long title ("What's new in City Advisor 1.2.1", or a longer translation) shrinks down to 60 % on one line, then ends
                // with an ellipsis, so it never runs under the close button.
                float size = label.fontSize;
                label.enableWordWrapping = false;
                label.margin = new Vector4(label.margin.x, label.margin.y, Mathf.Max(label.margin.z, 110f), label.margin.w);   // Room for the close button
                label.fontSizeMax = size;
                label.fontSizeMin = Mathf.Max(1f, size * 0.6f);
                label.enableAutoSizing = true;
                label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }
            return null;
        }

        /// <summary>Closes the window from code (F9, the toolbar). Does nothing when no window is open.</summary>
        public void Close()
        {
            if (window == null)
            {
                return;
            }

            GameObject closing = window;
            Forget();
            SGModUIResources.CloseWindow(closing);
            host.PanelClosed();
        }

        /// <summary>Called by the window's own close button. Skips the work when Close() already ran.</summary>
        private void OnWindowClosed()
        {
            if (window == null)
            {
                return;
            }

            Forget();
            host.PanelClosed();
        }

        private void Forget()
        {
            window = null;
            top = listRows = detail = content = helpCard = null;
            haveShown = false;
            measurer = null;
            helpAreas.Clear();
            help.Close();
            shownHelp = null;
            tab = TabProblems;
            cityMode = false;
            scrollToSelected = false;
            selectedRow = null;
            expanded.Clear();
        }

        /// <summary>
        /// A new selection (map or list): the next refresh scrolls the list so the selected building's row is at the
        /// top, with its vehicles under it. Does nothing when the row is not in the list of the current tab.
        /// </summary>
        public void RevealSelection()
        {
            scrollToSelected = true;
        }

        /// <summary>
        /// A card button that shows something on the map was pressed: the next list build puts that card's top at the top of the list
        /// (as far as the content below allows), so the card stays in view when its button turns into "Hide on map".
        /// </summary>
        public void RevealCard(string adviceId)
        {
            revealCardId = adviceId;
            revealAt = Time.realtimeSinceStartup;
        }

        /// <summary>Rebuilds all content (a player action or the Refresh button). The list keeps its scroll position (in pixels).</summary>
        public void Refresh()
        {
            Refresh(false);
        }

        /// <summary>
        /// F3, after a scan: rebuilds only the sections whose content changed (the header with the cards, the list, the detail).
        /// A section that did not change keeps its objects. City mode always rebuilds (its list has no signature).
        /// </summary>
        public void RefreshChanged()
        {
            Refresh(true);
        }

        private void Refresh(bool onlyChanged)
        {
            refreshing = true;
            try
            {
                RefreshCore(onlyChanged);
            }
            finally
            {
                refreshing = false;
            }
        }

        /// <summary>True when the mouse is over the panel or it was clicked or scrolled a moment ago: a scan waits.</summary>
        public bool IsBusy(Vector2 mouse, float now)
        {
            return IsOpen && IsVisible && (ContainsScreenPoint(mouse) || now - LastInteraction < 2f);
        }

        /// <summary>The three parts of the window that are rebuilt on their own (F3).</summary>
        private enum Section
        {
            Top,
            List,
            Detail,
        }

        private Section building;                          // The section being built now: the help signs it makes belong to it
        private ulong shownTop, shownList, shownDetail;    // The signatures of what the window shows
        private bool haveShown;                            // False until the first full build
        private ulong cityBuilds;                          // City mode has no signature: each build is a new one

        private void RefreshCore(bool onlyChanged)
        {
            if (window == null || top == null)
            {
                return;
            }

            ScrollRect scroll = listRows?.GetComponentInParent<ScrollRect>();
            // Pixels, not a fraction: the list changes height and rows when a building is selected.
            float savedPixelY = scroll != null ? scroll.content.anchoredPosition.y : 0f;

            CityReport report = host.Report;
            ProblemTexts texts = host.Texts;
            IReadOnlyCollection<Category> filter = host.Filter;
            ViewFilter view = host.View;

            // Nature alone has no buildings: only the Problems tab.
            bool natureOnly = filter.Count == 1 && filter.Contains(Category.Nature);
            if (natureOnly)
            {
                tab = TabProblems;
            }

            // The rows under the cards: filter, chips (or the bus line of Transport), tabs, then the list.
            IReadOnlyList<ServiceKind> chips = host.ChipKinds;
            CategorySummary transport = report.Categories.FirstOrDefault(c => c.Category == Category.Transport);
            bool transportLine = chips.Count == 0 && filter.Contains(Category.Transport) && transport != null && transport.Count > 0;
            float tabTop = chips.Count > 0 || transportLine ? ChipTop + 64f : ChipTop;
            float listTop = cityMode ? CityListTop : tabTop + TabHeight + 12f;

            // The detail is one line when nothing is selected; the list grows to use the space. City mode has no detail.
            // U-01: a problem card gets a taller box when the list keeps its minimum (PanelLayout.ProblemDetailHeight).
            bool buildingChosen = !cityMode && Find(report, host.SelectedLot) != null;
            bool problemChosen = !cityMode && !buildingChosen && host.SelectedProblem != null;
            bool hasSelection = buildingChosen || problemChosen;
            detailHeight = problemChosen ? PanelLayout.ProblemDetailHeight(FooterTop, listTop) : hasSelection ? DetailHeight : EmptyDetailHeight;
            detailTop = hasSelection ? FooterTop - detailHeight - 8f : EmptyDetailTop;
            float listBottom = cityMode ? FooterTop - 8f : detailTop - 12f;

            IReadOnlyList<Advice> cards = cityMode ? null : view.Cards(host.Advice);
            IReadOnlyList<BuildingReport> buildings = cityMode ? null : view.Buildings(report.Buildings);

            // F3: what changed since the last build. A player action (onlyChanged = false) rebuilds everything.
            ulong sigTop, sigList, sigDetail;
            if (cityMode)
            {
                sigTop = sigList = ++cityBuilds;
                sigDetail = 0UL;
            }
            else
            {
                (sigTop, sigList, sigDetail) = Signatures(report, view, cards, buildings, texts, tabTop, hasSelection);
            }
            bool all = !onlyChanged || !haveShown;
            bool doTop = all || sigTop != shownTop;
            bool doList = all || sigList != shownList;
            bool doDetail = all || sigDetail != shownDetail;
            shownTop = sigTop;
            shownList = sigList;
            shownDetail = sigDetail;
            haveShown = true;

            if (scroll != null)
            {
                RectTransform scrollRect = scroll.GetComponent<RectTransform>();
                scrollRect.anchoredPosition = new Vector2(0f, -listTop);
                scrollRect.sizeDelta = new Vector2(Width, Mathf.Max(120f, listBottom - listTop));
            }
            if (detail != null)
            {
                detail.gameObject.SetActive(!cityMode);
                detail.anchoredPosition = new Vector2(0f, -detailTop);
                detail.sizeDelta = new Vector2(Width, detailHeight);
            }
            top.sizeDelta = new Vector2(Width, cityMode ? CityListTop : tabTop + TabHeight);

            helpAreas.RemoveAll(h => (h.Section == Section.Top && doTop) || (h.Section == Section.List && doList) || (h.Section == Section.Detail && doDetail));
            if (doTop)
            {
                Clear(top);
            }
            if (doList)
            {
                selectedRow = null;
                cardRows.Clear();
                Clear(listRows);
            }
            if (doDetail)
            {
                Clear(detail);
            }

            if (doTop)
            {
                building = Section.Top;
                BuildTop(report, view, filter, texts, chips, transport, transportLine, tabTop, natureOnly, cards, buildings);
            }

            if (doList)
            {
                building = Section.List;
                if (cityMode)
                {
                    MilestoneGoalView firstUnmet = goalsSeeded ? null : report.Overview?.Milestones?.Goals.FirstOrDefault(g => !g.Met);
                    if (firstUnmet != null)
                    {
                        goalsSeeded = true;
                        _ = expanded.Add(CityTab.GoalKey(firstUnmet));
                    }

                    cityTab.ScrollToGoal = scrollToGoalKey;
                    cityTab.Fill(listRows, RowWidth);
                    if (scrollToGoalKey != null && cityTab.GoalRow != null)
                    {
                        selectedRow = cityTab.GoalRow;
                    }
                }
                else
                {
                    if (tab == TabProblems)
                    {
                        FillProblems(cards, texts);
                    }
                    else
                    {
                        FillBuildings(buildings, texts);
                        FillOtherMods(host.OtherModBuildings, texts);
                    }
                }

                RestoreScroll(scroll, savedPixelY);
            }

            if (doDetail && !cityMode)
            {
                building = Section.Detail;
                FillDetail(report, texts);
            }
        }

        /// <summary>The header and its buttons, the category cards, the filter line, the chips and the tabs.</summary>
        private void BuildTop(CityReport report, ViewFilter view, IReadOnlyCollection<Category> filter, ProblemTexts texts,
            IReadOnlyList<ServiceKind> chips, CategorySummary transport, bool transportLine, float tabTop, bool natureOnly,
            IReadOnlyList<Advice> cards, IReadOnlyList<BuildingReport> buildings)
        {
            // Line 1: the title, next to the mode switch. Line 2: the count of each level, with the full width.
            // A notice shares the header: the title gets smaller and the notice goes below it.
            bool hasNotice = !string.IsNullOrEmpty(host.Notice);
            int headerHeight = hasNotice ? 34 : 52;
            int headerSize = hasNotice ? 28 : 38;
            const int headerWidth = (int)Width - 440;   // The mode switch is at the right
            if (cityMode)
            {
                CityHeader(report);
            }
            else
            {
                if (report.Buildings.Count == 0)
                {
                    _ = Text(top, Header(report, view), 0, 0, headerWidth, headerHeight, headerSize);
                }
                else
                {
                    _ = Text(top, "<b>" + host.Text.Get(TextKeys.PanelHeaderProblems, ProblemCounts.Of(host.Advice, view).Item1) + "</b>", 0, 0, headerWidth, headerHeight, headerSize);

                    // The line leaves room for the (?): with a large text size the text shrinks instead of going under the sign.
                    float levelsY = hasNotice ? 64f : 52f;
                    float w = SummaryLine(view, levelsY, Width - HelpSize - 16f, 34, 30);
                    // The (?) says what the numbers count: this list, and the buttons and the mod icon for the whole city.
                    (IReadOnlyList<Advice> inCity, IReadOnlyList<Advice> inServices, IReadOnlyList<Advice> _) = ProblemSections.Split(view.Cards(host.Advice));
                    string body = host.Text.Get(TextKeys.PanelHeaderHelp, inCity.Count + inServices.Count, inCity.Count, inServices.Count);
                    Help(top, "header", TextKeys.PanelHeaderHelp, w + 12f, levelsY, 0f, w + 12f + HelpSize, body);
                }
            }
            ModeSwitch();
            if (hasNotice)
            {
                _ = Text(top, Amber("<b>" + host.Notice + "</b>"), 0, 30, headerWidth, 32, 26);
            }

            if (cityMode)
            {
                return;
            }

            // Staff (third line) and monthly cost of the same buildings as the summary: they follow the filter.
            ViewTotals totals = ViewTotals.Of(buildings);
            StaffLine(totals, hasNotice ? 98f : 92f);
            for (int i = 0; i < report.Categories.Count; i++)
            {
                float x = i % 4 * (CardWidth + 20f);
                float y = CardsTop + (i / 4 * (CardHeight + CardGap));
                Card(report.Categories[i], x, y, filter, texts);
            }

            // FilterTop: what is shown. ChipTop: sub-type chips of the category (only when it has them).
            string filterLine;
            if (view.HasKindFilter)
            {
                filterLine = host.Text.Get(TextKeys.ShowingSub, texts.CategoryName(filter.First()), KindNames(view));
            }
            else
            {
                filterLine = filter.Count > 0
                    ? host.Text.Get(TextKeys.PanelShowing, string.Join(", ", filter.OrderBy(c => c).Select(texts.CategoryName)))
                    : host.Text.Get(TextKeys.PanelShowingAll);
            }
            // Right to left, with a gap between them: "Clear filter", "Keep filter", "Show/Hide (F6)", "400 m rings".
            // With a filter there are four buttons: the first two and the rings are narrower, so the line "Showing: ..." keeps about 316 units.
            const float buttonGap = 16f;
            const float clearWidth = 190f, keepWidth = 254f, iconsWidth = 280f;
            float ringsWidth = filter.Count > 0 ? 200f : 280f;
            float keepX = Width - clearWidth - buttonGap - keepWidth;
            float iconsX = filter.Count > 0 ? keepX - buttonGap - iconsWidth : Width - iconsWidth;
            float ringsX = iconsX - buttonGap - ringsWidth;
            float lineWidth = ringsX - buttonGap;
            _ = Text(top, filterLine, 0, FilterTop, (int)lineWidth, 50, 33);
            if (filter.Count > 0)
            {
                // A long list of categories can end with an ellipsis: the tooltip has it in full.
                Image lineHit = Box(top, 0f, FilterTop, lineWidth, 50f, Color.clear);
                lineHit.raycastTarget = true;
                SGModUIResources.SetTooltip(lineHit, filterLine);
            }

            Image rings = MakeButton(top, host.Text.Get(TextKeys.RingsToggle), ringsX, FilterTop - 2f, ringsWidth, 52f, 30, host.ToggleRings, host.ShowRings);
            SGModUIResources.SetTooltip(rings, host.Text.Get(TextKeys.RingsTooltip));

            // "Show/Hide (F6)" (an eye). Pressed = icons shown. The same as F6.
            bool iconsOn = host.IconsShown;
            Image icons = MakeButton(top, string.Empty, iconsX, FilterTop - 2f, iconsWidth, 52f, 30, host.ToggleIcons, iconsOn);
            Color eyeInk = iconsOn ? Palette.InkOnActive : Palette.Ink;
            _ = Box((RectTransform)icons.transform, 10f, 8f, 32f, 32f, eyeInk, null, UiSprites.Ring);
            _ = Box((RectTransform)icons.transform, 19f, 17f, 14f, 14f, eyeInk, null, UiSprites.Disc);
            TMPro.TextMeshProUGUI iconsLabel = Text((RectTransform)icons.transform, "<b>" + host.Text.Get(TextKeys.PanelIcons, host.KeyLabels.Markers) + "</b>",
                48f, 0f, (int)iconsWidth - 58, 48, 28, TMPro.TextAlignmentOptions.Center);
            iconsLabel.color = eyeInk;
            SGModUIResources.SetTooltip(icons, host.Text.Get(TextKeys.PanelIconsTooltip, host.KeyLabels.Markers));

            if (filter.Count > 0)
            {
                _ = MakeButton(top, host.Text.Get(TextKeys.PanelClearFilter), Width - clearWidth, FilterTop - 2f, clearWidth, 52f, 30,
                    () => { scrollToTop = true; host.ClearFilter(); }, false);
                // When active, the check mark has its own space and the label starts after it.
                string keepText = host.Text.Get(TextKeys.PanelKeepFilter);
                Image keep = MakeButton(top, host.KeepsFilter ? string.Empty : keepText, keepX, FilterTop - 2f, keepWidth, 52f, 30,
                    host.ToggleKeepFilter, host.KeepsFilter);
                if (host.KeepsFilter)
                {
                    TMPro.TextMeshProUGUI label = Text((RectTransform)keep.transform, "<b>" + keepText + "</b>", 44f, 0f, (int)keepWidth - 54, 48, 30,
                        TMPro.TextAlignmentOptions.Center);
                    label.color = Palette.InkOnActive;
                    _ = Box((RectTransform)keep.transform, 8f, 10f, 28f, 28f, Palette.InkOnActive, null, UiSprites.Check);
                }
                SGModUIResources.SetTooltip(keep, host.Text.Get(TextKeys.PanelKeepFilterTooltip, host.KeyLabels.Markers));
            }

            if (transportLine)
            {
                // The chip row is free: the buses in use and the need of the lines, in full words.
                _ = Text(top, Muted(host.Text.Get(TextKeys.PanelBuses, transport.FleetInUse, transport.FleetSize, transport.FleetNeeded)),
                    0, ChipTop + 6f, (int)Width, 44, 30);
            }
            if (chips.Count > 0)
            {
                float chipWidth = (Width - (chips.Count - 1) * 12f) / chips.Count;
                for (int i = 0; i < chips.Count; i++)
                {
                    ServiceKind kind = chips[i];
                    Image chip = MakeButton(top, host.KindChip(kind), i * (chipWidth + 12f), ChipTop, chipWidth, 52f, 28,
                        () => { scrollToTop = true; host.ToggleKind(kind); }, host.IsKindChosen(kind));
                    // A colour dot: the building colour of the sub-type, so the chip and the map agree.
                    // Education levels show their numeral (I, II, III), the same as the map badge.
                    string numeral = MapMarkers.LevelNumeral(kind);
                    float dotSize = numeral.Length > 0 ? 36f : 24f;   // Room for the numeral at the smallest text size (26)
                    Image dot = Box((RectTransform)chip.transform, 10f, (48f - dotSize) / 2f, dotSize, dotSize, host.KindColour(kind), null, UiSprites.Disc);
                    if (numeral.Length > 0)
                    {
                        TMPro.TextMeshProUGUI n = Text((RectTransform)dot.transform, "<b>" + numeral + "</b>", 0, 0, 36, 36, 26, TMPro.TextAlignmentOptions.Center);
                        n.color = Palette.InkOnActive;
                    }
                }
            }

            // Tabs: counts come from the same view as the list, so they always match it. Nature alone has no Buildings tab.
            const float tabWidth = (Width - 16f) / 2f;
            _ = MakeButton(top, host.Text.Get(TextKeys.TabProblems, cards.Count(a => a.IsProblem)), 0, tabTop, tabWidth, TabHeight, 30,
                () => ChooseTab(TabProblems), tab == TabProblems);
            if (!natureOnly)
            {
                _ = MakeButton(top, host.Text.Get(TextKeys.TabBuildings, buildings.Count), tabWidth + 16f, tabTop, tabWidth, TabHeight, 30,
                    () => ChooseTab(TabBuildings), tab == TabBuildings);
            }
        }

        // ---------- Signatures of the sections (F3) ----------

        /// <summary>
        /// A hash of what each section would show: the texts it would write and the numbers behind them. Two builds with the same
        /// signature look the same, so the second one is skipped. A part of the state that a player action changes (tab, filter,
        /// selection, theme, text size) is in the signatures too, as a second guard: those actions rebuild everything anyway.
        /// </summary>
        private (ulong Top, ulong List, ulong Detail) Signatures(CityReport report, ViewFilter view, IReadOnlyList<Advice> cards,
            IReadOnlyList<BuildingReport> buildings, ProblemTexts texts, float tabTop, bool hasSelection)
        {
            // Header and category cards
            Fnv t = Fnv.Start();
            t.Add((int)Palette.Theme);
            t.Add(TextScale, 100);
            t.Add(tab);
            t.Add(tabTop, 1);
            t.Add(hasSelection);
            t.Add(host.Notice);
            t.Add(report.Overview?.WarmingUp ?? false);   // 1.6.0 §1.9.3: the header and the list show the warming up and the traffic notice
            t.Add(host.TrafficSettling);
            t.Add(Header(report, view));
            ViewTotals totals = ViewTotals.Of(buildings);
            t.Add(totals.Cost, 1);
            t.Add(totals.Workers, 1);
            t.Add(totals.Jobs, 1);
            t.Add(totals.Vacancies, 1);
            t.Add(totals.Jobs > 0f ? host.Insight.Staff(totals) : null);
            foreach (Category c in host.Filter.OrderBy(c => c))
            {
                t.Add((int)c);
            }
            t.Add(view.HasKindFilter);
            foreach (ServiceKind kind in host.ChipKinds)
            {
                t.Add(host.KindChip(kind));
                t.Add(host.IsKindChosen(kind));
            }
            t.Add(host.KeepsFilter);
            t.Add(host.IconsShown);
            t.Add(host.ShowRings);
            t.Add(cards.Count(a => a.IsProblem));
            t.Add(buildings.Count);
            ProblemCounts.Totals badge = ProblemCounts.Split(host.Advice);
            t.Add(badge.City);
            t.Add(badge.CityCritical);
            t.Add(badge.Services);
            t.Add(badge.ServicesCritical);
            foreach (CategorySummary c in report.Categories)
            {
                t.Add((int)c.Category);
                t.Add(c.Count);
                (Severity chipLevel, int chipCount) = ProblemCounts.Chip(host.Advice, c.Category);
                t.Add((int)chipLevel);
                t.Add(chipCount);
                t.Add(c.Usage, 100);
                t.Add(c.FireCount);
                t.Add(c.FireUsage, 100);
                t.Add(c.Cost, 1);
                t.Add(c.HomesAtRisk);
                t.Add(c.AtRisk);
                t.Add(c.GameAlerts);
                t.Add(c.FleetInUse);
                t.Add(c.FleetSize);
                t.Add(c.FleetNeeded);
                t.Add(c.Count > 0 && c.Category != Category.Nature && !c.Category.IsUtility() ? host.Insight.Filling(c) : null);
            }
            NatureSummary nature = report.Nature;
            t.Add(nature != null && nature.HasHomes);
            t.Add(report.Overview?.Settling == true);
            t.Add(nature?.Average ?? 0f, 10);
            t.Add(nature?.ShareBelowGood ?? 0f, 10);
            IReadOnlyList<ParkSnapshot> parks = report.Parks;
            t.Add(parks?.Count ?? 0);
            t.Add(parks != null ? parks.Sum(p => p.MonthlyCost) : 0f, 1);

            // List
            Fnv l = Fnv.Start();
            l.Add(report.Overview?.WarmingUp ?? false);   // 1.6.0 §1.9.3
            l.Add(host.TrafficSettling);
            l.Add((int)Palette.Theme);
            l.Add(TextScale, 100);
            l.Add(tab);
            l.Add(buildingLimit);
            l.Add((int)host.Sort);
            l.Add((int)host.StatusFilter);
            l.Add(host.SelectedLot);
            l.Add(host.SelectedProblem);
            l.Add(host.FocusedCard);
            l.Add(host.FocusIsAll);
            l.Add(host.FocusAllCount);
            l.Add(host.FocusReading);   // 1.6.0 §1.4
            l.Add(host.FocusNotice);
            l.Add(host.ActivePlan?.Id);
            int open = 0;
            foreach (string key in expanded)
            {
                open ^= key.GetHashCode();
            }
            l.Add(open);
            l.Add(expanded.Count);
            if (tab == TabProblems)
            {
                bool urgent = report.Overview?.Finance != null && FinanceView.Verdict(report.Overview.Finance) == FinanceVerdict.Urgent;
                l.Add(urgent ? FinanceMath.MonthsOfCash(report.Overview.Finance) ?? 0 : -1);
                foreach (Advice a in cards)
                {
                    AddCardSignature(ref l, a, texts);
                }
            }
            else
            {
                IReadOnlyList<TransitLine> lines = host.TransitLines;
                if (host.Filter.Contains(Category.Transport) && lines != null)
                {
                    l.Add(lines.Count);
                    l.Add(host.HighlightLine);
                    foreach (TransitLine line in lines)
                    {
                        l.Add(line.Id);
                        l.Add(line.Number);
                        TransitLineStats st = line.Stats;
                        l.Add(st != null);
                        if (st != null)
                        {
                            l.Add(st.Users);
                            l.Add(st.Assigned);
                            l.Add(st.Optimal);
                            l.Add(st.Stops);
                            l.Add(st.LengthMeters, 0.1);
                            l.Add(st.CostPerCommuter, 1);
                            l.Add(st.MissingBuses);
                        }
                    }
                    CityAdvisor.src.Core.City.PulseSnapshot pulse = report.Overview?.Pulse;
                    l.Add(pulse?.CarShare ?? -1f, 1);
                    l.Add(pulse?.BusShare ?? -1f, 1);
                    l.Add(pulse?.WalkShare ?? -1f, 1);
                }
                List<BuildingReport> ordered = BuildingOrder.Apply(buildings, null, host.Sort, BuildingFilter.All).ToList();
                int selectedAt = ordered.FindIndex(b => b.Snapshot.LotIndex == host.SelectedLot);
                int limit = Math.Max(buildingLimit, selectedAt + 1);
                l.Add(ordered.Count);
                for (int i = 0; i < ordered.Count && i < limit; i++)
                {
                    AddRowSignature(ref l, ordered[i], texts);
                }
            }
            AddVehicleSignature(ref l);

            // Detail
            Fnv d = Fnv.Start();
            d.Add((int)Palette.Theme);
            d.Add(TextScale, 100);
            d.Add(hasSelection);
            d.Add(detailHeight, 1);
            d.Add(host.SelectedLot);
            d.Add(host.SelectedProblem);
            BuildingReport selected = Find(report, host.SelectedLot);
            if (selected != null)
            {
                d.Add((long)ScanFingerprint.OfBuilding(selected.Snapshot));
                d.Add(texts.Status(selected.Diagnosis));
                d.Add(selected.Usage, 1000);
                d.Add(Tag(selected, texts));
                d.Add(host.CatchmentOf(selected)?.Count ?? -1);
                foreach (CategorySummary c in report.Categories)
                {
                    d.Add(c.FleetInUse);
                    d.Add(c.FleetSize);
                    d.Add(c.FleetNeeded);
                }
                foreach (Advice a in host.Advice)
                {
                    d.Add(a.Id);
                    d.Add((int)a.Severity);
                }
            }
            Advice problem = host.SelectedProblem != null ? host.Advice.FirstOrDefault(a => a.Id == host.SelectedProblem) : null;
            if (problem != null)
            {
                AddCardSignature(ref d, problem, texts);
            }
            AddVehicleSignature(ref d);
            return (t.Value, l.Value, d.Value);
        }

        /// <summary>1.7.0 B6.2: the fix of a card, with the line about the wider streets under it when there is one.</summary>
        private string FixOf(Advice advice)
        {
            string line = host.WideningLine(advice.Id);
            string fix = host.AdviceTexts.Fix(advice);
            return string.IsNullOrEmpty(line) ? fix : fix + "\n" + line;
        }

        /// <summary>1.7.0 B6.3: the note of a card. The general warning goes away when the line says what is in the way.</summary>
        private string NoteOf(Advice advice)
        {
            return host.WideningNote(advice.Id) ?? host.AdviceTexts.Note(advice);
        }

        /// <summary>The texts of a card, its level and its open parts: what the card (and its building rows) would show.</summary>
        private void AddCardSignature(ref Fnv h, Advice a, ProblemTexts texts)
        {
            h.Add(a.Id);
            h.Add((int)a.Severity);
            h.Add(host.AdviceTexts.Title(a));
            h.Add(host.AdviceTexts.Cause(a));
            h.Add(NoteOf(a));
            h.Add(host.AdviceTexts.Consequence(a));
            h.Add(FixOf(a));
            h.Add(host.AdviceTexts.Money(a));
            h.Add(a.Places.Count);
            h.Add(a.Plan != null);
            h.Add(a.Spend == null ? -1 : (int)a.Spend.Risk);
            h.Add(a.CityGoal);
            h.Add(MilestoneRules.HelpsStar(host.Report.Overview?.Milestones, a));
            if (IsPlanOpen(a))
            {
                foreach (string line in host.Plans.Lines(a.Service.Value, a.Plan))
                {
                    h.Add(line);
                }
            }
            h.Add(a.HomeList.Count);
            if (expanded.Contains(HomesKey(a)))
            {
                h.Add(host.Contract.Wealth);
                foreach (HomeLink link in a.HomeList.Take(HomeRowLimit))
                {
                    h.Add(link.Home.LotIndex);
                    h.Add(link.Home.GameWealth, 10);
                    h.Add(link.Home.Residents);
                    h.Add(link.Counter ?? -1);
                    h.Add((int?)CityAdvisor.src.Core.Outcomes.HomeWealth.MainBrake(link.Home) ?? -1);
                }
            }
            if (HasBuildings(a))
            {
                h.Add(a.Group.Buildings.Count);
                if (expanded.Contains(a.Id))
                {
                    (List<BuildingReport> shown, int hidden) = ExpandedRows(a);
                    h.Add(hidden);
                    foreach (BuildingReport b in shown)
                    {
                        AddRowSignature(ref h, b, texts);
                    }
                }
            }
        }

        private void AddRowSignature(ref Fnv h, BuildingReport b, ProblemTexts texts)
        {
            h.Add(b.Snapshot.LotIndex);
            h.Add(texts.BuildingName(b));
            h.Add(texts.Chip(b));
            h.Add(Tag(b, texts));
            h.Add(b.Usage, 100);
            h.Add(b.IsOpen);
            h.Add((int)b.Level);
            h.Add(host.Insight.Arrow(b.Snapshot.Trend));
        }

        /// <summary>The vehicle list under the selected building.</summary>
        private void AddVehicleSignature(ref Fnv h)
        {
            int lot = host.SelectedLot;
            if (lot < 0)
            {
                return;
            }

            h.Add(host.FleetRow(lot));
            IReadOnlyList<FleetListRow> rows = host.VehicleList(lot);
            h.Add(rows != null ? FleetList.Key(rows) : null);
        }

        /// <summary>A tab button: another tab shows another list, so the detail and the open proposal close.</summary>
        private void ChooseTab(int chosen)
        {
            tab = chosen;
            scrollToTop = true;
            host.ClearSelection();   // Closes the detail and the proposal, and draws the panel again
        }

        /// <summary>The two buttons at the right of the header: Services | City. A mode change closes the detail.</summary>
        private void ModeSwitch()
        {
            Image services = MakeButton(top, host.Text.Get(TextKeys.ModeServices), Width - 416f, 0f, 200f, 52f, 30, () => ChooseMode(false), !cityMode);
            Image city = MakeButton(top, host.Text.Get(TextKeys.ModeCity), Width - 208f, 0f, 200f, 52f, 30, () => ChooseMode(true), cityMode);

            // The problems (Critical and Warning cards) of the whole city, at the corner of each button: red when one is Critical.
            ProblemCounts.Totals t = ProblemCounts.Split(host.Advice);
            Badge(services, Width - 216f - BadgeInset, t.Services, t.ServicesCritical, TextKeys.ModeServicesBadge);
            Badge(city, Width - 8f - BadgeInset, t.City, t.CityCritical, TextKeys.ModeCityBadge);
        }

        /// <summary>The gap between the count badge and the right edge of its tab: the badge sits inside the tab.</summary>
        private const float BadgeInset = 6f;

        /// <summary>The height of the Services and City tabs.</summary>
        private const float ModeTabHeight = 52f;

        private void Badge(Image button, float right, int count, bool critical, string tooltipKey)
        {
            if (count <= 0)
            {
                return;
            }

            // One red for all the badges (the tooltip says how many are critical). Round, inside the tab at its right end,
            // a small gap from the edge and centred in the height. It grows with the text size, but never past the tab.
            float d = BadgeLabel.DiameterInside(TextScale, ModeTabHeight, BadgeInset);
            float y = (ModeTabHeight - d) / 2f;
            (_, TMPro.TextMeshProUGUI label) = CountBadge(top, right - d, y, d, count);
            SGModUIResources.SetTooltip(button, host.Text.Get(tooltipKey, count));

            // The tab's own label moves left of the badge.
            TMPro.TextMeshProUGUI own = button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (own != null)
            {
                own.margin = new Vector4(0f, 0f, d + BadgeInset, 0f);
            }
        }

        /// <summary>
        /// A count badge: a dark thin line, a white ring and a red disc with the count in bold white, centred. "99+" above 99.
        /// The ModButton badge uses it too. <paramref name="x"/> and <paramref name="y"/> are the top left corner (y down).
        /// </summary>
        internal static (Image Root, TMPro.TextMeshProUGUI Label) CountBadge(Transform parent, float x, float y, float diameter, int count)
        {
            float k = diameter / 60f;
            float dark = Mathf.Max(1f, Mathf.Round(2f * k));
            float white = Mathf.Max(1f, Mathf.Round(3f * k));
            float edge = dark + white;
            Image outer = Box(parent, x, y, diameter, diameter, Palette.BadgeOuter, null, UiSprites.Disc);
            _ = Box((RectTransform)outer.transform, dark, dark, diameter - (2f * dark), diameter - (2f * dark), Palette.BadgeRing, null, UiSprites.Disc);
            float inner = diameter - (2f * edge);
            Image disc = Box((RectTransform)outer.transform, edge, edge, inner, inner, Palette.BadgeRed, null, UiSprites.Disc);
            TMPro.TextMeshProUGUI label = Text((RectTransform)disc.transform, string.Empty, 0, 0, (int)inner, (int)inner, 30, TMPro.TextAlignmentOptions.Center);
            label.color = Palette.InkOnActive;
            label.raycastTarget = false;
            SetBadgeCount(label, count, diameter);
            return (outer, label);
        }

        /// <summary>The count of a badge in bold: the font follows the disc, and "99+" takes a smaller one.</summary>
        internal static void SetBadgeCount(TMPro.TextMeshProUGUI label, int count, float diameter)
        {
            string text = BadgeLabel.Of(count, System.Globalization.CultureInfo.InvariantCulture);
            float k = diameter / 60f;
            int size = Mathf.Max(1, Mathf.RoundToInt((text.Length >= 3 ? 26f : 38f) * k / Mathf.Max(0.1f, TextScale)));
            label.text = "<b>" + text + "</b>";
            label.fontSizeMax = Scaled(size);
            label.fontSize = Scaled(size);
        }

        /// <summary>True in City mode: a plan opened there draws its site whatever the filter.</summary>
        public bool IsCityMode => cityMode;

        /// <summary>Opens the plan of a goal of City mode (its label key) and puts its row at the top.</summary>
        public void OpenCityGoal(string goalLabelKey)
        {
            if (window == null)
            {
                return;
            }

            OpenCityRow("goal:" + goalLabelKey);
        }

        /// <summary>Opens the outlook of a home class in City mode (P2) and puts its row at the top.</summary>
        public void OpenCityClass(CityAdvisor.src.Core.Outcomes.HomeClass homeClass)
        {
            if (window != null)
            {
                OpenCityRow(CityTab.ClassKey(homeClass));
            }
        }

        private void OpenCityRow(string key)
        {
            cityMode = true;
            scrollToGoalKey = key;
            _ = expanded.Add(key);
            scrollToSelected = true;
            scrollToTop = false;
            host.ClearSelection();
        }

        /// <summary>One home of a list (P2, P3): its wealth, residents and main brake (or the game's counter), and "Go". Height 52.</summary>
        internal static void HomeListRow(IPanelHost host, RectTransform rows, float width, CityAdvisor.src.Core.Outcomes.HomeWealthInput home, int? counter)
        {
            const float left = 40f, height = 52f, goWidth = 140f;
            RectTransform row = SGModUIResources.AddRow(rows, height + 6f);
            Transform box = BorderedBox(row, left, 0f, width - left, height, Palette.RowBackground, Palette.Border).transform;
            string why = "\u2014";
            if (counter.HasValue)
            {
                why = host.Text.Get(WealthKeys.RiskCounter, counter.Value);
            }
            else if (host.Contract.Wealth && CityAdvisor.src.Core.Outcomes.HomeWealth.MainBrake(home) is CityAdvisor.src.Core.Outcomes.WealthRow brake)
            {
                why = host.Text.Get(WealthText.RowKey(brake));
            }
            string line = host.Text.Get(WealthKeys.ClassHomeRow, WealthText.Points(home.GameWealth, host.Text.Culture), home.Residents, why);
            _ = Text(box, line, 16f, 6f, (int)(width - left - goWidth - 44f), 38, 28);
            int lot = home.LotIndex;
            _ = SecondaryButton(box, host.Text.Get(TextKeys.ActionGo), width - left - goWidth - 10f, 4f, goWidth, 40f, 28, () => host.OpenHome(lot));
        }

        /// <summary>
        /// The amber band of the focus mode, one line: what the map shows ("On the map: unsafe area (11)") and one X to go
        /// back to the normal map. With all the alerts it adds the legend (a disc in the map colour per alert).
        /// </summary>
        internal static void FocusBand(IPanelHost host, RectTransform rows, float width)
        {
            string id = host.FocusedCard;
            bool all = host.FocusIsAll;
            if (id == null && !all && host.FocusNotice == null)
            {
                return;
            }

            IReadOnlyList<Advice> alerts = FocusPlaces.Cards(host.Advice);
            string title;
            int discColour = -1;
            if (all)
            {
                title = host.Text.Get(TextKeys.FocusBarAll, host.FocusAllCount);
            }
            else if (id == null)
            {
                title = host.FocusNotice;   // 1.6.0 §1.4: the focus closed; its notice stays until the close button
            }
            else if (host.FocusReading)
            {
                title = host.Text.Get(TextKeys.FocusReading);   // 1.6.0 §1.4: the marks stay while the line settles
            }
            else
            {
                Advice card = host.Advice.FirstOrDefault(a => a.Id == id)
                    ?? (id == CityAdvisor.src.Core.Zoning.ZoneGuide.CardId ? host.Zone?.FocusCard() : null);
                title = host.Text.Get(TextKeys.FocusBar, card != null ? host.AdviceTexts.FocusItem(card) : string.Empty);
                for (int i = 0; card != null && i < alerts.Count; i++)
                {
                    if (alerts[i].Id == card.Id)
                    {
                        discColour = i;
                    }
                }
            }

            RectTransform row = SGModUIResources.AddRow(rows, 72f);
            Color tint = Palette.ChipWatch;
            RectTransform band = (RectTransform)Box(row, 0f, 0f, width, 64f, new Color(tint.r, tint.g, tint.b, 0.35f)).transform;
            float textX = 16f;
            if (!all)
            {
                Color disc = discColour >= 0 ? Palette.AlertColours[discColour % Palette.AlertColours.Length] : Palette.ChipWatch;
                _ = Box(band, 16f, 22f, 20f, 20f, disc, null, UiSprites.Disc);
                textX = 44f;
            }
            _ = Text(band, "<b>" + title + "</b>", textX, 10, (int)(width - textX - 80f), 44, 30);

            Image exit = SecondaryButton(band, null, width - 56f, 8f, 48f, 48f, 28, host.ExitFocus);
            _ = Box((RectTransform)exit.transform, 8f, 8f, 28f, 28f, Palette.Ink, null, UiSprites.Close);
            SGModUIResources.SetTooltip(exit, host.Text.Get(TextKeys.FocusExit));

            if (!all)
            {
                return;
            }

            const int maxRows = 6;
            for (int i = 0; i < alerts.Count && i < maxRows; i++)
            {
                Advice chosen = alerts[i];
                RectTransform legend = SGModUIResources.AddRow(rows, 48f);
                RectTransform back = BarRow(legend, 0f, width, 44f, Palette.RowBackground, null, () => host.ShowPlaces(chosen));
                _ = Box(back, 16f, 11f, 22f, 22f, Palette.AlertColours[i % Palette.AlertColours.Length], null, UiSprites.Disc);
                _ = Text(back, host.AdviceTexts.FocusItem(chosen), 52, 6, (int)width - 72, 34, 27);
            }
            if (alerts.Count > maxRows)
            {
                RectTransform more = SGModUIResources.AddRow(rows, 40f);
                _ = Text(more, Muted("+" + (alerts.Count - maxRows)), 16, 4, 200, 34, 27);
            }
        }

        /// <summary>
        /// The switch "All on the map": the places of all the alerts, one colour each, on the map. At the right of a section
        /// header. Hidden with fewer than two alerts on the map, or when the game alerts are off (game check).
        /// </summary>
        internal static void MapAllToggle(IPanelHost host, RectTransform parent, float right, float y)
        {
            if (!host.Contract.Alerts || FocusPlaces.Cards(host.Advice).Count < 2)
            {
                return;
            }

            bool all = host.FocusIsAll;
            Image button = MakeButton(parent, host.Text.Get(TextKeys.CityAlertsMapAll), right - 320f, y, 320f, 48f, 28, host.FocusAllAlerts, all);
            if (all)
            {
                SGModUIResources.SetTooltip(button, host.Text.Get(TextKeys.FocusExit));
            }
        }

        private void ChooseMode(bool city)
        {
            if (cityMode == city)
            {
                return;
            }

            cityMode = city;
            scrollToTop = true;
            host.ClearSelection();
        }

        /// <summary>
        /// City mode header, two lines. Line 1: residents and the five stars (earned ones filled) with "3 of 5".
        /// Line 2: cash with an arrow for its direction, then the monthly balance and the debt, each in the colour of its mood.
        /// A missing value is a dash.
        /// </summary>
        private static void MoveX(TMPro.TextMeshProUGUI label, float x)
        {
            RectTransform rect = (RectTransform)label.transform;
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        }

        private void CityHeader(CityReport report)
        {
            CityAdvisor.src.Core.City.CityOverview overview = report.Overview;
            const string none = "—";
            const int lineWidth = (int)Width - 440;   // The mode switch is at the right of line 1

            // 1.3.0: no population yet (just after a load): "Reading city data…", never "0 residents".
            string head = report.Population.HasValue && report.Population.Value > 0
                ? host.Text.Get(TextKeys.CityHeadPopulation, report.Population.Value.ToString("N0", host.Text.Culture))
                : host.Text.Get(TextKeys.CityReading);
            TMPro.TextMeshProUGUI residents = Text(top, "<b>" + head + "</b>", 0, 0, lineWidth, 52, 38);
            float residentsWidth = residents.GetPreferredValues(residents.text, 10000f, 0f).x;

            // The change of the last 30 days (the number of the game's bar), with an arrow. Nothing when it could not be read.
            CityAdvisor.src.Core.City.CityTrends trends = report.Trends;
            TMPro.TextMeshProUGUI changeLabel = null;
            string changeTip = null;
            Sprite arrow = null;
            Color ink = Palette.InkMuted;
            float changeWidth = 0f;
            if (trends?.PopulationChange30 != null)
            {
                int change = trends.PopulationChange30.Value;
                CityAdvisor.src.Core.City.TrendDirection direction = change > 0 ? CityAdvisor.src.Core.City.TrendDirection.Up
                    : change < 0 ? CityAdvisor.src.Core.City.TrendDirection.Down : CityAdvisor.src.Core.City.TrendDirection.Flat;
                ink = change > 0 ? Palette.InkGreen : change < 0 ? Palette.InkRed : Palette.InkMuted;
                arrow = direction == CityAdvisor.src.Core.City.TrendDirection.Up ? UiSprites.ArrowUp
                    : direction == CityAdvisor.src.Core.City.TrendDirection.Down ? UiSprites.ArrowDown : UiSprites.Flat;
                string signed = change > 0 ? "+" + change.ToString("N0", host.Text.Culture) : change < 0 ? "\u2212" + Math.Abs(change).ToString("N0", host.Text.Culture) : "0";
                changeLabel = Text(top, "<b>" + (change == 0 ? Muted(signed) : Colored(signed, ink)) + "</b>", 0, 6, 220, 44, 30);
                changeWidth = 32f + Mathf.Min(changeLabel.GetPreferredValues(changeLabel.text, 10000f, 0f).x, 220f) + 8f;
                changeTip = host.Text.Get(TextKeys.CityHeadPopTip, signed);
                if (trends.PopulationChange12.HasValue)
                {
                    int c12 = trends.PopulationChange12.Value;
                    changeTip += " " + host.Text.Get(TextKeys.CityHeadPopTip12, c12 > 0 ? "+" + c12.ToString("N0", host.Text.Culture) : c12.ToString("N0", host.Text.Culture));
                }
            }

            int earned = overview?.Milestones != null ? overview.Milestones.Stars : -1;
            string countText = Muted(host.Text.Get(TextKeys.CityHeadStars, earned >= 0 ? earned.ToString(host.Text.Culture) : none));
            TMPro.TextMeshProUGUI countLabel = Text(top, countText, 0, 8, 260, 44, 30);
            float countWidth = Mathf.Min(countLabel.GetPreferredValues(countLabel.text, 10000f, 0f).x, 260f);

            // Each part after the one before it; when the line is short, "N of 5" goes first, then the residents text shrinks.
            CityAdvisor.src.Core.City.HeaderPlaces places = CityAdvisor.src.Core.City.HeaderLayout.Place(residentsWidth, changeWidth, 5 * 34f, countWidth, lineWidth);
            ((RectTransform)residents.transform).sizeDelta = new Vector2(places.ResidentsWidth, 52f);
            if (changeLabel != null)
            {
                MoveX(changeLabel, places.ChangeX + 32f);
                _ = Box(top, places.ChangeX, 14f, 24f, 24f, ink, null, arrow);
                Image hit = Box(top, places.ChangeX, 4f, changeWidth, 44f, Color.clear);
                hit.raycastTarget = true;
                SGModUIResources.SetTooltip(hit, changeTip);
            }

            for (int i = 0; i < 5; i++)
            {
                _ = Box(top, places.StarsX + (i * 34f), 10f, 30f, 30f, i < earned ? Palette.ChipWatch : Palette.Track, null, UiSprites.Star);
            }
            if (places.ShowCount)
            {
                MoveX(countLabel, places.CountX);
            }
            else
            {
                // No room for "N of 5": it is the tooltip of the stars.
                UnityEngine.Object.Destroy(countLabel.gameObject);
                Image starsHit = Box(top, places.StarsX, 6f, 5 * 34f, 40f, Color.clear);
                starsHit.raycastTarget = true;
                SGModUIResources.SetTooltip(starsHit, host.Text.Get(TextKeys.CityHeadStars, earned >= 0 ? earned.ToString(host.Text.Culture) : none));
            }

            CityAdvisor.src.Core.City.FinanceSnapshot f = overview?.Finance;
            string cash = f != null ? host.Text.Get(TextKeys.CityHeadCash, host.Money((float)f.Balance)) : host.Text.Get(TextKeys.CityHeadCash, none);
            TMPro.TextMeshProUGUI cashLabel = Text(top, "<b>" + cash + "</b>", 0, 58, 700, 44, 32);
            float cashWidth = Mathf.Min(cashLabel.GetPreferredValues(cashLabel.text, 10000f, 0f).x, 700f);
            // 1.3.0: the balance is not shown from a load until the game confirms it at the first new month.
            bool flowKnown = f != null && !f.Provisional;
            if (flowKnown)
            {
                CityAdvisor.src.Core.City.TrendDirection direction = f.MonthlyCashFlow > 0 ? CityAdvisor.src.Core.City.TrendDirection.Up
                    : f.MonthlyCashFlow < 0 ? CityAdvisor.src.Core.City.TrendDirection.Down : CityAdvisor.src.Core.City.TrendDirection.Flat;
                Sprite sprite = direction == CityAdvisor.src.Core.City.TrendDirection.Up ? UiSprites.ArrowUp
                    : direction == CityAdvisor.src.Core.City.TrendDirection.Down ? UiSprites.ArrowDown : UiSprites.Flat;
                _ = Box(top, cashWidth + 10f, 66f, 28f, 28f, f.MonthlyCashFlow >= 0 ? Palette.InkGreen : Palette.InkRed, null, sprite);
            }

            string flow = f != null ? host.Money((float)f.MonthlyCashFlow) : none;
            string line = f != null && f.Provisional ? ""
                : "<b>" + Colored(host.Text.Get(TextKeys.CityHeadFlow, flow), f == null || f.MonthlyCashFlow >= 0 ? Palette.InkGreen : Palette.InkRed) + "</b>";
            if (f != null && f.DebtToGdp.HasValue)
            {
                CityAdvisor.src.Core.City.Mood debtMood = CityAdvisor.src.Core.City.FinanceView.DebtLevel(f);
                Color debtColour = debtMood == CityAdvisor.src.Core.City.Mood.Good ? Palette.InkGreen
                    : debtMood == CityAdvisor.src.Core.City.Mood.Bad ? Palette.InkRed
                    : debtMood == CityAdvisor.src.Core.City.Mood.Fair ? Palette.InkAmber : Palette.InkMuted;
                line += (line.Length > 0 ? Muted(" · ") : "") + "<b>" + Colored(host.Text.Get(TextKeys.CityHeadDebt, Rounding.Whole((float)f.DebtToGdp.Value)), debtColour) + "</b>";
            }
            _ = Text(top, line, (int)(cashWidth + 48f), 58, (int)(Width - cashWidth - 48f), 44, 32);
        }

        /// <summary>
        /// Third line of the header: the staff of the shown buildings, then their monthly cost, each with its (?) sign.
        /// Nothing when there are no jobs and no cost.
        /// </summary>
        private void StaffLine(ViewTotals totals, float y)
        {
            float x = 0f;
            if (totals.Jobs > 0f)
            {
                TMPro.TextMeshProUGUI staff = Text(top, Muted(host.Insight.Staff(totals)), 0, y, (int)Width - 50, 36, 28);
                float staffWidth = DrawnWidth(staff, Width - 50f);
                Help(top, "staff", TextKeys.PanelStaffTooltip, staffWidth + 12f, y + 1f, 0f, staffWidth + 12f + HelpSize);
                x = staffWidth + 12f + HelpSize + 18f;
            }
            if (totals.Cost > 0f)
            {
                string cost = Muted((x > 0f ? "·  " : string.Empty) + host.Text.Get(TextKeys.PanelMonthlyCost, host.Money(totals.Cost)));
                float room = Width - x - HelpSize - 20f;
                TMPro.TextMeshProUGUI label = Text(top, cost, x, y, (int)room, 36, 28);
                float costWidth = DrawnWidth(label, room);
                Help(top, "cost", TextKeys.PanelCostTooltip, x + costWidth + 12f, y + 1f, x, costWidth + 12f + HelpSize);
            }
        }

        /// <summary>
        /// Puts the list where it must be after a refresh. A new tab, filter or mode starts at the top. A new selection puts
        /// the row of the building at the top (its vehicles come under it). Any other refresh keeps the pixels.
        /// </summary>
        private void RestoreScroll(ScrollRect scroll, float savedPixelY)
        {
            bool reveal = scrollToSelected && !scrollToTop && selectedRow != null;
            scrollToGoalKey = null;
            bool toTop = scrollToTop;
            scrollToTop = false;
            scrollToSelected = false;

            // A card button that shows something on the map was pressed: that card goes to the top of the list.
            RectTransform revealCard = null;
            if (revealCardId != null)
            {
                if (Time.realtimeSinceStartup - revealAt <= RevealSeconds && !cardRows.TryGetValue(revealCardId, out revealCard))
                {
                    revealCard = null;
                }
                revealCardId = null;
            }
            if (scroll == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            RectTransform contentRect = scroll.content;
            float x = contentRect.anchoredPosition.x;
            if (toTop)
            {
                contentRect.anchoredPosition = new Vector2(x, 0f);
                scroll.velocity = Vector2.zero;
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
            float max = Mathf.Max(0f, contentRect.rect.height - scroll.viewport.rect.height);
            float target = savedPixelY;
            if (reveal)
            {
                // AddRow makes a row with the default pivot and the content's layout group places it from the top edge:
                // anchoredPosition.y = -(distance from the top of the content) - height * (1 - pivot.y).
                target = -selectedRow.anchoredPosition.y - (selectedRow.rect.height * (1f - selectedRow.pivot.y));
                scroll.velocity = Vector2.zero;
            }
            else if (revealCard != null)
            {
                // The top of the card at the top of the list; near the end of the list it stays as high as the content below allows.
                float rowTop = -revealCard.anchoredPosition.y - (revealCard.rect.height * (1f - revealCard.pivot.y));
                target = ListScroll.OffsetForRow(rowTop, contentRect.rect.height, scroll.viewport.rect.height);
                scroll.velocity = Vector2.zero;
            }
            contentRect.anchoredPosition = new Vector2(x, Mathf.Clamp(target, 0f, max));
        }

        private string KindNames(ViewFilter view)
        {
            return string.Join(", ", view.Kinds.Select(k => host.KindName(k)));
        }

        /// <summary>
        /// Second line of the header, each level: a disc in the colour of its chip (grey at 0), the word and the count in the body ink.
        /// All the parts share one text size: when they do not fit they shrink together, down to 70 %. Returns the width used.
        /// </summary>
        private float SummaryLine(ViewFilter view, float y, float width, int height, int size)
        {
            (int _, int critical, int warning, int watch) = ProblemCounts.Of(host.Advice, view);
            (string Text, int Count, Severity Level)[] parts =
            {
                (host.Text.Get(TextKeys.PanelHeaderCritical, critical), critical, Severity.Critical),
                (host.Text.Get(TextKeys.PanelHeaderWarning, warning), warning, Severity.Warning),
                (host.Text.Get(TextKeys.PanelHeaderWatch, watch), watch, Severity.Watch),
            };
            const float disc = 20f, discGap = 8f, partGap = 24f;
            float signs = (parts.Length * (disc + discGap)) + ((parts.Length - 1) * partGap);

            TMPro.TextMeshProUGUI[] labels = new TMPro.TextMeshProUGUI[parts.Length];
            float[] widths = new float[parts.Length];
            float full = 0f, tall = 1f;
            for (int i = 0; i < parts.Length; i++)
            {
                labels[i] = Text(top, parts[i].Text, 0f, y, (int)width, height, size);
                labels[i].color = Palette.HeaderBody;
                labels[i].enableAutoSizing = false;
                labels[i].fontSize = Scaled(size);
                Vector2 wanted = labels[i].GetPreferredValues(parts[i].Text, 10000f, 0f);
                widths[i] = wanted.x;
                tall = Mathf.Max(tall, wanted.y);
                full += widths[i];
            }

            // Down to 70 % of the normal size, like every other label: a large text size has more to give.
            float scale = Mathf.Min((width - signs) / Mathf.Max(1f, full), (height + 4f) / tall);
            scale = Mathf.Clamp(scale, Mathf.Min(1f, size * MinTextScale / Scaled(size)), 1f);
            float x = 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                labels[i].fontSize = Scaled(size) * scale;
                float line = labels[i].GetPreferredValues(parts[i].Text, 10000f, 0f).y;
                x += i > 0 ? partGap : 0f;
                _ = Box(top, x, y + Mathf.Max(0f, (line - disc) / 2f), disc, disc,
                    parts[i].Count > 0 ? Palette.ChipOf(parts[i].Level) : Palette.Track, null, UiSprites.Disc);
                x += disc + discGap;

                float w = Mathf.Min(Mathf.Ceil(widths[i] * scale) + 2f, Mathf.Max(0f, width - x));
                MoveX(labels[i], x);
                // A label draws nothing when its box is lower than one line, so the box gets the line and a little more.
                labels[i].rectTransform.sizeDelta = new Vector2(w, Mathf.Max(height, line) + 8f);
                x += w;
            }
            return x;
        }

        /// <summary>The same line as one text: what a new city says, and the part of the header in the signature (F3).</summary>
        private string Header(CityReport report, ViewFilter view)
        {
            // SPEC v8.5, 5: a new city without any public service says so, with no numbers.
            if (report.Buildings.Count == 0)
            {
                return "<b>" + host.Text.Get(TextKeys.PanelNoServices) + "</b>";
            }

            // 1.6.0 §1.9.3: while the game warms up, the header says it is reading, not the counts (which would be the empty city's).
            if (report.Overview?.WarmingUp == true)
            {
                return "<b>" + host.Text.Get(TextKeys.CityReading) + "</b>";
            }

            // The cards of the Problems tab, not the buildings: a game alert (unemployment) counts too.
            (int total, int critical, int warning, int watch) = ProblemCounts.Of(host.Advice, view);
            const string space = "   ";
            return "<b>" + host.Text.Get(TextKeys.PanelHeaderProblems, total) + "</b>" + space
                + host.Text.Get(TextKeys.PanelHeaderCritical, critical) + space
                + host.Text.Get(TextKeys.PanelHeaderWarning, warning) + space
                + host.Text.Get(TextKeys.PanelHeaderWatch, watch);
        }

        // ---------- Problems tab ----------

        /// <summary>The cards of all the advisors, whatever their domain.</summary>
        private void FillProblems(IReadOnlyList<Advice> cards, ProblemTexts texts)
        {
            FocusBand(host, listRows, RowWidth);

            // Problems of the city first, then of the public services, then what to watch. A section without cards is not drawn.
            (IReadOnlyList<Advice> city, IReadOnlyList<Advice> services, IReadOnlyList<Advice> watch) = ProblemSections.Split(cards);
            // Money first: with the cash and the loan for 6 months or less, what cannot be paid goes last in its section.
            bool urgent = host.Report.Overview?.Finance != null && FinanceView.Verdict(host.Report.Overview.Finance) == FinanceVerdict.Urgent;
            if (urgent)
            {
                int months = FinanceMath.MonthsOfCash(host.Report.Overview.Finance) ?? 0;
                RectTransform note = SGModUIResources.AddRow(listRows, 72);
                float noteHeight = Measure(Amber(host.Text.Get(MonthKeys.Of(TextKeys.MoneyFirst, months), months)), RowWidth - 40f, 28);
                _ = Para(note, Amber("<b>" + host.Text.Get(MonthKeys.Of(TextKeys.MoneyFirst, months), months) + "</b>"), 20f, 4f, RowWidth - 40f, 28, Mathf.Min(noteHeight, 64f));
                city = ProblemSections.MoneyLast(city);
                services = ProblemSections.MoneyLast(services);
            }
            Advice first = ProblemSections.First(city, services);   // Never a card that cannot be paid
            // 1.6.0 §1.9.3: while the game warms up, or still measures the traffic, the list says so. "No problems" never hides that.
            ProblemsNoticeRows notice = ProblemsNotice.Of(host.Report.Overview?.WarmingUp ?? false, host.TrafficSettling, city.Count + services.Count);
            if (notice.Reading)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 56);
                _ = Text(row, Muted(host.Text.Get(TextKeys.ProblemsReading)), 20, 12, (int)RowWidth - 40, 50, 30);
            }
            if (notice.Traffic)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 56);
                _ = Text(row, Muted(host.Text.Get(TextKeys.ProblemsTraffic)), 20, 12, (int)RowWidth - 40, 50, 30);
            }
            if (notice.NoProblems)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 80);
                _ = Text(row, Green(host.Text.Get(TextKeys.ProblemsNone)), 20, 16, (int)RowWidth - 40, 50, 35);
            }

            SectionCards(host.Text.Get(TextKeys.ProblemsCity, city.Count), city, first, texts, true);
            SectionCards(host.Text.Get(TextKeys.ProblemsServices, services.Count), services, first, texts);

            // SPEC v8.3: the cards to watch come after the problems, under their own heading.
            if (watch.Any(a => a.Severity == Severity.Watch))
            {
                RectTransform heading = SGModUIResources.AddRow(listRows, 52);
                _ = Text(heading, "<b>" + Colored(host.Text.Get(TextKeys.ProblemsWatch), Palette.InkWatch) + "</b>", 20, 8, (int)RowWidth - 40, 40, 30);
            }
            foreach (Advice advice in watch)
            {
                AdviceCard(advice, texts, false);
            }
        }

        private void SectionCards(string heading, IReadOnlyList<Advice> section, Advice first, ProblemTexts texts, bool mapToggle = false)
        {
            if (section.Count == 0)
            {
                return;
            }

            RectTransform row = SGModUIResources.AddRow(listRows, 56);
            _ = Text(row, "<b>" + heading + "</b>", 20, 8, (int)RowWidth - (mapToggle ? 360 : 40), 44, 33);
            if (mapToggle)
            {
                MapAllToggle(host, row, RowWidth - 8f, 4f);
            }
            foreach (Advice advice in section)
            {
                AdviceCard(advice, texts, advice == first);
            }
        }

        /// <summary>One button of a card: its label, what it does, and whether it is on.</summary>
        private readonly struct CardAction
        {
            public CardAction(string label, Action onClick, bool active, string tooltip = null)
            {
                Label = label;
                OnClick = onClick;
                Active = active;
                Tooltip = tooltip;
            }

            public string Label { get; }
            public Action OnClick { get; }
            public bool Active { get; }
            public string Tooltip { get; }
        }

        /// <summary>
        /// The buttons of a card, top to bottom: its places on the map (one home: "Go to the home"), the proposal
        /// ("Plan"), and with <paramref name="withGroup"/> the buildings of a group ("View", and "Go" for one building).
        /// </summary>
        private List<CardAction> Actions(Advice advice, bool withGroup, bool withPlaces = true)
        {
            List<CardAction> list = new();
            string placesTip = host.Text.Get(PlaceNames.TooltipKey(advice), host.KeyLabels.Markers);
            bool focused = host.FocusedCard == advice.Id;
            if (!withPlaces)
            {
                // The row above has the "Map" button
            }
            else if (advice.Places.Count > 0 || advice.MapAction == CardMapAction.Line)
            {
                // The label follows what the button does: a line, streets, a stop, homes with stops, or homes.
                string label = advice.MapAction switch
                {
                    CardMapAction.Line => host.Text.Get(TextKeys.ActionShowLine),
                    CardMapAction.Streets => host.Text.Get(TextKeys.ActionShowStreets, advice.Places.Count),
                    CardMapAction.Junction => host.Text.Get(TextKeys.ActionShowJunction),
                    CardMapAction.LossStreets => host.Text.Get(TextKeys.ActionShowLossStreets, advice.Places.Count),
                    CardMapAction.CorridorStreets => host.Text.Get(TextKeys.ActionShowCorridorStreets),
                    CardMapAction.ZoneStreets => host.Text.Get(CityAdvisor.src.Core.Zoning.LotCheckKeys.ZoneShow),
                    CardMapAction.Detour => host.Text.Get(TextKeys.ActionShowDetour),

                    CardMapAction.Stop => host.Text.Get(TextKeys.ActionGoStop),
                    CardMapAction.HomesAndStops => host.Text.Get(TextKeys.ActionShowHomesStops),
                    _ => host.Text.Get(PlaceNames.ButtonKey(advice), advice.Places.Count),
                };
                list.Add(new CardAction(focused ? host.Text.Get(TextKeys.FocusCardOff) : label, () => { RevealCard(advice.Id); host.ShowPlaces(advice); }, focused, placesTip));
            }

            if (advice.CityGoal != null)
            {
                string goal = advice.CityGoal;
                list.Add(new CardAction(host.Text.Get(TextKeys.ActionCityGoal), () => OpenCityGoal(goal), false));
            }

            if (advice.Plan != null)
            {
                bool open = IsPlanOpen(advice);
                list.Add(new CardAction(open ? host.Plans.HideButton : host.Plans.ShowButton, () => { RevealCard(advice.Id); host.TogglePlan(advice); }, open));
            }

            if (withGroup && HasBuildings(advice))
            {
                string key = advice.Id;
                bool open = expanded.Contains(key);
                list.Add(new CardAction(open ? host.Text.Get(TextKeys.ActionHide) : host.Text.Get(TextKeys.ActionView, advice.Group.Buildings.Count), () =>
                {
                    if (!expanded.Remove(key))
                    {
                        _ = expanded.Add(key);
                    }

                    Refresh();
                }, false));
                if (advice.Group.Buildings.Count == 1)
                {
                    int lot = advice.Group.Buildings[0].Snapshot.LotIndex;
                    list.Add(new CardAction(host.Text.Get(TextKeys.ActionGo), () => host.Select(lot, true), false));
                }
            }
            if (advice.HomeList.Count > 0)
            {
                // The homes of the card (P2, P3), in the Services mode and in the City mode.
                string key = HomesKey(advice);
                bool open = expanded.Contains(key);
                list.Add(new CardAction(open ? host.Text.Get(TextKeys.ActionHide) : host.Text.Get(TextKeys.ActionView, advice.HomeList.Count), () =>
                {
                    if (!expanded.Remove(key))
                    {
                        _ = expanded.Add(key);
                    }

                    Refresh();
                }, open));
            }
            return list;
        }

        private const int HomeRowLimit = 5;   // Homes of an opened card; the rest is "and N more"

        /// <summary>The key under which the open list of homes of a card is remembered.</summary>
        private static string HomesKey(Advice advice) => "homes:" + advice.Id;

        /// <summary>The height the buttons of a card need, margins included. 0 without buttons.</summary>
        private static float ActionsHeight(int count)
        {
            return count == 0 ? 0f : (ActionsTop * 2f) + (count * ActionHeight) + ((count - 1) * ActionGap);
        }

        private void PlaceActions(RectTransform card, IReadOnlyList<CardAction> actions)
        {
            for (int i = 0; i < actions.Count; i++)
            {
                CardAction a = actions[i];
                Image button = MakeButton(card, a.Label, ActionsLeft, ActionsTop + (i * (ActionHeight + ActionGap)), ActionWidth, ActionHeight, 31,
                    a.OnClick, a.Active);
                if (!string.IsNullOrEmpty(a.Tooltip))
                {
                    SGModUIResources.SetTooltip(button, a.Tooltip);
                }
            }
        }

        /// <summary>One card: title, then cause, note and fix in full, with its buttons and the proposal of a plan.</summary>
        private void AdviceCard(Advice advice, ProblemTexts texts, bool first, bool inCity = false)
        {
            List<CardAction> actions = Actions(advice, !inCity, !inCity);

            // The NEW chip of the bus advice: until the first click on the card or its buttons, or three city loads.
            bool busNew = !inCity && advice.Id != null && advice.Id.StartsWith(BusCardPrefix, StringComparison.Ordinal)
                && host.IsNewChipVisible(WhatsNew.ChipBusAdvice);
            if (busNew)
            {
                for (int i = 0; i < actions.Count; i++)
                {
                    CardAction original = actions[i];
                    actions[i] = new CardAction(original.Label, () =>
                    {
                        host.DismissNewChip(WhatsNew.ChipBusAdvice);
                        original.OnClick();
                    }, original.Active, original.Tooltip);
                }
            }
            float width = actions.Count > 0 ? RowWidth - 330f : RowWidth - 56f;
            string title = "<b>" + host.AdviceTexts.Title(advice) + "</b>";
            if (MilestoneRules.HelpsStar(host.Report.Overview?.Milestones, advice))
            {
                // Fixing this card also moves a goal of the next star. No change of the card height.
                title += "  " + Green("<size=80%>" + host.Text.Get(TextKeys.CityStarHelps) + "</size>");
            }
            string cause = host.AdviceTexts.Cause(advice);
            string note = NoteOf(advice);
            string consequence = host.AdviceTexts.Consequence(advice);
            string consequenceLine = consequence.Length > 0 ? Amber(host.Text.Get(TextKeys.DetailConsequence)) + " " + consequence : string.Empty;
            string fix = Green("<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b>") + " " + FixOf(advice);
            string money = host.AdviceTexts.Money(advice);
            Color moneyInk = advice.Spend == null || advice.Spend.Risk == MoneyRisk.Fine ? Palette.InkMuted
                : advice.Spend.Risk == MoneyRisk.Strain ? Palette.InkAmber : Palette.InkRed;
            string moneyLine = money.Length > 0 ? Colored(money, moneyInk) : string.Empty;
            float titleHeight = Mathf.Ceil(48f * TextScale);
            float causeHeight = Measure(cause, width, CardTextSize);
            float noteHeight = note.Length > 0 ? Measure(Amber(note), width, CardTextSize) : 0f;
            float fixHeight = Measure(fix, width, CardTextSize);
            float consequenceHeight = consequence.Length > 0 ? Measure(consequenceLine, width, CardTextSize) : 0f;
            float moneyHeight = money.Length > 0 ? Measure(moneyLine, width, CardTextSize) : 0f;
            float textBottom = 10f + titleHeight + BlockGap + causeHeight + BlockGap + (consequence.Length > 0 ? consequenceHeight + BlockGap : 0f)
                + (note.Length > 0 ? noteHeight + BlockGap : 0f) + fixHeight + 16f + (money.Length > 0 ? moneyHeight + BlockGap : 0f);
            float body = Mathf.Max(textBottom, ActionsHeight(actions.Count));

            IReadOnlyList<string> lines = IsPlanOpen(advice)
                ? host.Plans.Lines(advice.Service.Value, advice.Plan)
                : new string[0];
            float lineHeight = Mathf.Ceil(PlanLineHeight * TextScale);
            float extra = lines.Count > 0 ? 26f + (lines.Count * lineHeight) : 0f;

            RectTransform row = SGModUIResources.AddRow(listRows, body + 10f + extra);
            if (!inCity && advice.Id != null)
            {
                cardRows[advice.Id] = row;
            }
            // SPEC v8.5: a click on the card shows it in the bottom box; the chosen card is tinted.
            // In City mode there is no detail box: the card has no click.
            bool chosen = !inCity && host.SelectedProblem == advice.Id;
            // The problem to start with: the tint of a chosen row, a bar in the colour of the buttons and a small chip. It does not look like a button.
            bool start = first && !advice.IsUnaffordable && !inCity;
            RectTransform r = BarRow(row, 0f, RowWidth, body + extra, chosen || start ? Palette.SelectedRow : Palette.RowBackground,
                start ? Palette.ActiveButton : Palette.ForSeverity(advice.Severity), inCity ? null : () =>
                {
                    if (busNew)
                    {
                        host.DismissNewChip(WhatsNew.ChipBusAdvice);
                    }

                    host.SelectProblem(advice.Id);
                });
            float titleX = 28f;
            if (start)
            {
                Image chip = Box(r, titleX, 8f, 120f, 36f, Palette.ActiveButton);
                _ = Text((RectTransform)chip.transform, "<b>" + host.Text.Get(TextKeys.CardFirst) + "</b>", 0, 0, 120, 36, 26, TMPro.TextAlignmentOptions.Center).color = Palette.InkOnActive;
                titleX += 132f;
            }
            if (busNew)
            {
                NewChip(r, titleX, 8f, host.Text.Get(TextKeys.NewChip));
                titleX += NewChipWidth + 12f;
            }
            if (advice.Spend != null && advice.Spend.Risk is MoneyRisk.CannotPay or MoneyRisk.Danger)
            {
                bool no = advice.Spend.Risk == MoneyRisk.CannotPay;
                Color fill = no ? Palette.ChipCritical : Palette.ChipWarning;
                Image chip = Box(r, titleX, 8f, 170f, 36f, fill);
                _ = Text((RectTransform)chip.transform, "<b>" + host.Text.Get(no ? TextKeys.CardNoMoney : TextKeys.CardMoneyRisk) + "</b>", 0, 0, 170, 36, 26, TMPro.TextAlignmentOptions.Center).color = Palette.InkOn(fill);
                titleX += 182f;
            }
            _ = Text(r, title, titleX, 10, (int)(width - (titleX - 28f)), (int)titleHeight, CardTitleSize);
            float y = 10f + titleHeight + BlockGap;
            _ = Para(r, cause, 28f, y, width, CardTextSize, causeHeight);
            y += causeHeight + BlockGap;
            if (consequence.Length > 0)
            {
                _ = Para(r, consequenceLine, 28f, y, width, CardTextSize, consequenceHeight);
                y += consequenceHeight + BlockGap;
            }
            if (note.Length > 0)
            {
                _ = Para(r, Amber(note), 28f, y, width, CardTextSize, noteHeight);
                y += noteHeight + BlockGap;
            }
            _ = Para(r, fix, 28f, y, width, CardTextSize, fixHeight);
            if (money.Length > 0)
            {
                _ = Para(r, moneyLine, 28f, y + fixHeight + BlockGap, width, CardTextSize, moneyHeight);
            }
            PlaceActions(r, actions);

            if (lines.Count > 0)
            {
                _ = Box(r, 12f, body + 6f, RowWidth - 24f, extra - 8f, Palette.ListBackground);
                for (int i = 0; i < lines.Count; i++)
                {
                    string line = i == 0 ? "<b>" + lines[i] + "</b>" : lines[i];
                    _ = Text(r, line, 28, body + 18f + (i * lineHeight), (int)RowWidth - 56, (int)lineHeight, PlanLineSize);
                }
            }

            if (!inCity && HasBuildings(advice) && expanded.Contains(advice.Id))
            {
                (List<BuildingReport> rows, int hidden) = ExpandedRows(advice);
                foreach (BuildingReport b in rows)
                {
                    BuildingRow(b, 78f, false, texts);
                    if (host.SelectedLot == b.Snapshot.LotIndex)
                    {
                        VehicleList(b.Snapshot.LotIndex);   // The same list as the Buildings tab, open under the row
                    }
                }
                if (hidden > 0)
                {
                    // F4: a group of hundreds of buildings does not draw hundreds of rows; the Buildings tab has them all.
                    RectTransform more = SGModUIResources.AddRow(listRows, 56f);
                    _ = Text(more, Muted(host.Text.Get(TextKeys.PanelAndMore, hidden)), 40, 8, (int)RowWidth - 80, 40, 29);
                }
            }

            if (advice.HomeList.Count > 0 && expanded.Contains(HomesKey(advice)))
            {
                foreach (HomeLink link in advice.HomeList.Take(HomeRowLimit))
                {
                    HomeListRow(host, listRows, RowWidth, link.Home, link.Counter);
                }
                if (advice.HomeList.Count > HomeRowLimit)
                {
                    RectTransform more = SGModUIResources.AddRow(listRows, 56f);
                    _ = Text(more, Muted(host.Text.Get(TextKeys.PanelAndMore, advice.HomeList.Count - HomeRowLimit)), 40, 8, (int)RowWidth - 80, 40, 29);
                }
            }
        }

        private const int ExpandedRowLimit = 30;       // F4: rows of an opened group; the rest is "and N more"
        private const string BusCardPrefix = "transit|Bus|";
        private const float NewChipWidth = 110f;

        /// <summary>The building rows an opened card draws: the first <see cref="ExpandedRowLimit"/>, and the selected building when it is further down.</summary>
        private (List<BuildingReport> Shown, int Hidden) ExpandedRows(Advice advice)
        {
            List<BuildingReport> all = advice.Group.Buildings.Where(host.View.PassesBuilding).ToList();
            if (all.Count <= ExpandedRowLimit)
            {
                return (all, 0);
            }

            List<BuildingReport> shown = all.Take(ExpandedRowLimit).ToList();
            BuildingReport selected = all.Skip(ExpandedRowLimit).FirstOrDefault(b => b.Snapshot.LotIndex == host.SelectedLot);
            if (selected != null)
            {
                shown.Add(selected);
            }
            return (shown, all.Count - shown.Count);
        }

        /// <summary>The small "NEW" chip (ActiveButton, white text) of a new function. 110 wide, 36 high.</summary>
        internal static void NewChip(RectTransform parent, float x, float y, string label)
        {
            Image chip = Box(parent, x, y, NewChipWidth, 36f, Palette.ActiveButton);
            _ = Text((RectTransform)chip.transform, "<b>" + label + "</b>", 0, 0, (int)NewChipWidth, 36, 26, TMPro.TextAlignmentOptions.Center).color = Palette.InkOnActive;
        }

        /// <summary>A card with buildings to view. The bus shortage of a city without depots has none.</summary>
        private static bool HasBuildings(Advice advice)
        {
            return advice.Group != null && advice.Group.Buildings.Count > 0;
        }

        private bool IsPlanOpen(Advice advice)
        {
            return advice.Plan != null && host.ActivePlan != null && host.ActivePlan.Id == advice.Id;
        }

        // ---------- Buildings tab ----------

        /// <summary>
        /// Design 2.4: the service buildings of other mods, after the buildings. Name, workers and monthly cost, when the game gives them.
        /// No level, no advice, and they are not in the network sums.
        /// </summary>
        private void FillOtherMods(IReadOnlyList<OtherModBuilding> others, ProblemTexts texts)
        {
            if (others == null || others.Count == 0)
            {
                return;
            }

            const int limit = 40;   // A large city draws a page of rows, like the buildings
            RectTransform title = SGModUIResources.AddRow(listRows, 56);
            _ = Text(title, "<b>" + host.Text.Get(TextKeys.OtherModsTitle, others.Count) + "</b>", (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 46, 30);
            RectTransform note = SGModUIResources.AddRow(listRows, 56);
            _ = Text(note, Muted(host.Text.Get(TextKeys.OtherModsNote)), (int)BuildingsSide, 4, (int)RowWidth - (int)BuildingsSide - 40, 48, 26);
            foreach (OtherModBuilding b in others.Take(limit))
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 52);
                object monthly = b.MonthlyCost.HasValue ? new MoneyArg(b.MonthlyCost.Value) : (object)"\u2014";
                _ = Text(row, host.Text.Get(TextKeys.OtherModsRow, b.TypeName ?? host.Text.Get("cityadvisor.card.building"), b.Workers, monthly),
                    (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 44, 26);
            }
        }

        private void FillBuildings(IReadOnlyList<BuildingReport> buildings, ProblemTexts texts)
        {
            if (host.Filter.Contains(Category.Transport))
            {
                LineLegend();
            }

            // Two chip rows at the top of the list: sort, then status. The choice is saved.
            RectTransform controls = SGModUIResources.AddRow(listRows, 150f);
            RectTransform bar = (RectTransform)Box(controls, BuildingsSide, 0f, RowWidth - BuildingsSide, 150f, Color.clear).transform;
            // 1.7.1: the labels and chips start at the same left margin as the rows below, not against the edge of the panel.
            _ = Text(bar, host.Insight.SortLabel, 0, 14, 150, 44, 31);
            _ = Text(bar, host.Insight.FilterLabel, 0, 86, 150, 44, 31);
            for (int i = 0; i < 4; i++)
            {
                BuildingSort sort = (BuildingSort)i;
                _ = MakeButton(bar, host.Insight.SortName(sort), 176f + (i * 262f), 8f, 254f, 56f, 30,
                    () => { scrollToTop = true; host.SetSort(sort); }, host.Sort == sort);
                BuildingFilter status = (BuildingFilter)i;
                _ = MakeButton(bar, host.Insight.FilterName(status), 176f + (i * 262f), 80f, 254f, 56f, 30,
                    () => { scrollToTop = true; host.SetStatusFilter(status); }, host.StatusFilter == status);
            }

            // The view already applied category, sub-types and status: only the order is left.
            // A large city draws one page of rows; the selected building is always drawn.
            if (scrollToTop)
            {
                buildingLimit = BuildingPage;
            }
            List<BuildingReport> ordered = BuildingOrder.Apply(buildings, null, host.Sort, BuildingFilter.All).ToList();
            int selectedAt = ordered.FindIndex(b => b.Snapshot.LotIndex == host.SelectedLot);
            int limit = Math.Max(buildingLimit, selectedAt + 1);
            for (int i = 0; i < ordered.Count && i < limit; i++)
            {
                BuildingReport b = ordered[i];
                BuildingRow(b, 82f, true, texts);
                if (host.SelectedLot == b.Snapshot.LotIndex)
                {
                    VehicleList(b.Snapshot.LotIndex);
                }
            }
            int hidden = ordered.Count - Math.Min(limit, ordered.Count);
            if (hidden > 0)
            {
                RectTransform more = SGModUIResources.AddRow(listRows, 70f);
                _ = MakeButton(more, host.Text.Get(TextKeys.PanelShowMore, Math.Min(hidden, BuildingPage), hidden),
                    (RowWidth + BuildingsSide - 600f) / 2f, 6f, 600f, 56f, 30, () => { buildingLimit = limit + BuildingPage; Refresh(); }, false);
            }
        }

        /// <summary>
        /// SPEC v8.8, 6: under the selected building with vehicles, its active vehicles. The head row opens and closes
        /// the list ("View 8" / "Hide"); it is open by default. Each row: state, speed and line or destination. A click
        /// on a row moves the camera to the vehicle and opens its card.
        /// </summary>
        private void VehicleList(int lotIndex)
        {
            IReadOnlyList<FleetListRow> rows = host.VehicleList(lotIndex);
            if (rows == null)
            {
                return;
            }

            const float indent = 40f;
            string key = "fleetHidden:" + lotIndex;
            bool open = !expanded.Contains(key);
            string title = rows.Count > 0 ? host.Text.Get(TextKeys.FleetListTitle, rows.Count) : host.Text.Get(TextKeys.FleetListNone);
            string fleetRow = host.FleetRow(lotIndex);
            // The fleet summary gets its own line, so neither text shrinks to fit one row.
            float headHeight = fleetRow != null ? 92f : 54f;
            RectTransform head = SGModUIResources.AddRow(listRows, headHeight + 6f);
            RectTransform h = (RectTransform)Box(head, indent, 0f, RowWidth - indent, headHeight, Palette.RowBackground).transform;
            _ = Text(h, "<b>" + title + "</b>", 20, 6, (int)(RowWidth - indent - 230f), 42, 30);
            if (fleetRow != null)
            {
                _ = Text(h, Muted(fleetRow), 20, 50, (int)(RowWidth - indent - 40f), 36, 27);
            }
            if (rows.Count == 0)
            {
                return;
            }

            _ = MakeButton(h, open ? host.Text.Get(TextKeys.ActionHide) : host.Text.Get(TextKeys.ActionView, rows.Count),
                RowWidth - indent - 200f, 4f, 180f, 46f, 28, () =>
                {
                    if (!expanded.Remove(key))
                    {
                        _ = expanded.Add(key);
                    }

                    Refresh();
                }, open);
            if (!open)
            {
                return;
            }

            for (int i = 0; i < rows.Count && i < FleetList.MaxRows; i++)
            {
                FleetListRow v = rows[i];
                int agent = v.AgentIndex;
                RectTransform row = SGModUIResources.AddRow(listRows, 52f);
                RectTransform r = BarRow(row, indent, RowWidth - indent, 48f, Palette.Sheet, null, () => host.OpenVehicle(agent));
                _ = Box(r, 20f, 14f, 20f, 20f, ChipColour(v.Chip), null, UiSprites.Disc);
                _ = Text(r, v.State, 52, 4, 400, 40, 28);
                _ = Text(r, "<b>" + v.Speed + "</b>", 470, 4, 170, 40, 28);
                _ = Text(r, Muted(v.Info), 660, 4, (int)(RowWidth - indent - 680f), 40, 28);
            }
            if (rows.Count > FleetList.MaxRows)
            {
                RectTransform more = SGModUIResources.AddRow(listRows, 44f);
                _ = Text(more, Muted(host.Text.Get(TextKeys.FleetListMore, rows.Count - FleetList.MaxRows)), indent + 20f, 4, 600, 36, 27);
            }
        }

        /// <summary>The colour of a vehicle state, as the chip of the vehicle card.</summary>
        private static Color ChipColour(ChipKind kind)
        {
            switch (kind)
            {
                case ChipKind.OnRoad: return Palette.ChipOk;
                case ChipKind.Stopped: return Palette.ChipWarning;
                case ChipKind.AtStop: return Palette.InkBlue;
                case ChipKind.OnScene: return Palette.FireRed;   // 1.8.0
                default: return Palette.Track;
            }
        }

        /// <summary>
        /// The legend of the transit lines (Transport filter): one row per line with the game's numbers. A click moves the
        /// camera to the line and draws it thicker; a second click draws it normal again.
        /// </summary>
        private void LineLegend()
        {
            IReadOnlyList<TransitLine> lines = host.TransitLines;
            if (lines == null || lines.Count == 0)
            {
                return;
            }

            // Header: the title and the (?) at the left, the commute shares of the pulse, and "Show all lines" while one line is chosen.
            bool anyChosen = lines.Any(l => l.Id == host.HighlightLine);
            RectTransform head = SGModUIResources.AddRow(listRows, 52f);
            TMPro.TextMeshProUGUI title = Text(head, "<b>" + host.Text.Get(TextKeys.LegendTitle, lines.Count) + "</b>", 10, 8, 520, 44, 31);
            float helpX = 10f + Mathf.Min(title.GetPreferredValues(title.text, 10000f, 0f).x, 520f) + 14f;
            Help(head, "legend", TextKeys.HelpLegend, helpX, 10f, helpX, HelpSize);
            CityAdvisor.src.Core.City.PulseSnapshot pulse = host.Report?.Overview?.Pulse;
            float commuteLeft = helpX + HelpSize + 24f;
            float commuteRight = anyChosen ? RowWidth - 320f : RowWidth - 10f;
            // 1.6.0 §1.9.3: the commute shares are 0 % while the game warms up: the line is left out.
            if (pulse != null && pulse.CarShare.HasValue && pulse.BusShare.HasValue && pulse.WalkShare.HasValue && commuteRight - commuteLeft > 300f
                && host.Report?.Overview?.WarmingUp != true)
            {
                _ = Text(head, Muted(host.Text.Get(TextKeys.LegendCommute, Rounding.Whole(pulse.CarShare.Value),
                    Rounding.Whole(pulse.BusShare.Value), Rounding.Whole(pulse.WalkShare.Value))), (int)commuteLeft, 12, (int)(commuteRight - commuteLeft), 40, 27);
            }
            if (anyChosen)
            {
                int chosenId = host.HighlightLine;
                _ = MakeButton(head, host.Text.Get(TextKeys.LegendShowAll), RowWidth - 310f, 4f, 300f, 44f, 27, () => host.FocusLine(chosenId), false);
            }

            foreach (TransitLine line in lines)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 70f);
                bool chosen = host.HighlightLine == line.Id;
                int id = line.Id;
                Color colour = new(line.R, line.G, line.B, 1f);
                RectTransform r = BarRow(row, 0f, RowWidth, 64f, chosen ? Palette.SelectedRow : Palette.RowBackground, chosen ? colour : null, () => host.FocusLine(id));
                if (chosen)
                {
                    _ = Box(r, RowWidth - 44f, 18f, 28f, 28f, Palette.ActiveButton, null, UiSprites.Check);
                }
                _ = Box(r, 14f, 16f, 32f, 32f, Palette.InkOnActive, null, UiSprites.Disc);
                _ = Box(r, 18f, 20f, 24f, 24f, colour, null, UiSprites.Disc);
                _ = Text(r, "<b>" + host.Text.Get(TextKeys.LegendLine, line.Number) + "</b>", 58, 10, 190, 44, 31);
                TransitLineStats st = line.Stats;
                // 1.6.0 §1.9.3: while the game warms up, the riders and the cost per rider are "…"; buses, stops and km are real.
                bool warmingUp = host.Report?.Overview?.WarmingUp == true;
                string numbers = st == null
                    ? Muted(host.Text.Get(TextKeys.LegendNoStats))
                    : host.Text.Get(TextKeys.LegendNumbers, warmingUp ? "…" : st.Users, st.Assigned, st.Optimal, st.Stops,
                        (st.LengthMeters / 1000f).ToString("0.0", host.Text.Culture), warmingUp ? "…" : host.Money(st.CostPerCommuter));
                if (st != null && st.MissingBuses > 0)
                {
                    numbers = Amber(numbers);
                }
                _ = Text(r, numbers, 250, 12, (int)RowWidth - (chosen ? 310 : 270), 42, 28);
                SGModUIResources.SetTooltip(r.parent, host.Text.Get(TextKeys.LegendRowTooltip));
            }
        }

        /// <summary>One building: name, usage bar, value and status. Click selects it.</summary>
        private void BuildingRow(BuildingReport b, float height, bool full, ProblemTexts texts)
        {
            RectTransform row = SGModUIResources.AddRow(listRows, height);
            bool selected = host.SelectedLot == b.Snapshot.LotIndex;
            if (selected)
            {
                selectedRow = row;
            }
            // The Buildings tab (full) keeps a left margin; the problem sub-rows keep the full width.
            float left = full ? BuildingsSide : 0f;
            RectTransform r = BarRow(row, left, RowWidth - left, height - 6f, selected ? Palette.SelectedRow : Palette.RowBackground, null,
                () => host.Select(b.Snapshot.LotIndex, false));
            // An open depot takes the level of the city's bus fleet, not its own usage (7 of 7 buses out is fine).
            Color statusColor = Palette.UsageBar(b.Snapshot.IsFleet && b.IsOpen
                ? FleetColour.LevelOf(b.Snapshot, host.Report.FleetLevel)
                : b.IsOpen ? b.Level : UsageLevel.Closed);
            float middle = (height - 6f) / 2f;
            // The game's category icon first; the building's own picture only when the category has none.
            Sprite category = host.IconFor(b.Category, b.Snapshot.Kind);
            if (category != null)
            {
                _ = Box(r, 10f, middle - 19f, 38f, 38f, Palette.IconTint(b.Category, b.Snapshot.Kind), null, category);
            }
            else
            {
                Sprite picture = host.BuildingIcon(b.Snapshot.NativeType);
                if (picture != null)
                {
                    _ = Box(r, 10f, middle - 19f, 38f, 38f, Color.white, null, picture);
                }
                else
                {
                    _ = Box(r, 14f, middle - 14f, 28f, 28f, Palette.ForBuilding(b.Category, b.Snapshot.Kind), null, UiSprites.Disc);
                }
            }
            // Columns: name | usage bar | % | status | Go. Long texts are cut with an ellipsis, never mid-word.
            _ = Text(r, texts.BuildingName(b), 56, middle - 23f, 430, 46, 33);
            _ = Box(r, 500f, middle - 6f, 240f, 12f, Palette.Track);
            _ = Box(r, 500f, middle - 6f, 240f * Mathf.Clamp01(b.Usage), 12f, statusColor);
            string chip = b.IsOpen ? texts.Chip(b) + " " + host.Insight.Arrow(b.Snapshot.Trend) : texts.Chip(b);
            _ = Text(r, chip.TrimEnd(), 760, middle - 23f, 110, 46, 33);
            if (full)
            {
                _ = Text(r, Tag(b, texts), 880, middle - 20f, 200, 40, 29);
            }

            // "Go" flies the camera there, in both the building list and the problem sub-rows.
            _ = MakeButton(r, host.Text.Get(TextKeys.ActionGo), RowWidth - left - 130f, middle - 26f, 110f, 52f, 31,
                () => host.Select(b.Snapshot.LotIndex, true), false);
        }

        // ---------- Detail box ----------

        /// <summary>
        /// SPEC v8.5, 2: the chosen problem card in the bottom box: its title, its cause and its fix (each cut to fit above the
        /// buttons), and its buttons (places, plan, "Go" for one building) in one row at the right.
        /// </summary>
        private const int DetailTextSize = 28;

        private void ProblemDetail(RectTransform box, Advice advice)
        {
            List<CardAction> actions = Actions(advice, false);
            if (advice.Group != null && advice.Group.Buildings.Count == 1)
            {
                int lot = advice.Group.Buildings[0].Snapshot.LotIndex;
                actions.Add(new CardAction(host.Text.Get(TextKeys.ActionGo), () => host.Select(lot, true), false));
            }

            float width = Width - 60f;
            _ = Box(box, 0f, 0f, 8f, detailHeight, Palette.ForSeverity(advice.Severity));
            _ = Text(box, "<b>" + host.AdviceTexts.Title(advice) + "</b>", 30, 10, (int)width, 54, 37);

            // U-01 (1.3.0 audit): cause, "If you do nothing" and fix share the room above the buttons (DetailLayout).
            // The fix keeps two lines first; the consequence goes before the fix is cut. The list card shows every line in full.
            float bottom = actions.Count > 0 ? detailHeight - ActionHeight - 20f : detailHeight - 12f;
            float top = 68f;
            const float textGap = 6f;
            string cause = host.AdviceTexts.Cause(advice) ?? string.Empty;
            string fix = Green("<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b>") + " " + FixOf(advice);
            string consequence = host.AdviceTexts.Consequence(advice);
            string consequenceLine = consequence.Length > 0 ? Amber("<b>" + host.Text.Get(TextKeys.DetailConsequence) + "</b>") + " " + consequence : string.Empty;
            float line = Measure("Ag", width, DetailTextSize);
            (float causeHeight, float consequenceHeight, float fixHeight) = DetailLayout.Split(bottom - top, line, textGap,
                cause.Length > 0 ? Measure(cause, width, DetailTextSize) : 0f,
                consequence.Length > 0 ? Measure(consequenceLine, width, DetailTextSize) : 0f,
                Measure(fix, width, DetailTextSize));
            if (causeHeight > 0f)
            {
                DetailText(box, cause, top, causeHeight);
                top += causeHeight + textGap;
            }
            if (consequenceHeight > 0f)
            {
                DetailText(box, consequenceLine, top, consequenceHeight);
                top += consequenceHeight + textGap;
            }
            DetailText(box, fix, top, fixHeight);

            // One row at the right, at the foot of the box.
            const float buttonWidth = 250f, gap = 12f;
            float x = Width - 30f - (actions.Count * buttonWidth) - (Mathf.Max(0, actions.Count - 1) * gap);
            for (int i = 0; i < actions.Count; i++)
            {
                CardAction a = actions[i];
                Image button = MakeButton(box, a.Label, x + (i * (buttonWidth + gap)), detailHeight - ActionHeight - 14f, buttonWidth, ActionHeight, 30,
                    a.OnClick, a.Active);
                if (!string.IsNullOrEmpty(a.Tooltip))
                {
                    SGModUIResources.SetTooltip(button, a.Tooltip);
                }
            }
        }

        /// <summary>A text of the problem detail: it wraps at the box width, keeps its size, and ends with "…" when its height is cut.</summary>
        private void DetailText(RectTransform box, string s, float y, float height)
        {
            TMPro.TextMeshProUGUI label = Text(box, s, 30f, Mathf.Floor(y), (int)(Width - 60f), Mathf.CeilToInt(height), DetailTextSize, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = Scaled(DetailTextSize);
        }

        private void FillDetail(CityReport report, ProblemTexts texts)
        {
            if (cityMode)
            {
                return;
            }

            RectTransform box = (RectTransform)Box(detail, 0f, 0f, Width, detailHeight, Palette.RowBackground).transform;
            BuildingReport b = Find(report, host.SelectedLot);
            Advice problem = host.SelectedProblem != null ? host.Advice.FirstOrDefault(a => a.Id == host.SelectedProblem) : null;
            if (b == null && problem != null)
            {
                ProblemDetail(box, problem);
                return;
            }
            if (b == null)
            {
                _ = Text(box, Muted(host.Text.Get(TextKeys.DetailEmpty)), 30, 8, (int)Width - 60, 40, 29);
                return;
            }

            // Four lines, 250 high: name, status and "Go" (y 10); the numbers (y 70); one muted line (y 150); the fix (y 188).
            BuildingSnapshot s = b.Snapshot;
            bool fire = ServiceKinds.IsFire(s);   // 1.7.1: its users are buildings
            Detail1Header(box, b, texts);

            if (s.IsFleet)
            {
                // A depot has buses, not users and not workers (the game shows "-" for its staff).
                _ = Metric(box, 30f, 280, 70f, host.Text.Get(TextKeys.DetailBuses),
                    host.Text.Get(TextKeys.ValueBusesInUse, s.FleetInUse, s.FleetSize), compact: true);
                DepotNeed(box, report, s);
            }
            else
            {
                string usersValue = s.Category.IsUtility()
                    ? host.Text.Get(TextKeys.DetailNetwork, Rounding.Whole(b.Usage * 100f))
                    : host.Text.Get(TextKeys.ValueRatio, Rounding.Whole(s.ShownUsers), Rounding.Whole(s.ShownCapacity), Rounding.Whole(b.Usage * 100f));
                // The game's own words for the users of a school and of a hospital (its inspector).
                string usersKey = s.Category == Category.Education ? TextKeys.DetailStudents
                    : s.Category == Category.Health ? TextKeys.DetailResidentsServed
                    : FireKeys.Of(TextKeys.DetailUsers, fire);
                TMPro.TextMeshProUGUI usersLabel = Metric(box, 30f, 300, 70f, host.Text.Get(usersKey), usersValue, compact: true);
                if (!s.Category.IsUtility() && b.Usage >= 1f)
                {
                    // Above 100 %: the game serves everyone, with less quality. The (?) says so.
                    float w = Mathf.Min(usersLabel.preferredWidth, 250f);
                    Help(box, "overfull", TextKeys.HelpOverFull, 30f + w + 10f, 70f, 30f, w + 10f + HelpSize);
                }
                else if (fire)
                {
                    // 1.8.0: a fire station's area is the other mod's travel-time area: the (?) says why the maps can differ.
                    float w = Mathf.Min(usersLabel.preferredWidth, 250f);
                    Help(box, "fireArea", TextKeys.DetailAreaFireNote, 30f + w + 10f, 70f, 30f, w + 10f + HelpSize);
                }
                string workers = s.Jobs > 0f
                    ? host.Text.Get(TextKeys.ValueWorkers, Rounding.Whole(s.Workers), Rounding.Whole(s.Jobs))
                    : "—";
                int vacancies = Rounding.Whole(ViewTotals.VacanciesOf(b));
                TMPro.TextMeshProUGUI workersLabel = Metric(box, 340f, 236, 70f, vacancies > 0
                    ? host.Text.Get(TextKeys.DetailWorkersVacant, vacancies)
                    : host.Text.Get(TextKeys.DetailWorkers), workers, compact: true);
                float labelWidth = Mathf.Min(workersLabel.preferredWidth, 236f);
                Help(box, "detail", TextKeys.PanelStaffTooltip, 340f + labelWidth + 10f, 70f, 340f, labelWidth + 10f + HelpSize);
            }
            bool utility = s.Category.IsUtility();
            string cost = s.MonthlyCost > 0f
                ? host.Insight.Cost(host.Money(s.MonthlyCost), utility || s.Users <= 0f ? "—" : host.Money(CostInsight.PerUser(s)), fire)
                : "—";
            float costX = s.IsFleet ? 340f : 640f;
            _ = Metric(box, costX, s.IsFleet ? 280 : 380, 70f, host.Text.Get(TextKeys.CostLabel), cost, compact: true);
            float trendX = s.IsFleet ? 640f : 1040f;
            _ = Metric(box, trendX, s.IsFleet ? 200 : 180, 70f, host.Text.Get(TextKeys.TrendLabel), host.Insight.Trend(s.Trend), compact: true);

            // Line 3: the service area (up to two lines); the "expensive" note closes it. The vehicles are in the list below.
            string line = ServiceArea(b);
            // The budget of the building (inspector) and the city funding of its group, for every building that has them.
            if (!s.IsFleet && !utility && s.IsBuilt)
            {
                string budgetLine = host.Text.Get(TextKeys.DetailBudget, Rounding.Whole(s.BuildingBudget), Rounding.Whole(s.FundingPercent));
                line = line.Length > 0 ? budgetLine + " · " + line : budgetLine;
            }
            float tenPoints = CostInsight.TenPointSaving(s);
            string note = CostInsight.IsExpensiveForUse(b, CostInsight.MedianCostFor(report.Buildings, b))
                ? Amber(tenPoints > 0f ? host.Insight.Expensive(host.Money(tenPoints), host.Money(s.MonthlyCost)) : host.Insight.Expensive())
                : null;
            if (line.Length > 0 || note != null)
            {
                string text = (line.Length > 0 ? Muted(line) : string.Empty) + (line.Length > 0 && note != null ? Muted(" · ") : string.Empty) + (note ?? string.Empty);
                TMPro.TextMeshProUGUI areaLabel = Text(box, text, 30, 146, (int)Width - 60, 66, 27, wrap: true);
                areaLabel.enableAutoSizing = false;
                areaLabel.fontSize = Scaled(27);
                areaLabel.overflowMode = TMPro.TextOverflowModes.Ellipsis;
                areaLabel.maxVisibleLines = 2;
                if (!s.Category.IsUtility() && host.CatchmentOf(b) != null)
                {
                    // Information only: the game adds a distance cost beyond 400 m, but the lot keeps its service.
                    Image hover = Box(box, 30f, 146f, Width - 60f, 66f, Color.clear);
                    hover.raycastTarget = true;
                    string tip = host.Text.Get(TextKeys.DetailBeyondTooltip);
                    if (fire)
                    {
                        tip += "\n" + host.Text.Get(TextKeys.DetailAreaFireNote);   // 1.8.0
                    }
                    SGModUIResources.SetTooltip(hover, tip);
                }
            }

            // Line 4: the fix, only when there is one. The cause is in the status and in the numbers above.
            string fix = texts.Fix(b.Diagnosis);
            Advice shared = NetworkProblemOf(b) ?? FleetProblemOf(b);
            if (shared != null)
            {
                fix = host.AdviceTexts.Fix(shared);
            }
            if (fix.Length > 0)
            {
                _ = Text(box, Green("<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b>") + " " + fix, 30, 214, (int)Width - 60, 60, 28, wrap: true);
            }
        }

        /// <summary>
        /// Line 1 of the building detail: the name, the status chip (a green "OK" when it has no problem), the level, and "Go".
        /// </summary>
        private void Detail1Header(RectTransform box, BuildingReport b, ProblemTexts texts)
        {
            BuildingSnapshot s = b.Snapshot;
            const float goWidth = 200f;
            float goLeft = Width - 30f - goWidth;
            TMPro.TextMeshProUGUI name = Text(box, "<b>" + texts.BuildingName(b) + "</b>", 30, 10, 640, 54, 37);
            float x = 30f + Mathf.Min(name.preferredWidth, 640f) + 18f;

            // The chip: the shared network or fleet card when the building has none of its own; "OK" without a problem.
            Advice shared = NetworkProblemOf(b) ?? FleetProblemOf(b);
            Severity severity = shared != null ? shared.Severity : ShownSeverity(b);
            string word = shared != null ? host.AdviceTexts.Title(shared)
                : b.Diagnosis.Severity == Severity.Ok ? host.Text.Get(TextKeys.CardOk)
                : texts.Status(b.Diagnosis);
            Color chipColour = severity == Severity.Info ? Palette.InkBlue : Palette.ChipOf(severity);
            Image chip = Box(box, x, 14f, 100f, 44f, chipColour);
            TMPro.TextMeshProUGUI chipText = Text((RectTransform)chip.transform, "<b>" + word + "</b>", 0, 0, 100, 44, 28, TMPro.TextAlignmentOptions.Center);
            float chipRoom = goLeft - 16f - x;
            float chipWidth = Mathf.Clamp(chipText.preferredWidth + 36f, 100f, Mathf.Max(100f, chipRoom));
            chip.rectTransform.sizeDelta = new Vector2(chipWidth, 44f);
            chipText.rectTransform.sizeDelta = new Vector2(chipWidth, 44f);
            chipText.color = severity == Severity.Info ? Palette.InkOn(chipColour) : Palette.ChipInkOf(severity);
            x += chipWidth + 16f;

            if (s.MaxLevel > 1 && s.Level > 0 && goLeft - 16f - x > 140f)
            {
                _ = Text(box, Muted(host.Text.Get(TextKeys.DetailLevel, s.Level, s.MaxLevel)), x, 16, (int)(goLeft - 16f - x), 40, 29);
            }
            _ = MakeButton(box, host.Text.Get(TextKeys.ActionGo), goLeft, 8f, goWidth, 52f, 31, () => host.Select(s.LotIndex, true), true);
        }

        /// <summary>
        /// A depot's need in the row of its numbers: the buses the city is short of when more than zero, else its free
        /// buses (or, with none, the free buses of the other depots). The game gives the need of the lines for the
        /// whole city, and takes buses from any depot: a full depot is not a problem while others have free buses.
        /// </summary>
        private void DepotNeed(RectTransform box, CityReport report, BuildingSnapshot s)
        {
            CategorySummary transport = report.Categories.FirstOrDefault(c => c.Category == Category.Transport);
            if (!s.IsOpen || transport == null)
            {
                return;
            }

            int free = DepotDemand.Free(s.FleetSize, s.FleetInUse);
            int cityFree = DepotDemand.Free(transport.FleetSize, transport.FleetInUse);
            int missing = DepotDemand.CityMissing(transport.FleetNeeded, transport.FleetSize);
            if (missing > 0)
            {
                _ = Metric(box, 860f, 400, 70f, host.Text.Get(TextKeys.DetailBusesMissing),
                    Colored("<b>" + missing.ToString(host.Text.Culture) + "</b>", Palette.InkRed), compact: true);
            }
            else if (free > 0)
            {
                _ = Metric(box, 860f, 400, 70f, host.Text.Get(TextKeys.DetailBusesFree), free.ToString(host.Text.Culture), compact: true);
            }
            else
            {
                _ = Metric(box, 860f, 420, 70f, host.Text.Get(TextKeys.DetailBusesCity),
                    host.Text.Get(TextKeys.DetailBusesCityFree, cityFree), compact: true);
            }
        }

        /// <summary>One place of the panel with an explanation.</summary>
        private readonly struct HelpArea
        {
            public HelpArea(string id, string key, RectTransform rect, string body = null, Section section = Section.Top)
            {
                Id = id;
                Key = key;
                Section = section;
                Rect = rect;
                Body = body;
            }

            public string Id { get; }
            public string Key { get; }

            /// <summary>The section of the panel that drew the sign: it goes when that section is rebuilt.</summary>
            public Section Section { get; }

            /// <summary>A text built when the sign was drawn; when set it replaces the text of the key.</summary>
            public string Body { get; }
            public RectTransform Rect { get; }
        }

        /// <summary>
        /// A small grey (?) with an explanation. The mouse area also covers the number next to it.
        /// The game's tooltip is not used: it closes each time the panel is drawn again.
        /// </summary>
        private void Help(RectTransform parent, string id, string key, float x, float y, float areaX, float areaWidth, string body = null)
        {
            Image ring = Box(parent, x, y, HelpSize, HelpSize, Palette.InkMuted, null, UiSprites.Ring);
            _ = Text(ring.transform, Muted("<b>?</b>"), 0, 0, (int)HelpSize, (int)HelpSize, 26, TMPro.TextAlignmentOptions.Center);
            Image area = Box(parent, areaX - 8f, y - 6f, areaWidth + 16f, HelpSize + 12f, Color.clear);
            area.raycastTarget = true;   // The click does not go through to the map
            helpAreas.Add(new HelpArea(id, key, (RectTransform)area.transform, body, building));
        }

        /// <summary>The panel's rectangle in screen pixels. Null when it is not on screen.</summary>
        public Rect? ScreenRect()
        {
            RectTransform rect = WindowRect;
            if (!IsVisible || rect == null || !rect.gameObject.activeInHierarchy)
            {
                return null;
            }

            Canvas root = rect.GetComponentInParent<Canvas>()?.rootCanvas;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corner);
                minX = Mathf.Min(minX, p.x);
                minY = Mathf.Min(minY, p.y);
                maxX = Mathf.Max(maxX, p.x);
                maxY = Mathf.Max(maxY, p.y);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>True when the panel is on screen and the point (screen pixels) is inside it.</summary>
        public bool ContainsScreenPoint(Vector2 point)
        {
            RectTransform rect = WindowRect;
            if (!IsVisible || rect == null || !rect.gameObject.activeInHierarchy)
            {
                return false;
            }

            Canvas root = rect.GetComponentInParent<Canvas>()?.rootCanvas;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(rect, point, cam);
        }

        /// <summary>Opens and closes the help card. Runs each frame and does not depend on when the panel is drawn.</summary>
        public void Tick()
        {
            if (!IsVisible || content == null)
            {
                help.Close();
                ShowHelp(null);
                return;
            }

            Canvas root = content.GetComponentInParent<Canvas>()?.rootCanvas;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            Vector2 mouse = Input.mousePosition;
            string over = null;
            foreach (HelpArea area in helpAreas)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(area.Rect, mouse, cam))
                {
                    over = area.Id;
                }
            }
            bool overCard = helpCard != null && RectTransformUtility.RectangleContainsScreenPoint(helpCard, mouse, cam);
            help.Update(over, overCard, Input.GetMouseButtonDown(0), Time.unscaledTime);
            if (help.Open != null && !helpAreas.Any(a => a.Id == help.Open))
            {
                help.Close();   // Its building is not selected any more
            }
            ShowHelp(help.Open);
        }

        private void ShowHelp(string id)
        {
            if (id == shownHelp)
            {
                return;
            }

            shownHelp = id;
            if (helpCard != null)
            {
                UnityEngine.Object.Destroy(helpCard.gameObject);
                helpCard = null;
            }
            if (id == null)
            {
                return;
            }

            HelpArea area = helpAreas.First(a => a.Id == id);
            Image border = Box(content, 0f, 0f, HelpWidth, 100f, Palette.ActiveButton);
            border.raycastTarget = true;
            helpCard = (RectTransform)border.transform;
            Image sheet = Box(helpCard, 3f, 3f, HelpWidth - 6f, 94f, Palette.RowBackground);

            string body = area.Body ?? host.Text.Get(area.Key);
            const float textWidth = HelpWidth - 56f;
            TMPro.TextMeshProUGUI label = Text(helpCard, body, 28, 20, (int)textWidth, 100, 29, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = Scaled(29);
            label.paragraphSpacing = 12f;
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
            float textHeight = label.GetPreferredValues(body, textWidth, 0f).y;
            float height = textHeight + 44f;
            label.rectTransform.sizeDelta = new Vector2(textWidth, textHeight);
            helpCard.sizeDelta = new Vector2(HelpWidth, height);
            sheet.rectTransform.sizeDelta = new Vector2(HelpWidth - 6f, height - 6f);

            // Below the sign and touching it, so the mouse can go from one to the other. Above it when there is no space.
            Vector3[] corners = new Vector3[4];
            area.Rect.GetWorldCorners(corners);
            Vector3 bottomLeft = content.InverseTransformPoint(corners[0]);
            Vector3 topLeft = content.InverseTransformPoint(corners[1]);
            float x = Mathf.Clamp(bottomLeft.x - content.rect.xMin, 0f, Width - HelpWidth);
            float below = content.rect.yMax - bottomLeft.y;
            float above = content.rect.yMax - topLeft.y - height;
            helpCard.anchoredPosition = new Vector2(x, -(below + height <= Height ? below : Mathf.Max(0f, above)));
            helpCard.SetAsLastSibling();
        }

        private static BuildingReport Find(CityReport report, int lotIndex)
        {
            if (lotIndex < 0)
            {
                return null;
            }

            foreach (BuildingReport b in report.Buildings)
            {
                if (b.Snapshot.LotIndex == lotIndex)
                {
                    return b;
                }
            }
            return null;
        }

        /// <summary>A small label with its value below. Returns the label. Compact: the smaller sizes of the building detail.</summary>
        private TMPro.TextMeshProUGUI Metric(RectTransform parent, float x, int width, float y, string label, string value, bool compact = false)
        {
            _ = Text(parent, "<b>" + value + "</b>", x, y + (compact ? 32f : 38f), width, compact ? 44 : 48, compact ? 30 : 35);
            return Text(parent, Muted(label), x, y, width, compact ? 34 : 38, compact ? 26 : 28);
        }

        /// <summary>
        /// The service area of the building in one line: lots served, average and farthest distance, lots beyond 400 m.
        /// Utilities get "city-wide network". Empty for buildings without a service area.
        /// </summary>
        private string ServiceArea(BuildingReport b)
        {
            if (b.Snapshot.Category.IsUtility())
            {
                return host.Text.Get(TextKeys.DetailCityWide);
            }

            Catchment area = host.CatchmentOf(b);
            if (area == null)
            {
                return string.Empty;
            }

            string served = area.Count.ToString(host.Text.Culture);
            if (area.Count > CoverageOverlay.MaxCatchmentLines)
            {
                served += " " + host.Text.Get(TextKeys.DetailMoreLots, area.Count - CoverageOverlay.MaxCatchmentLines);
            }
            return host.Text.Get(TextKeys.DetailArea, served, Rounding.Whole(area.AverageMeters), Rounding.Whole(area.FarthestMeters), area.BeyondCount);
        }

        // ---------- Category cards ----------

        private void Card(CategorySummary c, float x, float y, IReadOnlyCollection<Category> filter, ProblemTexts texts)
        {
            bool active = filter.Contains(c.Category);
            // Neutral card: the colour of the category is only in the strip at the top (inside the border) and in the icon.
            // Chosen: a thick dark border and a check mark, so several chosen cards are easy to see.
            float border = active ? 4f : BorderWidth;
            Image bg = BorderedBox(top, x, y, CardWidth, CardHeight, Palette.CardTint(c.Category, active), active ? Palette.ActiveButton : Palette.Border,
                () => { scrollToTop = true; host.ToggleFilter(c.Category); }, border);
            RectTransform r = NewContainer((RectTransform)bg.transform, -border, -border, CardWidth, CardHeight);   // The content keeps the card's own coordinates
            // The strip follows the round corners: a taller rounded box, covered from the eighth unit on.
            _ = RoundedBox(r, border, border, CardWidth - (2f * border), 24f, Palette.ForCategory(c.Category), CornerRadius - border);
            _ = Box(r, border, border + 8f, CardWidth - (2f * border), 16f, Palette.CardTint(c.Category, active));
            Sprite icon = host.IconFor(c.Category);
            if (icon != null)
            {
                _ = Box(r, 18f, 12f, 40f, 40f, Palette.IconTint(c.Category), null, icon);
            }

            // Line 1: name (y 10). Line 2: count and cost (y 50). Line 3: usage and a status chip (y 96, under a clear gap).
            // Line 4: time to full (y 130). The bar is at y 166. Each card is 176 high.
            _ = Text(r, texts.CategoryName(c.Category), 70, 10, active ? 180 : 230, 40, 34);
            if (active)
            {
                Image mark = Box(r, CardWidth - 50f, 14f, 38f, 38f, Palette.ActiveButton, null, UiSprites.Disc);
                _ = Box((RectTransform)mark.transform, 7f, 7f, 24f, 24f, Palette.InkOnActive, null, UiSprites.Check);
            }
            if (c.Category == Category.Nature)
            {
                NatureCard(r, host.Report.Nature);
                return;
            }

            _ = Text(r, "<b>" + c.Count.ToString(host.Text.Culture) + "</b>", 18, 50, 120, 50, 46);
            if (c.Cost > 0f)
            {
                // At the right edge of the card, so the amounts of all the cards line up.
                _ = Text(r, CardMuted(host.Money(c.Cost)), CardWidth - 18f - 170f, 50, 170, 36, 30, TMPro.TextAlignmentOptions.TopRight);
            }

            if (c.Count == 0)
            {
                _ = Text(r, CardMuted(host.Text.Get(TextKeys.CardNone)), 18, 96, 275, 34, 28);
            }
            else
            {
                int percent = Rounding.Whole(c.Usage * 100f);
                // 1.6.0 §1.9.3: a utility shows "…" and no status chip while the game warms up (its network share is not real yet).
                bool reading = c.Category.IsUtility() && host.Report?.Overview?.WarmingUp == true;
                if (c.FireCount > 0)
                {
                    FireShares(r, c);   // 1.7.1: the police and the fire stations, each with its own share
                }
                else
                {
                    _ = Text(r, reading ? "<b>…</b>" : "<b>" + host.Text.Get(c.Category.IsUtility() ? TextKeys.CardNetwork : TextKeys.CardUsage, percent) + "</b>",
                        18, 96, 180, 34, 28);
                }

                if (!reading)
                {
                // Status chip (SPEC v8.3): the worst level and its count. Red critical, amber warning, blue watch, green "OK".
                // 1.4.2 T1: the count is the cards of the Problems list, so the chips add up to the "Services" badge.
                (Severity level, int chipCount) = ProblemCounts.Chip(host.Advice, c.Category);
                string chipText = level == Severity.Ok ? host.Text.Get(TextKeys.CardOk) : chipCount.ToString(host.Text.Culture);
                Image badge = Box(r, 200f, 96f, 92f, 32f, Palette.ChipOf(level));
                TMPro.TextMeshProUGUI badgeText = Text((RectTransform)badge.transform, "<b>" + chipText + "</b>", 0, 0, 92, 32, 26,
                    TMPro.TextAlignmentOptions.Center);
                badgeText.color = Palette.ChipInkOf(level);
                }

                // Transport: only the buses in use here. The need of the lines is on its own line below the cards.
                // Health: the homes at risk first. Any card: the game's own alerts when it has some.
                string filling = c.Category == Category.Transport
                    ? host.Text.Get(TextKeys.CardBuses, c.FleetInUse, c.FleetSize)
                    : c.HomesAtRisk > 0 ? host.Text.Get(HealthKeys.Counted(TextKeys.CardHomesAtRisk, c.HomesAtRisk), c.HomesAtRisk)
                    : c.AtRisk > 0 ? host.Text.Get(HealthKeys.Counted(TextKeys.CardAtRisk, c.AtRisk), c.AtRisk)
                    : c.GameAlerts > 0 ? host.Text.Get(TextKeys.CardGameAlerts, c.GameAlerts)
                    : c.Category.IsUtility() ? string.Empty : host.Insight.Filling(c);
                if (filling.Length > 0)
                {
                    _ = Text(r, CardMuted(filling), 18, 130, 275, 36, 28);
                    if (c.Category == Category.Security && c.HomesAtRisk == 0 && c.AtRisk > 0)
                    {
                        // What makes crime, and what lowers it (the cards of the areas keep to the steps).
                        Help(r, "crime.help", TextKeys.HelpCrime, CardWidth - 18f - HelpSize, 131f, CardWidth - 18f - HelpSize, HelpSize);
                    }
                }
            }
            if (c.FireCount > 0)
            {
                return;   // 1.7.1: FireShares drew the bars
            }
            _ = Box(r, 18f, 166f, 275f, 6f, Palette.Track);
            if (c.Count > 0 && !(c.Category.IsUtility() && host.Report?.Overview?.WarmingUp == true))   // 1.6.0 §1.9.3: no bar while a utility reads
            {
                _ = Box(r, 18f, 166f, 275f * Mathf.Clamp01(c.Usage), 6f, Palette.UsageBar(UsageScale.LevelOf(c.Usage, true, c.Category)));
            }
        }

        /// <summary>
        /// 1.7.1: the Security card of a city with fire stations. Line 3: the shield with the share of the police (and prisons), then the
        /// flame with the share of the fire stations. The bar at the foot is cut in two in the same order. Only fire stations: the flame alone.
        /// </summary>
        private void FireShares(RectTransform r, CategorySummary c)
        {
            bool both = c.Count > c.FireCount;
            float barWidth = both ? 132f : 275f;
            float x = 18f;
            if (both)
            {
                Share(ServiceKind.Police, c.Usage, 18f);
                x = 108f;
            }
            Share(ServiceKind.Fire, c.FireUsage, both ? 161f : 18f);

            void Share(ServiceKind kind, float usage, float barX)
            {
                Sprite icon = host.IconFor(c.Category, kind);
                if (icon != null)
                {
                    _ = Box(r, x, 103f, 20f, 20f, Palette.IconTint(c.Category, kind), null, icon);
                }
                _ = Text(r, "<b>" + Rounding.Whole(usage * 100f) + "%</b>", x + 22f, 97, both ? 68 : 150, 34, 26);   // "167%" fits before the chip at 200
                _ = Box(r, barX, 166f, barWidth, 6f, Palette.Track);
                _ = Box(r, barX, 166f, barWidth * Mathf.Clamp01(usage), 6f, Palette.UsageBar(UsageScale.LevelOf(usage, true, c.Category)));
            }
        }

        /// <summary>
        /// The Nature card: no buildings of its own (the game's nature is a map of the environment; park lots, when a mod adds them,
        /// get one line). The resident-weighted nature near the homes (0 to 100),
        /// the share of residents below 50, and a bar: green from 50, gold from 35, red below.
        /// </summary>
        private void NatureCard(RectTransform r, NatureSummary nature)
        {
            _ = Box(r, 18f, 166f, 275f, 6f, Palette.Track);
            IReadOnlyList<ParkSnapshot> parks = host.Report?.Parks;
            if (parks != null && parks.Count > 0)
            {
                // Park lots (ServiceType.Park): their number and the monthly cost of the budget line Parks.
                _ = Text(r, CardMuted(host.Text.Get(TextKeys.CardParks, parks.Count, host.Money(parks.Sum(p => p.MonthlyCost)))), 18, 130, 275, 36, 28);
            }
            if (nature == null || !nature.HasHomes)
            {
                _ = Text(r, CardMuted(host.Text.Get(TextKeys.CardNone)), 18, 96, 275, 34, 28);
                return;
            }

            if (host.Report?.Overview?.Settling == true)
            {
                // 1.4.0 C5: just after a load the nature comes from empty maps: no number until every lot is updated.
                _ = Text(r, "<b>…</b>", 18, 50, 120, 50, 46);
                Help(r, "nature", TextKeys.CardNatureHelp, 250f, 60f, 130f, 160f);
                return;
            }

            int average = Rounding.Whole(nature.Average);
            _ = Text(r, "<b>" + average.ToString(host.Text.Culture) + "</b>", 18, 50, 120, 50, 46);
            _ = Text(r, CardMuted("/ 100"), 130, 64, 150, 36, 30);
            _ = Text(r, host.Text.Get(TextKeys.CardNatureBelow, Rounding.Whole(nature.ShareBelowGood)), 18, 96, 275, 34, 28);
            _ = Box(r, 18f, 166f, 275f * Mathf.Clamp01(nature.Average / 100f), 6f, Palette.NatureBar(nature.Band));
            // Where nature comes from, and the game's own overlay (the mod does not open it: it hides the panel).
            Help(r, "nature", TextKeys.CardNatureHelp, 250f, 60f, 130f, 160f);
        }

        // ---------- Helpers ----------

        /// <summary>
        /// The status of a building. An open utility without its own problem shows the problem of its network
        /// (e.g. "Water Network at 97 %"): the building is fine, but the city-wide network is not.
        /// </summary>
        private string Tag(BuildingReport b, ProblemTexts texts)
        {
            Advice network = NetworkProblemOf(b) ?? FleetProblemOf(b);
            return network != null
                ? Colored(host.AdviceTexts.Title(network), Palette.ForSeverity(network.Severity))
                : Colored(texts.Status(b.Diagnosis), Palette.ForSeverity(ShownSeverity(b)));
        }

        /// <summary>The severity a status is drawn with. A full depot is fine: it is not blue information.</summary>
        private static Severity ShownSeverity(BuildingReport b)
        {
            return b.Diagnosis.Problem == ProblemId.DepotFull ? Severity.Ok : b.Diagnosis.Severity;
        }

        /// <summary>The network card of an open utility without its own problem. Null otherwise.</summary>
        private Advice NetworkProblemOf(BuildingReport b)
        {
            if (b == null || !b.Category.IsUtility() || !b.IsOpen || b.Diagnosis.Problem != ProblemId.None)
            {
                return null;
            }

            return host.Advice.FirstOrDefault(a => a.Group != null && a.Group.IsNetwork && a.Category == b.Category);
        }

        /// <summary>
        /// The bus fleet card of an open depot without a problem of its own (or only "no free buses"). The depot is fine,
        /// but the fleet of the city is tight or short: its status and fix are the fleet's. Null otherwise.
        /// </summary>
        private Advice FleetProblemOf(BuildingReport b)
        {
            if (b == null || !b.Snapshot.IsFleet || !b.IsOpen
                || (b.Diagnosis.Problem != ProblemId.None && b.Diagnosis.Problem != ProblemId.DepotFull))
            {
                return null;
            }

            return host.Advice.FirstOrDefault(a => a.Group != null
                && (a.Group.Problem == ProblemId.BusFleetShort || a.Group.Problem == ProblemId.BusFleetTight));
        }

        internal static string Colored(string s, Color color)
        {
            return "<color=" + Palette.TagHex(color) + ">" + s + "</color>";
        }

        internal static string Muted(string s)
        {
            return Colored(s, Palette.InkMuted);
        }

        /// <summary>A second line of a category card: the strong card ink, not the muted one (see ThemeColors.CardMutedHex).</summary>
        internal static string CardMuted(string s)
        {
            return Colored(s, Palette.CardMuted);
        }

        internal static string Amber(string s)
        {
            return Colored(s, Palette.InkAmber);
        }

        internal static string Green(string s)
        {
            return Colored(s, Palette.InkGreen);
        }

        private static RectTransform NewContainer(RectTransform parent, float x, float y, float w, float h)
        {
            GameObject go = new("Container", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>A rectangle with a top-left anchor and y going down. With a click handler it is a button.</summary>
        internal static Image Box(Transform parent, float x, float y, float w, float h, Color color, Action onClick = null, Sprite sprite = null)
        {
            GameObject go = new("Box", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.preserveAspect = true;
            if (sprite != null && sprite == UiSprites.Rounded)
            {
                img.type = Image.Type.Sliced;
            }
            img.raycastTarget = onClick != null;
            if (onClick != null)
            {
                Button button = go.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = img;
                button.onClick.AddListener(() =>
                {
                    LastInteraction = Time.realtimeSinceStartup;
                    onClick();
                });
            }
            return img;
        }

        /// <summary>The corner radius of buttons, cards and rows. An inner box has this less the border, so the border has the same width in the corners.</summary>
        private const float CornerRadius = 8f;

        /// <summary>A box with round corners (nine-slice). The radius is in canvas units, whatever the pixels per unit of the canvas.</summary>
        private static Image RoundedBox(Transform parent, float x, float y, float w, float h, Color color, float radius, Action onClick = null)
        {
            Image img = Box(parent, x, y, w, h, color, onClick, UiSprites.Rounded);
            img.pixelsPerUnitMultiplier = UiSprites.RoundedRadius / (radius * Mathf.Max(0.01f, img.pixelsPerUnit));
            return img;
        }

        /// <summary>The border of every button, card and row (rule R3 of the design review).</summary>
        internal const float BorderWidth = 2f;

        /// <summary>
        /// A box with a border: the outer box has the colour of the border and the click, the inner one the fill. Returns the inner box
        /// (labels, tooltips and repaints go there). It catches the mouse for its tooltip; the click goes up to the outer box.
        /// </summary>
        internal static Image BorderedBox(Transform parent, float x, float y, float w, float h, Color fill, Color border, Action onClick = null,
            float thickness = BorderWidth)
        {
            Image outer = RoundedBox(parent, x, y, w, h, border, CornerRadius, onClick);
            Image inner = RoundedBox(outer.transform, thickness, thickness, w - (2f * thickness), h - (2f * thickness), fill, CornerRadius - thickness);
            inner.raycastTarget = onClick != null;
            return inner;
        }

        /// <summary>
        /// A row of a list: the border, the fill, and with <paramref name="bar"/> a colour bar in place of the left border. Returns a container
        /// with the row's own coordinates (0, 0 is its outer corner).
        /// </summary>
        internal static RectTransform BarRow(Transform parent, float x, float w, float h, Color fill, Color? bar, Action onClick = null)
        {
            Image outer = RoundedBox(parent, x, 0f, w, h, Palette.Border, CornerRadius, onClick);
            float left = bar.HasValue ? SeverityBar : BorderWidth;
            float innerHeight = h - (2f * BorderWidth);
            if (bar.HasValue)
            {
                // The bar follows the round corners: a wide rounded box, covered from the sixth unit on.
                _ = RoundedBox(outer.transform, 0f, 0f, 20f, h, bar.Value, CornerRadius);
                _ = Box(outer.transform, left, 0f, 20f - left, h, Palette.Border);
            }
            _ = RoundedBox(outer.transform, left, BorderWidth, w - left - BorderWidth, innerHeight, fill, CornerRadius - BorderWidth);
            if (bar.HasValue)
            {
                _ = Box(outer.transform, left, BorderWidth, 12f, innerHeight, fill);   // Straight side next to the bar
            }
            return NewContainer((RectTransform)outer.transform, 0f, 0f, w, h);
        }

        /// <summary>The "on" look and the main action of a window: dark fill, white text. Returns the inner box (see <see cref="BorderedBox"/>).</summary>
        internal static Image PrimaryButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick)
        {
            return LabelledButton(parent, label, x, y, w, h, size, onClick, Palette.ActiveButton, Palette.InkOnActive);
        }

        /// <summary>The look of every other button: light fill, body ink.</summary>
        internal static Image SecondaryButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick)
        {
            return LabelledButton(parent, label, x, y, w, h, size, onClick, Palette.ButtonBackground, Palette.Ink);
        }

        /// <summary>A switch, a tab or a choice: primary when it is on, secondary when it is off.</summary>
        internal static Image MakeButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick, bool active)
        {
            return active ? PrimaryButton(parent, label, x, y, w, h, size, onClick) : SecondaryButton(parent, label, x, y, w, h, size, onClick);
        }

        private static Image LabelledButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick, Color fill, Color ink)
        {
            Image bg = BorderedBox(parent, x, y, w, h, fill, Palette.Border, onClick);
            if (!string.IsNullOrEmpty(label))
            {
                const float pad = BorderWidth + 4f;
                Text(bg.transform, "<b>" + label + "</b>", 4f, 0f, (int)(w - (2f * pad)), (int)(h - (2f * BorderWidth)), size, TMPro.TextAlignmentOptions.Center).color = ink;
            }
            return bg;
        }

        /// <summary>
        /// One label. Auto-size shrinks the text down to 70 %. A one-line label never wraps and ends with an
        /// ellipsis when it still does not fit, so no word is cut in half.
        /// </summary>
        internal static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size,
            TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.TopLeft, bool wrap = false)
        {
            int scaled = Scaled(size);
            TMPro.TextMeshProUGUI label = SGModUIResources._.CreateLabel((RectTransform)parent, s, x, y, w, h, scaled, align, wrap: wrap);
            label.color = Palette.Ink;
            label.fontSizeMax = scaled;
            label.fontSizeMin = Mathf.Min(scaled, size * MinTextScale);
            label.enableAutoSizing = true;
            label.enableWordWrapping = wrap;
            label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>
        /// The width of a text as it is drawn, after the auto size. preferredWidth measures the largest size, so a sign placed
        /// with it lands too far from a text that shrank.
        /// </summary>
        private static float DrawnWidth(TMPro.TextMeshProUGUI label, float max)
        {
            label.ForceMeshUpdate(true);
            float drawn = label.textBounds.size.x;
            return Mathf.Min(drawn > 0f ? drawn : label.preferredWidth, max);
        }

        /// <summary>A font size with the player's text size.</summary>
        internal static int Scaled(int size)
        {
            return Mathf.Max(1, Mathf.RoundToInt(size * TextScale));
        }

        /// <summary>The height of a text wrapped at a width, at a font size (with the text size). Measured, not drawn.</summary>
        internal float Measure(string s, float width, int size)
        {
            if (measurer == null)
            {
                measurer = Text(content, string.Empty, 0f, 0f, (int)width, 10, size, wrap: true);
                measurer.gameObject.name = "Measure";
                measurer.color = Color.clear;
                measurer.raycastTarget = false;
            }

            measurer.enableAutoSizing = false;
            measurer.enableWordWrapping = true;
            measurer.fontSize = Scaled(size);
            return Mathf.Ceil(measurer.GetPreferredValues(s, width, 0f).y) + 2f;
        }

        /// <summary>A text in full: it wraps, keeps its size and gets the measured height.</summary>
        private static TMPro.TextMeshProUGUI Para(RectTransform parent, string s, float x, float y, float width, int size, float height)
        {
            TMPro.TextMeshProUGUI label = Text(parent, s, x, y, (int)width, (int)Mathf.Ceil(height), size, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = Scaled(size);
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
            return label;
        }

        private static void Clear(Transform t)
        {
            if (t == null)
            {
                return;
            }

            for (int i = t.childCount - 1; i >= 0; i--)
            {
                Transform child = t.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }
    }
}
