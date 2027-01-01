using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Transit;
using Nature = CityAdvisor.src.Core.Nature;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The window: a gauge for each service (they are the filters), sub-type chips, one list (the problems, or the buildings),
    /// and a detail box for the selected building. It reads the report through <see cref="IPanelHost"/>.
    /// </summary>
    public sealed class ServicePanel
    {
        // The kit window leaves 48 units on the sides and at the bottom, and 120 at the top (title).
        private const float WindowWidth = 1400f;
        private const float Width = WindowWidth - 96f;

        // U-03: the height follows the game canvas (min(1900, canvas height - 80)); the list takes what the fixed parts leave.
        // The places of the parts are in PanelLayout.
        private float windowHeight = PanelLayout.MaxWindowHeight;
        private float Height => PanelLayout.ContentHeight(windowHeight);
        private float FooterTop => PanelLayout.FooterTop(Height);

        // City mode: three boxes with the main numbers, then the list.
        private const float CityBoxWidth = 424f;
        private const float CityBoxHeight = 140f;
        private const float CityListTop = CityBoxHeight + 12f;

        // The list is placed again on every refresh; these are only its first size.
        private const float FirstListTop = 648f;
        private const float FirstListHeight = 400f;

        // The Buildings list with no building selected: one short line at the foot, and the list takes the rest.
        private const float EmptyDetailHeight = 56f;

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
        private const int TabParks = 2;   // 2.6.0 D: the parks of the Nature service
        private int parkLimit = Nature.ParkListModel.FirstRows;   // 2.6.0 D (CD3g): parks drawn; "Show more" adds a page

        private GameObject window;
        private RectTransform top, listRows, detail, footer;
        private RectTransform modeBar;           // Services | City, in the title bar of the window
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
        private string keepCardId;               // The card just opened or closed with a click: it stays at its place on the screen
        private float? keepRowTop;               // Its place in the list before the rebuild
        private float revealAt;                  // ...if it comes within RevealSeconds
        private const float RevealSeconds = 2f;
        private bool goalsSeeded;                // The first goal that is not met starts open, once per opening of the panel
        private bool cityMode;                   // Services | City: not saved, the panel opens in Services
        private const int BuildingPage = 60;    // Buildings tab: rows drawn at once (audit A-04); "Show more" adds a page
        private int buildingLimit = BuildingPage;
        private float detailHeight;              // 0: no detail
        private TMPro.TextMeshProUGUI measurer;   // Hidden label: the height of a wrapped text before its row is made

        private const float FooterButton = PanelLayout.FooterHeight;   // The round buttons
        private const float FooterGap = 12f;
        private const float FooterListButton = 320f;                   // "Buildings (N)"

        /// <summary>Size of every text of the mod's windows (options: text size). 1 = the normal size.</summary>
        public static float TextScale { get; set; } = 1f;

        public bool IsOpen => window != null;

        /// <summary>The window's rectangle, or null when it is closed.</summary>
        public RectTransform WindowRect => window != null ? window.transform as RectTransform : null;

        /// <summary>True when the window is open and shown (not hidden by a game tool).</summary>
        public bool IsVisible => window != null && window.activeSelf;

        /// <summary>CD3i: true while the window is open and its City tab is the one on screen.</summary>
        public bool CityShown => window != null && window.activeSelf && cityMode;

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
                (id, row) => cardRows[id] = row, RevealCard, () => Refresh());
            goalsSeeded = false;
            scrollToTop = true;
            scrollToSelected = false;
            cityMode = false;
            SGModUIResources kit = SGModUIResources._;
            windowHeight = PanelLayout.WindowHeight(GameCanvas.Height);
            RectTransform w = kit.CreateWindow(title, WindowWidth, windowHeight, out content, OnWindowClosed);
            window = w.gameObject;
            StyleTitle(w);
            MakeModeBar(w);

            // Right side of the screen, so the map stays visible.
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            top = NewContainer(content, 0f, 0f, Width, FirstListTop);
            ScrollRect list = kit.CreateScrollList(content, 0f, FirstListTop, Width, FirstListHeight, out listRows);
            list.onValueChanged.AddListener(_ =>
            {
                if (!refreshing)
                {
                    LastInteraction = Time.realtimeSinceStartup;
                }
            });
            Ui.ClearList(list);   // The glass of the window shows behind the rows

            detail = NewContainer(content, 0f, FooterTop, Width, EmptyDetailHeight);
            footer = NewContainer(content, 0f, FooterTop, Width, PanelLayout.FooterHeight);
            Refresh();
        }

        /// <summary>
        /// The place of "Services | City": in the title bar, at the left of the game's close button. The buttons are drawn with the header.
        /// </summary>
        private void MakeModeBar(RectTransform w)
        {
            const float width = (2f * ModeTabWidth) + ModeTabGap;
            if (FindChild(w, "Title") is not RectTransform title)
            {
                modeBar = NewContainer(w, WindowWidth - 110f - width, 28f, width, ModeTabHeight);
                return;
            }

            // The close button is the game's: its place is read, so the two never overlap.
            float right = title.rect.xMax - CloseRoom, middle = title.rect.center.y;
            Button close = title.GetComponentInChildren<Button>(true);
            if (close != null)
            {
                Vector3[] corners = new Vector3[4];
                ((RectTransform)close.transform).GetWorldCorners(corners);
                Vector3 low = title.InverseTransformPoint(corners[0]), high = title.InverseTransformPoint(corners[2]);
                right = low.x - ModeTabGap;
                middle = (low.y + high.y) / 2f;
            }

            // The title text ends before the buttons.
            foreach (TMPro.TextMeshProUGUI label in title.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                Vector4 m = label.margin;
                label.margin = new Vector4(m.x, m.y, m.z + width + ModeTabGap, m.w);
            }

            modeBar = NewContainer(title, 0f, 0f, width, ModeTabHeight);
            modeBar.anchorMin = modeBar.anchorMax = new Vector2(1f, 0.5f);
            modeBar.pivot = new Vector2(1f, 0.5f);
            modeBar.anchoredPosition = new Vector2(right - title.rect.xMax, middle - title.rect.center.y);
            _ = modeBar.gameObject.AddComponent<NoDrag>();
        }

        /// <summary>
        /// The buttons are inside the title bar, which is the handle of the window: a drag that starts on them goes up to the bar. This takes it
        /// and does nothing, so only the free part of the bar moves the window. Clicks are not touched.
        /// </summary>
        internal sealed class NoDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public void OnBeginDrag(PointerEventData eventData)
            {
            }

            public void OnDrag(PointerEventData eventData)
            {
            }

            public void OnEndDrag(PointerEventData eventData)
            {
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

        /// <summary>The look of a game window (2.0.0: glass, see <see cref="Ui.Window"/>).</summary>
        internal static void StyleTitle(RectTransform window) => Ui.Window(window);

        internal static Transform FindChild(Transform root, string name)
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
            top = listRows = detail = footer = modeBar = content = helpCard = null;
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
            keepRowTop = keepCardId != null && cardRows.TryGetValue(keepCardId, out RectTransform keepRow) && keepRow != null ? RowTop(keepRow) : (float?)null;

            CityReport report = host.Report;
            ProblemTexts texts = host.Texts;
            IReadOnlyCollection<Category> filter = host.Filter;
            ViewFilter view = host.View;

            // Nature alone has no buildings: only the Problems tab.
            bool natureOnly = filter.Count == 1 && filter.Contains(Category.Nature);
            if (natureOnly ? tab != TabParks : tab == TabParks)   // 2.7.0 CA-2: and the parks are a list of Nature only
            {
                tab = TabProblems;
            }

            // The rows under the gauges: the line of the chosen service, then its chips (or the bus line of Transport), then the list.
            IReadOnlyList<ServiceKind> chips = host.ChipKinds;
            CategorySummary transport = report.Categories.FirstOrDefault(c => c.Category == Category.Transport);
            bool transportLine = chips.Count == 0 && filter.Contains(Category.Transport) && transport != null && transport.Count > 0;
            PanelZones zones = PanelLayout.Zones(Height, filter.Count > 0, chips.Count > 0 || transportLine);
            float listTop = cityMode ? CityListTop : zones.ListTop;

            // The detail is for a building only (2.0.0: a problem opens in the list). The Buildings list without a selection has a line that
            // says what to do; the Problems list and City mode take all the space.
            bool hasSelection = !cityMode && Find(report, host.SelectedLot) != null;
            detailHeight = hasSelection ? PanelLayout.DetailHeight : !cityMode && tab == TabBuildings ? EmptyDetailHeight : 0f;
            float detailTop = PanelLayout.DetailTop(Height, detailHeight);
            float listBottom = PanelLayout.ListBottom(Height, detailHeight);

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
                (sigTop, sigList, sigDetail) = Signatures(report, view, cards, buildings, texts, listTop, hasSelection);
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
                scrollRect.sizeDelta = new Vector2(Width, Mathf.Max(PanelLayout.MinListHeight, listBottom - listTop));
            }
            if (detail != null)
            {
                detail.gameObject.SetActive(detailHeight > 0f);
                detail.anchoredPosition = new Vector2(0f, -detailTop);
                detail.sizeDelta = new Vector2(Width, detailHeight);
            }
            top.sizeDelta = new Vector2(Width, listTop);

            helpAreas.RemoveAll(h => (h.Section == Section.Top && doTop) || (h.Section == Section.List && doList) || (h.Section == Section.Detail && doDetail));
            if (doTop)
            {
                Clear(top);
                Clear(modeBar);
                Clear(footer);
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
                BuildTop(report, view, filter, texts, chips, transport, transportLine, zones, cards, buildings);
                Footer(natureOnly, cards, buildings);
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
                    if (tab == TabParks)
                    {
                        FillParks(report.ParkScores);
                    }
                    else if (tab == TabProblems)
                    {
                        FillProblems(cards, texts);
                    }
                    else
                    {
                        FillBuildings(buildings, texts);
                        FillPrivateSchools(host.PrivateSchools, report.Buildings);   // All the buildings: the status filter must not change the share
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

        /// <summary>The title buttons, the summary line, the gauges, and with a chosen service its line and its chips.</summary>
        private void BuildTop(CityReport report, ViewFilter view, IReadOnlyCollection<Category> filter, ProblemTexts texts,
            IReadOnlyList<ServiceKind> chips, CategorySummary transport, bool transportLine, PanelZones zones,
            IReadOnlyList<Advice> cards, IReadOnlyList<BuildingReport> buildings)
        {
            ModeSwitch();
            if (cityMode)
            {
                CityHeader(report);
                return;
            }

            // The cost and the staff are of the same buildings as the summary: they follow the filter.
            ViewTotals totals = ViewTotals.Of(buildings);
            float left = CostLine(totals) - 24f;
            if (!string.IsNullOrEmpty(host.Notice))
            {
                // A notice takes the place of the summary. A long one can end with an ellipsis: the tooltip has it in full.
                _ = Text(top, Amber("<b>" + host.Notice + "</b>"), 0, 4, (int)left, 40, 28);
                Tooltip(top, 0f, 0f, left, PanelLayout.SummaryHeight, host.Notice);
            }
            else if (report.Buildings.Count == 0)
            {
                _ = Text(top, Header(report, view), 0, 0, (int)left, (int)PanelLayout.SummaryHeight, 34);
            }
            else
            {
                // The line leaves room for the (?): with a large text size the text shrinks instead of going under the sign.
                float w = SummaryLine(view, 3f, left - HelpSize - 16f, 38, 30);
                // The (?) says what the numbers count: this list, and the buttons and the mod icon for the whole city.
                (IReadOnlyList<Advice> inCity, IReadOnlyList<Advice> inServices, IReadOnlyList<Advice> _) = ProblemSections.Split(cards);
                // Its first line is the summary in full: a long language with a large text size can cut it.
                string body = Header(report, view) + "\n" + host.Text.Get(TextKeys.PanelHeaderHelp, inCity.Count + inServices.Count, inCity.Count, inServices.Count);
                Help(top, "header", TextKeys.PanelHeaderHelp, w + 12f, 5f, 0f, w + 12f + HelpSize, body);
            }

            const float cellStep = (Width - PanelLayout.GaugeCellWidth) / (PanelLayout.GaugesPerRow - 1);
            for (int i = 0; i < report.Categories.Count; i++)
            {
                GaugeCell(report.Categories[i], i % PanelLayout.GaugesPerRow * cellStep,
                    PanelLayout.GaugesTop + (i / PanelLayout.GaugesPerRow * zones.GaugeStep), zones, filter, texts);
            }
            if (filter.Count == 0)
            {
                return;
            }

            // Right to left: "Clear filter", "Keep filter". The line of the service has the rest.
            const float buttonGap = 16f;
            const float clearWidth = 190f, keepWidth = 254f;
            const float keepX = Width - clearWidth - buttonGap - keepWidth;
            ServiceLine(report, view, filter, texts, totals, buildings.Count, zones.FilterTop, keepX - buttonGap);

            _ = MakeButton(top, host.Text.Get(TextKeys.PanelClearFilter), Width - clearWidth, zones.FilterTop, clearWidth, PanelLayout.BarHeight, 30,
                () => { scrollToTop = true; host.ClearFilter(); }, false);
            // When active, the check mark has its own space and the label starts after it.
            string keepText = host.Text.Get(TextKeys.PanelKeepFilter);
            Image keep = MakeButton(top, host.KeepsFilter ? string.Empty : keepText, keepX, zones.FilterTop, keepWidth, PanelLayout.BarHeight, 30,
                host.ToggleKeepFilter, host.KeepsFilter);
            if (host.KeepsFilter)
            {
                TMPro.TextMeshProUGUI label = Text((RectTransform)keep.transform, "<b>" + keepText + "</b>", 48f, 0f, (int)keepWidth - 66, 48, 30,
                    TMPro.TextAlignmentOptions.Center);
                label.color = Palette.InkOnActive;
                _ = Box((RectTransform)keep.transform, 16f, 10f, 28f, 28f, Palette.InkOnActive, null, UiSprites.Check);
            }
            SGModUIResources.SetTooltip(keep, host.Text.Get(TextKeys.PanelKeepFilterTooltip, host.KeyLabels.Markers));

            if (transportLine)
            {
                // The chip row is free: the buses in use and the need of the lines, in full words.
                _ = Text(top, Muted(host.Text.Get(TextKeys.PanelBuses, transport.FleetInUse, transport.FleetSize, transport.FleetNeeded)),
                    0, zones.ChipTop + 6f, (int)Width, 44, 30);
            }
            if (chips.Count > 0)
            {
                float chipWidth = (Width - (chips.Count - 1) * 12f) / chips.Count;
                for (int i = 0; i < chips.Count; i++)
                {
                    ServiceKind kind = chips[i];
                    Image chip = MakeButton(top, host.KindChip(kind), i * (chipWidth + 12f), zones.ChipTop, chipWidth, PanelLayout.BarHeight, 28,
                        () => { scrollToTop = true; host.ToggleKind(kind); }, host.IsKindChosen(kind));
                    // A colour dot: the building colour of the sub-type, so the chip and the map agree.
                    // 2.0.0: the dot shows the icon of the sub-type (the same icon as the map), not a numeral.
                    const float dotSize = 36f;
                    // 2.7.0: a long name (German, big text) keeps clear of the icon. A short one stays in the centre of the chip.
                    TMPro.TextMeshProUGUI chipLabel = chip.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                    const float iconRoom = 10f + dotSize + 4f;
                    if (chipLabel != null && chipLabel.preferredWidth > chipWidth - (2f * iconRoom))
                    {
                        chipLabel.margin = new Vector4(iconRoom - 4f, 0f, 4f, 0f);
                    }
                    Image dot = Box((RectTransform)chip.transform, 10f, (48f - dotSize) / 2f, dotSize, dotSize, host.KindColour(kind), null, UiSprites.Disc);
                    Sprite kindIcon = host.IconFor(ServiceKinds.CategoryOf(kind), kind);
                    if (kindIcon != null)
                    {
                        const float glyph = 28f;
                        _ = Box((RectTransform)dot.transform, (dotSize - glyph) / 2f, (dotSize - glyph) / 2f, glyph, glyph, Palette.GlyphOn(kind), null, kindIcon);
                    }
                }
            }
        }

        /// <summary>
        /// The keys at the left. At the right: the other list ("Buildings (N)", or back to the problems), the 400 m rings, the map icons (F6),
        /// the theme and the options. City mode has the last two only. The counts come from the same view as the lists.
        /// </summary>
        private void Footer(bool natureOnly, IReadOnlyList<Advice> cards, IReadOnlyList<BuildingReport> buildings)
        {
            float x = Width - FooterButton;
            _ = Ui.RoundButton(footer, x, 0f, FooterButton, UiSprites.Gear, () => host.OpenSettings(), host.Text.Get(TextKeys.ConfigTooltip));
            x -= FooterButton + FooterGap;
            _ = Ui.RoundButton(footer, x, 0f, FooterButton, Palette.IsDark ? UiSprites.Sun : UiSprites.Moon, ToggleTheme, host.Text.Get(TextKeys.ConfigTheme));
            if (!cityMode)
            {
                // The map icons: a small marker (its gauge and its disc). Copper = the icons are shown. The same as F6.
                x -= FooterButton + FooterGap;
                Image icons = Ui.RoundButton(footer, x, 0f, FooterButton, UiSprites.GaugeArc(0.75f), host.ToggleIcons,
                    host.Text.Get(TextKeys.PanelIconsTooltip, host.KeyLabels.Markers), host.IconsShown);
                InnerMark(icons, 16f, UiSprites.Disc, host.IconsShown);

                // The rings: one inside the other. The label of the old button is the first line of the tooltip.
                x -= FooterButton + FooterGap;
                Image rings = Ui.RoundButton(footer, x, 0f, FooterButton, UiSprites.Ring, host.ToggleRings,
                    "<b>" + host.Text.Get(TextKeys.RingsToggle) + "</b>\n" + host.Text.Get(TextKeys.RingsTooltip), host.ShowRings);
                InnerMark(rings, 16f, UiSprites.Ring, host.ShowRings);

                if (natureOnly)
                {
                    // 2.6.0 D: in Nature the button switches between the problems and the parks
                    x -= FooterListButton + FooterGap;
                    bool inParks = tab == TabParks;
                    string parksLabel = inParks ? host.Text.Get(Nature.ParkKeys.BackProblems, cards.Count(a => a.IsProblem))
                        : host.Text.Get(Nature.ParkKeys.Tab, Nature.ParkListModel.ButtonCount(host.Report.ParkScores?.Parks));
                    _ = MakeButton(footer, parksLabel, x, 0f, FooterListButton, FooterButton, 30, () => ChooseTab(inParks ? TabProblems : TabParks), false);
                }
                if (!natureOnly)
                {
                    x -= FooterListButton + FooterGap;
                    bool inBuildings = tab == TabBuildings;
                    string label = inBuildings ? host.Text.Get(TextKeys.PanelBackToProblems, cards.Count(a => a.IsProblem))
                        : host.Text.Get(TextKeys.TabBuildings, buildings.Count);
                    _ = MakeButton(footer, label, x, 0f, FooterListButton, FooterButton, 30, () => ChooseTab(inBuildings ? TabProblems : TabBuildings), false);
                }
            }
            _ = Text(footer, Muted(host.Text.Get(TextKeys.PanelFooter, host.KeyLabels.Markers, host.KeyLabels.Panel)), 0f, 0f, (int)(x - 20f),
                (int)FooterButton, 26, TMPro.TextAlignmentOptions.Left, wrap: true);
        }

        /// <summary>A second, smaller symbol in the middle of a round button of the footer.</summary>
        private static void InnerMark(Image button, float size, Sprite sprite, bool active)
        {
            const float inside = FooterButton - (2f * BorderWidth);
            _ = Box(button.transform, (inside - size) / 2f, (inside - size) / 2f, size, size, active ? Palette.InkOnActive : Palette.Accent, null, sprite);
        }

        /// <summary>An area that shows a tooltip. It is over what it covers, so put the (?) signs after it.</summary>
        private static void Tooltip(RectTransform parent, float x, float y, float w, float h, string text)
        {
            Image hit = Box(parent, x, y, w, h, Color.clear);
            hit.raycastTarget = true;
            SGModUIResources.SetTooltip(hit, text);
        }

        // ---------- Signatures of the sections (F3) ----------

        /// <summary>
        /// A hash of what each section would show: the texts it would write and the numbers behind them. Two builds with the same
        /// signature look the same, so the second one is skipped. A part of the state that a player action changes (tab, filter,
        /// selection, theme, text size) is in the signatures too, as a second guard: those actions rebuild everything anyway.
        /// </summary>
        private (ulong Top, ulong List, ulong Detail) Signatures(CityReport report, ViewFilter view, IReadOnlyList<Advice> cards,
            IReadOnlyList<BuildingReport> buildings, ProblemTexts texts, float listTop, bool hasSelection)
        {
            // Header, gauges and footer
            Fnv t = Fnv.Start();
            t.Add((int)Palette.Theme);
            t.Add(TextScale, 100);
            t.Add(tab);
            t.Add(listTop, 1);
            t.Add((int)Nature.ParkListModel.Signature(report.ParkScores?.Parks));   // 2.6.0 D
            t.Add(host.KeyLabels.Markers);
            t.Add(host.KeyLabels.Panel);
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
            l.Add((int)Nature.ParkListModel.Signature(report.ParkScores?.Parks));   // 2.6.0 D
            l.Add(parkLimit);
            l.Add(report.ParkScores?.Gap?.Residents ?? 0);
            l.Add(report.ParkScores?.Average ?? -1);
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
                l.Add(host.IsNewChipVisible(WhatsNew.ChipBusAdvice));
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
                            l.Add(st.TotalCost, 1);
                            l.Add(st.Tickets, 1);
                            l.Add(st.TicketPrice, 1000);
                            l.Add(st.FreeTickets);
                        }
                    }
                    CityAdvisor.src.Core.City.PulseSnapshot pulse = report.Overview?.Pulse;
                    l.Add(pulse?.CarShare ?? -1f, 1);
                    l.Add(pulse?.BusShare ?? -1f, 1);
                    l.Add(pulse?.WalkShare ?? -1f, 1);
                }
                if (host.Filter.Contains(Category.Transport) && host.Ferries != null)
                {
                    foreach (OutsideLine ferry in host.Ferries)
                    {
                        l.Add(ferry.Shape.Id);
                        l.Add(ferry.Shape.Id == host.HighlightLine);
                        l.Add(host.FerryText.Name(ferry));
                        l.Add(host.FerryText.Numbers(ferry));
                        l.Add(host.FerryText.TimesAndMoney(ferry));
                        l.Add((int)ferry.Shape.Mode);   // 2.5.1
                        l.Add(host.FerryText.Reason(ferry) ?? string.Empty);
                        if (ferry.Shape.Id == host.HighlightLine)
                        {
                            for (int i = 0; i < ferry.Stops.Count; i++)
                            {
                                l.Add(host.FerryText.StopRow(ferry, ferry.Stops[i], i));
                            }
                        }
                    }
                }
                if (host.Filter.Contains(Category.Education) && host.PrivateSchools != null)
                {
                    // 2.1.0: the private schools: their rows change with the pupils, the places, the mode, the quality and the money.
                    l.Add(host.PrivateSchools.Count);
                    foreach (PrivateSchool s in host.PrivateSchools)
                    {
                        l.Add(s.LotIndex);
                        l.Add((int)s.Kind);
                        l.Add(s.Name ?? string.Empty);
                        l.Add(s.Built);
                        l.Add(s.Pupils, 1);
                        l.Add(s.Places, 1);
                        l.Add((int)s.Mode);
                        l.Add(s.Quality, 1);
                        l.Add(s.Monthly, 1);
                        l.Add(s.PupilsMissing);
                    }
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
            BuildingReport selected = Find(report, host.SelectedLot);
            if (selected != null)
            {
                d.Add((long)ScanFingerprint.OfBuilding(selected.Snapshot));
                d.Add(texts.Status(selected));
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
            h.Add(ShareOf(a) ?? -1f, 100);   // The gauge of "Do this first"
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

        /// <summary>The button of the footer that changes the list: the detail and the open proposal close.</summary>
        private void ChooseTab(int chosen)
        {
            tab = chosen;
            scrollToTop = true;
            parkLimit = Nature.ParkListModel.FirstRows;   // CD3g: a new tab starts with the first page of parks
            host.ClearSelection();   // Closes the detail and the proposal, and draws the panel again
            if (chosen == TabParks)
            {
                host.ShowMarkers();   // CD3i: the park pins are drawn with the markers (F6)
            }
        }

        private const float ModeTabWidth = 200f;
        private const float ModeTabHeight = 72f;
        private const float ModeTabGap = 16f;

        /// <summary>The space of the game's close button, when it is not found.</summary>
        private const float CloseRoom = 110f;

        /// <summary>The two buttons in the title bar: Services | City. A mode change closes the detail.</summary>
        private void ModeSwitch()
        {
            const float cityX = ModeTabWidth + ModeTabGap;
            Image services = MakeButton(modeBar, host.Text.Get(TextKeys.ModeServices), 0f, 0f, ModeTabWidth, ModeTabHeight, 30, () => ChooseMode(false), !cityMode);
            Image city = MakeButton(modeBar, host.Text.Get(TextKeys.ModeCity), cityX, 0f, ModeTabWidth, ModeTabHeight, 30, () => ChooseMode(true), cityMode);

            // The problems (Critical and Warning cards) of the whole city, at the corner of each button: red when one is Critical.
            ProblemCounts.Totals t = ProblemCounts.Split(host.Advice);
            Badge(services, ModeTabWidth - BadgeInset, t.Services, t.ServicesCritical, TextKeys.ModeServicesBadge);
            Badge(city, cityX + ModeTabWidth - BadgeInset, t.City, t.CityCritical, TextKeys.ModeCityBadge);
        }

        /// <summary>The gap between the count badge and the right edge of its tab: the badge sits inside the tab.</summary>
        private const float BadgeInset = 12f;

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
            (_, TMPro.TextMeshProUGUI label) = CountBadge(modeBar, right - d, y, d, count);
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
            label.color = Palette.InkOnChip;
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
            Color disc = Palette.ChipWatch;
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
                if (card != null)
                {
                    // 2.1.0: the colour of its rings on the map now (its first place), not its colour in "All on the map".
                    disc = card.Id == CityAdvisor.src.Core.Transit.TransitAdvisor.CoverageCardId ? Palette.ChipWarning : Palette.FocusRing(card.PlaceLevel(0));
                }
            }

            RectTransform row = SGModUIResources.AddRow(rows, 72f);
            // The surface of a chosen row with a copper line: the text reads on it in the two themes.
            RectTransform band = (RectTransform)BorderedBox(row, 0f, 0f, width, 64f, Palette.SelectedRow, Palette.Accent, null).transform;
            float textX = 16f;
            if (!all)
            {
                _ = Box(band, 16f, 22f, 20f, 20f, disc, null, UiSprites.Disc);
                textX = 44f;
            }
            Text(band, "<b>" + title + "</b>", textX, 10, (int)(width - textX - 80f), 44, 30).color = Palette.TextInk(Palette.Ink);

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
                _ = Box(back, 16f, 11f, 22f, 22f, Palette.AlertColours[host.AlertColour(chosen.Id)], null, UiSprites.Disc);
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

        private static void MoveX(TMPro.TextMeshProUGUI label, float x)
        {
            RectTransform rect = (RectTransform)label.transform;
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        }

        /// <summary>
        /// City mode header, three boxes: the residents with their change of the last 30 days, the cash with the monthly balance, and the debt
        /// in the colour of its mood. A missing value is a dash. The stars are in the section of the next star.
        /// </summary>
        private void CityHeader(CityReport report)
        {
            const string none = "—";
            const float step = (Width - CityBoxWidth) / 2f;
            System.Globalization.CultureInfo culture = host.Text.Culture;

            // 1.3.0: no population yet (just after a load): "Reading city data…", never "0 residents".
            bool known = report.Population.HasValue && report.Population.Value > 0;
            RectTransform residents = CityBox(0f, known ? report.Population.Value.ToString("N0", culture) : "…", Palette.Ink,
                host.Text.Get(known ? TextKeys.CityHeadResidentsLabel : TextKeys.CityReading));

            // The change of the last 30 days (the number of the game's bar), with an arrow. Nothing when it could not be read.
            string tip = string.Empty;
            CityTrends trends = report.Trends;
            if (trends?.PopulationChange30 != null)
            {
                int change = trends.PopulationChange30.Value;
                string signed = Signed(change, culture);
                CityChange(residents, change, signed, change > 0 ? Palette.InkGreen : change < 0 ? Palette.InkRed : Palette.InkMuted);
                tip = host.Text.Get(TextKeys.CityHeadPopTip, signed);
                if (trends.PopulationChange12.HasValue)
                {
                    tip += " " + host.Text.Get(TextKeys.CityHeadPopTip12, Signed(trends.PopulationChange12.Value, culture));
                }
                tip += "\n";
            }
            CityOverview overview = report.Overview;
            string stars = overview?.Milestones != null ? overview.Milestones.Stars.ToString(culture) : none;
            Tooltip(residents, 0f, 0f, CityBoxWidth, CityBoxHeight, tip + "★ " + host.Text.Get(TextKeys.CityHeadStars, stars));

            FinanceSnapshot f = overview?.Finance;
            RectTransform cash = CityBox(step, f != null ? host.Money((float)f.Balance) : none, Palette.Ink, host.Text.Get(TextKeys.CityHeadCashLabel));
            // 1.3.0: the balance is not shown from a load until the game confirms it at the first new month.
            if (f == null)
            {
                CityChange(cash, null, host.Text.Get(TextKeys.CityHeadFlow, none), Palette.InkMuted);
            }
            else if (!f.Provisional)
            {
                CityChange(cash, f.MonthlyCashFlow, host.Text.Get(TextKeys.CityHeadFlow, host.Money((float)f.MonthlyCashFlow)),
                    f.MonthlyCashFlow >= 0 ? Palette.InkGreen : Palette.InkRed);
            }

            Color debtInk = Palette.InkMuted;
            string debt = none;
            if (f != null && f.DebtToGdp.HasValue)
            {
                debt = host.Text.Get(TextKeys.CardPercent, Rounding.Whole((float)f.DebtToGdp.Value));
                debtInk = FinanceView.DebtLevel(f) switch
                {
                    Mood.Good => Palette.InkGreen,
                    Mood.Bad => Palette.InkRed,
                    Mood.Fair => Palette.InkAmber,
                    _ => Palette.InkMuted,
                };
            }
            _ = CityBox(2f * step, debt, debtInk, host.Text.Get(TextKeys.CityHeadDebtLabel));
        }

        private static string Signed(int value, System.Globalization.CultureInfo culture)
        {
            return value > 0 ? "+" + value.ToString("N0", culture) : value < 0 ? "\u2212" + Math.Abs((long)value).ToString("N0", culture) : "0";
        }

        /// <summary>One box of the City header: the number, and its name under it.</summary>
        private RectTransform CityBox(float x, string number, Color ink, string label)
        {
            // A soft border: the fill is close to the glass at the top of the window.
            Image inner = BorderedBox(top, x, 0f, CityBoxWidth, CityBoxHeight, Palette.ListBackground, Palette.DividerLine);
            RectTransform box = NewContainer(inner.transform, -BorderWidth, -BorderWidth, CityBoxWidth, CityBoxHeight);
            _ = Text(box, "<b>" + (ink == Palette.Ink ? number : Colored(number, ink)) + "</b>", 28f, 8f, (int)CityBoxWidth - 56, 56, 44);
            _ = Text(box, Muted(label), 28f, 62f, (int)CityBoxWidth - 56, 36, 28);
            return box;
        }

        /// <summary>The last line of a box: an arrow for the direction (none when it is not known) and the monthly change.</summary>
        private static void CityChange(RectTransform box, double? change, string text, Color ink)
        {
            float x = 28f;
            if (change.HasValue)
            {
                Sprite arrow = change > 0 ? UiSprites.ArrowUp : change < 0 ? UiSprites.ArrowDown : UiSprites.Flat;
                _ = Box(box, x, 104f, 24f, 24f, ink, null, arrow);
                x += 32f;
            }
            _ = Text(box, "<b>" + Colored(text, ink) + "</b>", x, 98f, (int)(CityBoxWidth - x - 28f), 36, 28);
        }

        /// <summary>
        /// The monthly cost of the shown buildings at the right of the summary, with its (?). The staff of the same buildings is in the (?).
        /// Returns the x where it starts. Nothing when there are no jobs and no cost.
        /// </summary>
        private float CostLine(ViewTotals totals)
        {
            if (totals.Jobs <= 0f && totals.Cost <= 0f)
            {
                return Width;
            }

            // With a large text size the cost shrinks first: the summary has more to say.
            float maxWidth = 460f / Mathf.Max(1f, TextScale);
            string cost = host.Text.Get(TextKeys.PanelServicesCost, host.Money(totals.Cost));
            float width = Mathf.Min(MeasureWidth(cost, 28) + 4f, maxWidth);
            float signX = Width - HelpSize;
            float x = signX - 12f - width;
            _ = Text(top, Muted(cost), x, 5f, (int)Mathf.Ceil(width), 38, 28);
            string body = host.Text.Get(TextKeys.PanelCostTooltip);
            if (totals.Jobs > 0f)
            {
                body = "<b>" + host.Insight.Staff(totals) + "</b>\n" + body + "\n" + host.Text.Get(TextKeys.PanelStaffTooltip);
            }
            Help(top, "cost", TextKeys.PanelCostTooltip, signX, 5f, x, Width - x, body);
            return x;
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
                target = RowTop(selectedRow);
                scroll.velocity = Vector2.zero;
            }
            else if (revealCard != null)
            {
                // The top of the card at the top of the list; near the end of the list it stays as high as the content below allows.
                target = ListScroll.OffsetForRow(RowTop(revealCard), contentRect.rect.height, scroll.viewport.rect.height);
                scroll.velocity = Vector2.zero;
            }
            else if (keepRowTop.HasValue && cardRows.TryGetValue(keepCardId, out RectTransform keepRow) && keepRow != null)
            {
                // The card that was clicked stays under the mouse, also when the legend of the map above it goes away.
                target = ListScroll.OffsetToKeepRow(savedPixelY, keepRowTop.Value, RowTop(keepRow), contentRect.rect.height, scroll.viewport.rect.height);
            }
            contentRect.anchoredPosition = new Vector2(x, Mathf.Clamp(target, 0f, max));
        }

        /// <summary>
        /// Distance from the top of the list to the top of a row. AddRow makes a row with the default pivot and the content's layout group places
        /// it from the top edge: anchoredPosition.y = -(distance from the top of the content) - height * (1 - pivot.y).
        /// </summary>
        private static float RowTop(RectTransform row) => -row.anchoredPosition.y - (row.rect.height * (1f - row.pivot.y));

        private string KindNames(ViewFilter view)
        {
            return string.Join(", ", view.Kinds.Select(k => host.KindName(k)));
        }

        /// <summary>
        /// The summary: the number of problems in bold, then each level: a disc in the colour of its chip (grey at 0) and the word with the count.
        /// All the parts share one text size: when they do not fit they shrink together, down to 70 %. Returns the width used.
        /// </summary>
        private float SummaryLine(ViewFilter view, float y, float width, int height, int size)
        {
            (int total, int critical, int warning, int watch) = ProblemCounts.Of(host.Advice, view);
            // The total is not a level: it has no disc (Ok).
            (string Text, int Count, Severity Level)[] parts =
            {
                ("<b>" + host.Text.Get(TextKeys.PanelHeaderProblems, total) + "</b>", total, Severity.Ok),
                (host.Text.Get(TextKeys.PanelHeaderCritical, critical), critical, Severity.Critical),
                (host.Text.Get(TextKeys.PanelHeaderWarning, warning), warning, Severity.Warning),
                (host.Text.Get(TextKeys.PanelHeaderWatch, watch), watch, Severity.Watch),
            };
            const float disc = 20f, discGap = 8f, partGap = 24f;
            // Each label gets up to 3 more than its text (see below). Without that room the last one was a little too narrow and lost its count.
            const float spare = 3f;
            float signs = ((parts.Length - 1) * (disc + discGap)) + ((parts.Length - 1) * partGap) + (parts.Length * spare);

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
                if (parts[i].Level != Severity.Ok)
                {
                    _ = Box(top, x, y + Mathf.Max(0f, (line - disc) / 2f), disc, disc,
                        parts[i].Count > 0 ? Palette.ChipOf(parts[i].Level) : Palette.Track, null, UiSprites.Disc);
                    x += disc + discGap;
                }

                float w = Mathf.Min(Mathf.Ceil(widths[i] * scale) + spare - 1f, Mathf.Max(0f, width - x));
                MoveX(labels[i], x);
                // A label draws nothing when its box is lower than one line, so the box gets the line and a little more.
                labels[i].rectTransform.sizeDelta = new Vector2(w, Mathf.Max(height, line) + 8f);
                x += w;
            }
            return x;
        }

        /// <summary>The summary as one text: what a new city says, and the part of the header in the signature (F3).</summary>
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

        // ---------- Problems list ----------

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
                city = ProblemSections.MoneyLast(city);
                services = ProblemSections.MoneyLast(services);
            }
            // The first row of the list, not a fixed zone: a low window keeps the space of the list.
            Advice first = ProblemSections.First(city, services);   // Never a card that cannot be paid
            if (first != null)
            {
                FirstCard(first, texts);
            }
            if (urgent)
            {
                int months = FinanceMath.MonthsOfCash(host.Report.Overview.Finance) ?? 0;
                RectTransform note = SGModUIResources.AddRow(listRows, 72);
                float noteHeight = Measure(Amber(host.Text.Get(MonthKeys.Of(TextKeys.MoneyFirst, months), months)), RowWidth - 40f, 28);
                _ = Para(note, Amber("<b>" + host.Text.Get(MonthKeys.Of(TextKeys.MoneyFirst, months), months) + "</b>"), 20f, 4f, RowWidth - 40f, 28, Mathf.Min(noteHeight, 64f));
            }
            // 1.6.0 §1.9.3: while the game warms up, or still measures the traffic, the list says so. "No problems" never hides that.
            ProblemsNoticeRows notice = ProblemsNotice.Of(host.Report.Overview?.WarmingUp ?? false, host.TrafficSettling, city.Count + services.Count);
            if (notice.Reading)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 56);
                _ = Text(row, Muted(host.Text.Get(TextKeys.ProblemsReading)), 20, 12, (int)RowWidth - 40, 50, 30);
            }
            if (notice.Traffic)
            {
                // A long text: it takes the lines it needs, at its full size.
                string traffic = Muted(host.Text.Get(TextKeys.ProblemsTraffic));
                float trafficHeight = Measure(traffic, RowWidth - 40f, 28);
                RectTransform row = SGModUIResources.AddRow(listRows, trafficHeight + 24f);
                _ = Para(row, traffic, 20f, 12f, RowWidth - 40f, 28, trafficHeight);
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
                SectionHeading(host.Text.Get(TextKeys.ProblemsWatch), 0f).color = Palette.TextInk(Palette.InkWatch);
            }
            bool line = watch.All(a => a.Severity != Severity.Watch);   // The title has a line of its own
            foreach (Advice advice in watch)
            {
                ProblemRow(advice, texts, line);
                line = true;
            }
        }

        /// <summary>The title of a section with its line. <paramref name="room"/>: the space of a button at its right.</summary>
        private TMPro.TextMeshProUGUI SectionHeading(string text, float room)
        {
            RectTransform row = SGModUIResources.AddRow(listRows, SectionRowHeight);
            TMPro.TextMeshProUGUI label = Ui.SectionTitle(row, text, 0f, SectionRowHeight - Ui.SectionTitleHeight - 4f, RowWidth, room);
            if (room > 0f)
            {
                MapAllToggle(host, row, RowWidth - 8f, 6f);
            }
            return label;
        }

        private const float SectionRowHeight = 68f;

        /// <summary>One section. The count of its title has the problem of "Do this first" too, like the numbers of the header.</summary>
        private void SectionCards(string heading, IReadOnlyList<Advice> section, Advice first, ProblemTexts texts, bool mapToggle = false)
        {
            // With "Do this first" as its only problem, a section has no rows: its title stays only for the button of the map.
            bool toggle = mapToggle && section.Count > 0 && host.Contract.Alerts && FocusPlaces.Cards(host.Advice).Count >= 2;
            if (section.All(a => a == first) && !toggle)
            {
                return;
            }

            _ = SectionHeading(heading, toggle ? 340f : 0f);
            bool line = false;   // The title has a line of its own
            foreach (Advice advice in section)
            {
                if (advice != first)
                {
                    ProblemRow(advice, texts, line);
                    line = true;
                }
            }
        }

        /// <summary>The key under which a problem that is open in the list is remembered.</summary>
        private static string CardKey(Advice advice) => "card:" + advice.Id;

        /// <summary>
        /// A click on a problem: it opens (the full card) or closes. The open one is the selected problem of the host, as before;
        /// SelectProblem changes its state on each call, so it is called only when the state must change.
        /// </summary>
        private void ToggleCard(Advice advice)
        {
            if (IsBusCard(advice))
            {
                host.DismissNewChip(WhatsNew.ChipBusAdvice);
            }

            bool opens = expanded.Add(CardKey(advice));
            if (!opens)
            {
                _ = expanded.Remove(CardKey(advice));
            }
            keepCardId = advice.Id;
            if (opens != (host.SelectedProblem == advice.Id))
            {
                host.SelectProblem(advice.Id);   // Draws the panel again
            }
            else
            {
                Refresh();
            }
            keepCardId = null;
        }

        /// <summary>
        /// "Do this first": the problem to start with, large: its use (or its icon), what to do in one title and one cause, and two buttons.
        /// A click on it opens the full card in its place.
        /// </summary>
        private void FirstCard(Advice advice, ProblemTexts texts)
        {
            if (expanded.Contains(CardKey(advice)))
            {
                AdviceCard(advice, texts, true);
                return;
            }

            const float pad = 24f, gauge = 164f, left = pad + gauge + 28f, buttonHeight = 68f;
            const float width = RowWidth - left - pad;
            List<CardAction> actions = ShortActions(advice);
            string title = "<b>" + TitleWithStar(advice) + "</b>";
            string cause = host.AdviceTexts.Cause(advice) ?? string.Empty;
            float headHeight = Mathf.Ceil(38f * Mathf.Max(1f, TextScale));
            float titleHeight = Mathf.Min(Measure(title, width, 38), 2f * Measure("Ag", width, 38));
            float causeHeight = cause.Length > 0 ? Mathf.Min(Measure(cause, width, 30), 2f * Measure("Ag", width, 30)) : 0f;
            float height = pad + headHeight + titleHeight + 4f + causeHeight + (actions.Count > 0 ? 16f + buttonHeight : 0f) + pad;
            height = Mathf.Max(height, gauge + (2f * pad));
            IReadOnlyList<string> plan = PlanLinesOf(advice);

            RectTransform row = SGModUIResources.AddRow(listRows, height + PlanHeight(plan) + 12f);
            cardRows[advice.Id] = row;
            Image inner = BorderedBox(row, 0f, 0f, RowWidth, height + PlanHeight(plan), Palette.ListBackground, Palette.Accent, () => ToggleCard(advice));
            RectTransform r = NewContainer(inner.transform, -BorderWidth, -BorderWidth, RowWidth, height);

            Color state = Palette.ForSeverity(advice.Severity);
            float? share = ShareOf(advice);
            if (share.HasValue)
            {
                _ = Ui.GaugeText(r, pad, pad, gauge, share.Value, state, host.Text.Get(TextKeys.CardPercent, Rounding.Whole(share.Value * 100f)));
            }
            else
            {
                ProblemIcon(r, pad, pad, gauge, advice);
            }

            float y = pad;
            string head = host.Text.Get(TextKeys.PanelDoFirst);
            TMPro.TextMeshProUGUI headLabel = Text(r, head, left, y, 560, (int)headHeight, 26);
            headLabel.color = Palette.TextInk(Palette.Accent);
            _ = Chips(r, advice, left + Mathf.Min(MeasureWidth(head, 26), 560f) + 20f, y - 2f);
            y += headHeight;
            Wrapped(r, title, left, y, width, 38, titleHeight);
            y += titleHeight + 4f;
            if (causeHeight > 0f)
            {
                Wrapped(r, Muted(cause), left, y, width, 30, causeHeight);
                y += causeHeight;
            }

            // Two buttons in one line, the first one in copper.
            float x = left;
            for (int i = 0; i < actions.Count && i < 2; i++)
            {
                float room = (width - 16f) / 2f;
                x += ActionButton(r, actions[i], x, y + 16f, buttonHeight, room, i == 0) + 16f;
            }
            PlanBlock(r, height, plan);
            OpenedRows(advice, texts);
        }

        private const float ProblemRowHeight = 116f;

        /// <summary>One more problem, closed: its icon, the title and the cause in one line each, and its first button. A click opens the full card.</summary>
        private void ProblemRow(Advice advice, ProblemTexts texts, bool divider)
        {
            if (expanded.Contains(CardKey(advice)))
            {
                AdviceCard(advice, texts, false);
                return;
            }

            const float disc = 84f, left = 116f;
            IReadOnlyList<string> plan = PlanLinesOf(advice);
            RectTransform row = SGModUIResources.AddRow(listRows, ProblemRowHeight + PlanHeight(plan));
            if (advice.Id != null)
            {
                cardRows[advice.Id] = row;
            }
            if (divider)
            {
                _ = Ui.Divider(row, 0f, 0f, RowWidth);
            }
            RectTransform r = (RectTransform)Box(row, 0f, 2f, RowWidth, ProblemRowHeight - 2f, Color.clear, () => ToggleCard(advice)).transform;
            ProblemIcon(r, 12f, (ProblemRowHeight - 2f - disc) / 2f, disc, advice);

            float right = RowWidth - 12f;
            List<CardAction> actions = ShortActions(advice);
            if (actions.Count > 0)
            {
                const float buttonHeight = 64f, room = 340f;
                float w = ButtonWidth(actions[0], room);
                right -= w;
                _ = ActionButton(r, actions[0], right, (ProblemRowHeight - 2f - buttonHeight) / 2f, buttonHeight, room, false);
                right -= 20f;
            }

            float titleX = Chips(r, advice, left, 20f);
            if (HelpsStar(advice))
            {
                // Fixing this problem also moves a goal of the next star.
                _ = Box(r, titleX, 22f, 30f, 30f, Palette.Accent, null, UiSprites.Star);
                Tooltip(r, titleX, 18f, 38f, 38f, host.Text.Get(TextKeys.CityStarHelps));
                titleX += 42f;
            }
            _ = Text(r, host.AdviceTexts.Title(advice), titleX, 12f, (int)(right - titleX), 48, 34);
            string cause = (host.AdviceTexts.Cause(advice) ?? string.Empty).Replace('\n', ' ');
            // The cause keeps its size and ends with "…": shrunk to fit, it was too small to read.
            TMPro.TextMeshProUGUI causeLabel = Text(r, Muted(cause), left, 62f, (int)(right - left), 46, 28);
            causeLabel.enableAutoSizing = false;
            causeLabel.fontSize = Scaled(28);
            PlanBlock(row, ProblemRowHeight, plan);
            OpenedRows(advice, texts);
        }

        /// <summary>The disc of a problem: the ring in the colour of its level and the icon of its service. A problem of the whole city has a "!".</summary>
        private void ProblemIcon(RectTransform parent, float x, float y, float size, Advice advice)
        {
            Category category = advice.Group?.Category ?? advice.Category;
            ServiceKind kind = KindOf(advice);
            Color ring = Palette.ForSeverity(advice.Severity);
            Sprite icon = advice.AnyCategory ? null : host.IconFor(category, kind);
            RectTransform disc = Ui.IconDisc(parent, x, y, size, ring, icon, Palette.IconOnDisc(category, kind));
            if (icon == null)
            {
                _ = Text(disc, "<b>" + Colored("!", ring) + "</b>", 0f, 0f, (int)size, (int)size, Mathf.RoundToInt(size * 0.5f), TMPro.TextAlignmentOptions.Center);
            }
        }

        /// <summary>The sub-type a problem is about: it chooses the icon. None when the problem is of the whole category.</summary>
        private static ServiceKind KindOf(Advice advice)
        {
            string group = advice.Group?.Kind;
            return !string.IsNullOrEmpty(group) && Enum.TryParse(group, out ServiceKind kind) && Enum.IsDefined(typeof(ServiceKind), kind)
                ? kind : ServiceKinds.KindOf(advice.Service);
        }

        /// <summary>The use of the buildings of a problem: the load of the network or of the bus fleet, or users / capacity. Null when it has none.</summary>
        private static float? ShareOf(Advice advice)
        {
            ProblemGroup g = advice.Group;
            return g == null ? null
                : g.NetworkLoad > 0f ? g.NetworkLoad
                : g.TotalCapacity > 0f ? g.TotalUsers / g.TotalCapacity
                : (float?)null;
        }

        private bool HelpsStar(Advice advice) => MilestoneRules.HelpsStar(host.Report.Overview?.Milestones, advice);

        private string TitleWithStar(Advice advice)
        {
            string title = host.AdviceTexts.Title(advice);
            return HelpsStar(advice) ? title + "  " + Green("<size=80%>" + host.Text.Get(TextKeys.CityStarHelps) + "</size>") : title;
        }

        private static bool IsBusCard(Advice advice)
        {
            return advice.Id != null && advice.Id.StartsWith(BusCardPrefix, StringComparison.Ordinal);
        }

        /// <summary>The NEW chip of the bus advice: until the first click on the problem or its buttons, or three city loads.</summary>
        private bool IsNewCard(Advice advice) => IsBusCard(advice) && host.IsNewChipVisible(WhatsNew.ChipBusAdvice);

        /// <summary>The chips before a title: NEW, and "No money" or "Cash risk". 36 high. Returns the x after them.</summary>
        private float Chips(RectTransform parent, Advice advice, float x, float y, bool withNew = true)
        {
            if (withNew && IsNewCard(advice))
            {
                NewChip(parent, x, y, host.Text.Get(TextKeys.NewChip));
                x += NewChipWidth + 12f;
            }
            if (advice.IsUnaffordable)
            {
                bool no = advice.Spend.Risk == MoneyRisk.CannotPay;
                Color fill = no ? Palette.ChipCritical : Palette.ChipWarning;
                Image chip = RoundedBox(parent, x, y, 170f, 36f, fill, 18f);
                _ = Text((RectTransform)chip.transform, "<b>" + host.Text.Get(no ? TextKeys.CardNoMoney : TextKeys.CardMoneyRisk) + "</b>", 0, 0, 170, 36, 26,
                    TMPro.TextAlignmentOptions.Center).color = Palette.InkOn(fill);
                x += 182f;
            }
            return x;
        }

        /// <summary>The buttons of a problem that is not open, the most useful first: the plan, its places on the map, then its buildings.</summary>
        private List<CardAction> ShortActions(Advice advice)
        {
            return DismissesNew(advice, Actions(advice, true)).OrderBy(a => a.Rank).ToList();
        }

        /// <summary>The same buttons; for a problem with the NEW chip, a click on one also takes the chip away.</summary>
        private List<CardAction> DismissesNew(Advice advice, List<CardAction> actions)
        {
            return !IsNewCard(advice) ? actions : actions.Select(a => new CardAction(a.Label, () =>
            {
                host.DismissNewChip(WhatsNew.ChipBusAdvice);
                a.OnClick();
            }, a.Active, a.Tooltip, a.Rank)).ToList();
        }

        private float ButtonWidth(CardAction action, float room)
        {
            return Mathf.Min(Mathf.Max(MeasureWidth("<b>" + action.Label + "</b>", 30) + 60f, 150f), room);
        }

        /// <summary>A button as wide as its label. Returns its width.</summary>
        private float ActionButton(RectTransform parent, CardAction action, float x, float y, float height, float room, bool primary)
        {
            float w = ButtonWidth(action, room);
            Image button = MakeButton(parent, action.Label, x, y, w, height, 30, action.OnClick, primary || action.Active);
            if (!string.IsNullOrEmpty(action.Tooltip))
            {
                SGModUIResources.SetTooltip(button, action.Tooltip);
            }
            return w;
        }

        /// <summary>The lines of the open proposal of a problem. Empty when it is closed.</summary>
        private IReadOnlyList<string> PlanLinesOf(Advice advice)
        {
            return IsPlanOpen(advice) ? host.Plans.Lines(advice.Service.Value, advice.Plan) : Array.Empty<string>();
        }

        private const float PlanTextWidth = RowWidth - 64f;

        private static string PlanText(IReadOnlyList<string> lines, int i) => i == 0 ? "<b>" + lines[i] + "</b>" : lines[i];

        /// <summary>The height of one line of a proposal. A long one (the loan, and more in some languages) wraps: it does not shrink.</summary>
        private float PlanLine(string text) => Mathf.Max(Mathf.Ceil(PlanLineHeight * TextScale), Measure(text, PlanTextWidth, PlanLineSize));

        private float PlanHeight(IReadOnlyList<string> lines)
        {
            return lines.Count > 0 ? 26f + Enumerable.Range(0, lines.Count).Sum(i => PlanLine(PlanText(lines, i))) : 0f;
        }

        /// <summary>The open proposal, under a problem that ends at <paramref name="y"/>. Nothing without lines.</summary>
        private void PlanBlock(RectTransform parent, float y, IReadOnlyList<string> lines)
        {
            if (lines.Count == 0)
            {
                return;
            }

            _ = RoundedBox(parent, 12f, y + 6f, RowWidth - 24f, PlanHeight(lines) - 14f, Palette.ButtonBackground, CornerRadius);
            float top = y + 12f;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = PlanText(lines, i);
                float height = PlanLine(line);
                _ = Para(parent, line, 32f, top, PlanTextWidth, PlanLineSize, height);
                top += height;
            }
        }

        /// <summary>One button of a card: its label, what it does, and whether it is on.</summary>
        private readonly struct CardAction
        {
            public CardAction(string label, Action onClick, bool active, string tooltip = null, int rank = 0)
            {
                Label = label;
                OnClick = onClick;
                Active = active;
                Tooltip = tooltip;
                Rank = rank;
            }

            public string Label { get; }
            public Action OnClick { get; }
            public bool Active { get; }
            public string Tooltip { get; }

            /// <summary>The order in a problem that is not open: the lowest goes first. A full card keeps its own order.</summary>
            public int Rank { get; }
        }

        private const int RankPlan = 0, RankMap = 1, RankGoal = 2, RankGo = 3, RankView = 4;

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
                list.Add(new CardAction(focused ? host.Text.Get(TextKeys.FocusCardOff) : label, () => { RevealCard(advice.Id); host.ShowPlaces(advice); }, focused, placesTip, RankMap));
            }

            // 2.3.0 §8.2: the game's own lane editor button, isolated here. It appears only when the game has the button.
            if (withPlaces && advice.Guide?.Kind == GuideKind.Lanes)
            {
                AddLaneEditorAction(advice, list);
            }

            if (advice.CityGoal != null)
            {
                string goal = advice.CityGoal;
                list.Add(new CardAction(host.Text.Get(TextKeys.ActionCityGoal), () => OpenCityGoal(goal), false, null, RankGoal));
            }

            if (advice.Plan != null)
            {
                bool open = IsPlanOpen(advice);
                list.Add(new CardAction(open ? host.Plans.HideButton : host.Plans.ShowButton, () => { RevealCard(advice.Id); host.TogglePlan(advice); }, open, null, RankPlan));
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
                }, false, null, RankView));
                if (advice.Group.Buildings.Count == 1)
                {
                    int lot = advice.Group.Buildings[0].Snapshot.LotIndex;
                    list.Add(new CardAction(host.Text.Get(TextKeys.ActionGo), () => host.Select(lot, true), false, null, RankGo));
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
                }, open, null, RankView));
            }
            return list;
        }

        private const int HomeRowLimit = 5;   // Homes of an opened card; the rest is "and N more"

        /// <summary>The key under which the open list of homes of a card is remembered.</summary>
        private static string HomesKey(Advice advice) => "homes:" + advice.Id;

        private static bool laneEditorFailed;   // Logged once

        /// <summary>2.3.0 §8.2: adds the button that opens the game's lane editor. A failure is logged once and the card stays as it was.</summary>
        private void AddLaneEditorAction(Advice advice, List<CardAction> list)
        {
            try
            {
                if (!CityAdvisor.src.Game.ToolOpener.CanOpenLaneEditor())
                {
                    return;
                }
                string tool = host.GameText("laneeditor") ?? "Edit Lane Connections";
                list.Add(new CardAction(host.Text.Get(TextKeys.ActionOpenTool), () =>
                {
                    try
                    {
                        RevealCard(advice.Id);
                        if (host.FocusedCard != advice.Id)
                        {
                            host.ShowPlaces(advice);   // Chooses the card, as the map button does. A second call would take it off (it toggles)
                        }
                        CityAdvisor.src.Game.ToolOpener.OpenLaneEditor();
                    }
                    catch (Exception e)
                    {
                        LaneEditorFailed(e);
                    }
                }, false, tool, RankMap));
            }
            catch (Exception e)
            {
                LaneEditorFailed(e);   // The card stays without the button
            }
        }

        private static void LaneEditorFailed(Exception e)
        {
            if (!laneEditorFailed)
            {
                laneEditorFailed = true;
                Debug.LogWarning("City Advisor: the game's lane editor could not be opened: " + e.Message);
            }
        }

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
            bool busNew = !inCity && IsNewCard(advice);
            List<CardAction> actions = Actions(advice, !inCity, !inCity);
            if (busNew)
            {
                actions = DismissesNew(advice, actions);
            }
            float width = actions.Count > 0 ? RowWidth - 330f : RowWidth - 56f;
            string title = "<b>" + TitleWithStar(advice) + "</b>";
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

            IReadOnlyList<string> lines = PlanLinesOf(advice);
            float extra = PlanHeight(lines);

            RectTransform row = SGModUIResources.AddRow(listRows, body + 10f + extra);
            if (!inCity && advice.Id != null)
            {
                cardRows[advice.Id] = row;
            }
            // 2.0.0: a click on the open card closes it. In City mode the row above opens and closes it: the card has no click.
            bool chosen = !inCity && host.SelectedProblem == advice.Id;
            // The problem to start with: the tint of a chosen row, a bar in the colour of the buttons and a small chip. It does not look like a button.
            bool start = first && !advice.IsUnaffordable && !inCity;
            RectTransform r = BarRow(row, 0f, RowWidth, body + extra, chosen || start ? Palette.SelectedRow : Palette.RowBackground,
                start ? Palette.ActiveButton : Palette.ForSeverity(advice.Severity), inCity ? null : () => ToggleCard(advice));
            float titleX = 28f;
            if (start)
            {
                Image chip = RoundedBox(r, titleX, 8f, 120f, 36f, Palette.ActiveButton, 18f);
                _ = Text((RectTransform)chip.transform, "<b>" + host.Text.Get(TextKeys.CardFirst) + "</b>", 0, 0, 120, 36, 26, TMPro.TextAlignmentOptions.Center).color = Palette.InkOnActive;
                titleX += 132f;
            }
            titleX = Chips(r, advice, titleX, 8f, busNew);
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

            PlanBlock(r, body, lines);
            OpenedRows(advice, texts, inCity);
        }

        /// <summary>The rows under a problem: its buildings and its homes, each list when its button opened it.</summary>
        private void OpenedRows(Advice advice, ProblemTexts texts, bool inCity = false)
        {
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

        /// <summary>The small "NEW" chip (ActiveButton, dark text) of a new function. 110 wide, 36 high.</summary>
        internal static void NewChip(RectTransform parent, float x, float y, string label)
        {
            Image chip = RoundedBox(parent, x, y, NewChipWidth, 36f, Palette.ActiveButton, 18f);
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

        // ---------- Buildings list ----------

        /// <summary>
        /// 2.6.0 D: the parks from the lowest score to the highest: the score, the size, the two improvements that give the most points
        /// and "Go". A park is never a problem. A park without an exact score shows no improvement. Then the residents with no park near.
        /// </summary>
        private void FillParks(Nature.ParkSummary summary)
        {
            IReadOnlyList<Nature.ParkCard> cards = summary?.Parks ?? Array.Empty<Nature.ParkCard>();
            IReadOnlyList<Nature.ParkRowModel> rows = Nature.ParkListModel.Rows(cards);
            string average = summary != null && summary.Average.HasValue ? summary.Average.Value.ToString() : "\u2026";

            RectTransform title = SGModUIResources.AddRow(listRows, 56);
            _ = Text(title, "<b>" + host.Text.Get(Nature.ParkKeys.Title, rows.Count) + "</b>",
                (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 46, 30);

            // CD3g: the average is the big number, with its name and a short note (the boceto).
            RectTransform avg = SGModUIResources.AddRow(listRows, 120);
            TMPro.TextMeshProUGUI big = Text(avg, "<b>" + average + "</b>", BuildingsSide, 6f, 150, 100, 64, TMPro.TextAlignmentOptions.Center);
            // CD3m: the average has the colour of its score (green, amber or red), as the rows do.
            if (summary != null && summary.Average.HasValue)
            {
                big.color = InkOfLevel(Nature.ParkRules.Level(summary.Average.Value));
            }
            _ = Text(avg, "<b>" + host.Text.Get(Nature.ParkKeys.AverageLabel) + "</b>\n" + Muted(host.Text.Get(Nature.ParkKeys.AverageNote)),
                BuildingsSide + 160f, 6f, (int)RowWidth - (int)BuildingsSide - 200, 110, 26);

            if (rows.Count == 0)
            {
                RectTransform none = SGModUIResources.AddRow(listRows, 56);
                _ = Text(none, Muted(host.Text.Get(Nature.ParkKeys.None)), (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 44, 26);
            }

            // CD3g: the rows from the lowest score; a page of parks, then "Show more" (as the buildings list).
            List<Nature.ParkRowModel> ordered = rows.OrderBy(row => row.Score).ToList();
            if (ordered.Count > 0)
            {
                RectTransform order = SGModUIResources.AddRow(listRows, 56);
                _ = Text(order, "<b>" + host.Text.Get(Nature.ParkKeys.ListOrder) + "</b>", (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 46, 30);
            }
            int hidden = ordered.Count - Math.Min(parkLimit, ordered.Count);
            foreach (Nature.ParkRowModel r in ordered.Take(parkLimit))
            {
                Nature.ParkCard card = cards.First(c => c.Number == r.Number);
                bool showGains = card.Exact && card.Gains.Count > 0;
                RectTransform row = SGModUIResources.AddRow(listRows, showGains ? 100 : 66);
                Image chip = Box(row, 0f, 8f, 64f, 40f, Palette.ChipOf(r.Level));
                chip.preserveAspect = false;
                TMPro.TextMeshProUGUI score = Text((RectTransform)chip.transform, "<b>" + (r.Exact ? r.Score.ToString() : "\u2026") + "</b>",
                    0f, 0f, 64, 40, 28, TMPro.TextAlignmentOptions.Center);
                score.color = Palette.ChipInkOf(r.Level);

                string head = host.Text.Get(Nature.ParkKeys.Row, r.Number, r.Exact ? r.Score.ToString() : "\u2026", r.AreaM2);
                string text = showGains
                    ? head + "\n" + string.Join("   ", card.Gains.Take(2).Select(g => host.Text.Get(Nature.ParkKeys.Gain,
                        host.Text.Get(Nature.ParkKeys.WorkKey(g.Work)), g.Points)))
                    : head;
                _ = Text(row, text, 80f, 4f, (int)RowWidth - 80 - 130, showGains ? 88 : 56, 26);

                // CD3g: the score bar, in the colour of the score (no bar without an exact score). Its length is the score out of 100.
                // CD3m: a faint track of the full length, then the bar: the rest of the way to 100 shows. Close to the text, inside the row.
                if (card.Exact)
                {
                    float trackWidth = RowWidth - 80f - 150f;
                    float barY = showGains ? 80f : 50f;
                    _ = Box(row, 80f, barY, trackWidth, 8f, Palette.Track);
                    _ = Box(row, 80f, barY, trackWidth * Mathf.Clamp(r.Score, 0, 100) / 100f, 8f, Palette.ChipOf(r.Level));
                }

                float px = card.Park.X, py = card.Park.Y, pz = card.Park.Z;
                _ = MakeButton(row, host.Text.Get(TextKeys.ActionGo), RowWidth - 120f, 8f, 110f, 40f, 26,
                    () => host.ShowStop(new MapPoint(px, py, pz)), false);
            }
            if (hidden > 0)
            {
                // CD3g: a button, as "Show more" in the buildings list. It adds a page of parks.
                RectTransform more = SGModUIResources.AddRow(listRows, 70f);
                _ = MakeButton(more, host.Text.Get(TextKeys.PanelShowMore, Math.Min(hidden, Nature.ParkListModel.FirstRows), hidden),
                    (RowWidth + BuildingsSide - 600f) / 2f, 6f, 600f, 56f, 30,
                    () => { parkLimit = parkLimit + Nature.ParkListModel.FirstRows; Refresh(); }, false);
            }

            Nature.ParkGap gap = summary?.Gap;
            if (gap != null && gap.Residents > 0)
            {
                RectTransform gapTitle = SGModUIResources.AddRow(listRows, 56);
                _ = Text(gapTitle, "<b>" + host.Text.Get(Nature.ParkKeys.GapTitle) + "</b>", (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 46, 30);
                RectTransform gapRow = SGModUIResources.AddRow(listRows, 92);
                // CD3h: the "P" disc of the boceto, then the text.
                Image disc = Box(gapRow, BuildingsSide, 22f, 40f, 40f, Palette.ChipOf(Severity.Ok), null, UiSprites.Disc);
                TMPro.TextMeshProUGUI letter = Text((RectTransform)disc.transform, "<b>P</b>", 0f, 0f, 40, 40, 26, TMPro.TextAlignmentOptions.Center);
                letter.color = Palette.ChipInkOf(Severity.Ok);
                _ = Text(gapRow, host.Text.Get(Nature.ParkKeys.Gap, gap.Residents), BuildingsSide + 52f, 6, (int)RowWidth - (int)BuildingsSide - 272, 80, 26);
                float gx = gap.X, gy = gap.Y, gz = gap.Z;
                _ = MakeButton(gapRow, host.Text.Get(CityAdvisor.src.Core.Zoning.LotCheckKeys.ZoneShow), RowWidth - 212f, 22f, 200f, 44f, 28,
                    () => host.ShowStop(new MapPoint(gx, gy, gz)), false);
            }

            // CD3g: the footnote of the boceto: the points are for today's visits.
            RectTransform foot = SGModUIResources.AddRow(listRows, 64);
            _ = Text(foot, Muted(host.Text.Get(Nature.ParkKeys.Footnote)), (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 56, 24);
        }

        /// <summary>CD3m: the text colour of a level, the same three as the chips.</summary>
        private static Color InkOfLevel(Severity level) =>
            level == Severity.Ok ? Palette.InkGreen : level == Severity.Warning ? Palette.InkAmber : Palette.InkRed;

        /// <summary>2.7.0 I2: the one text of a private school, in the panel's row and in the map's hover card.</summary>
        internal static string PrivateText(IPanelHost host, PrivateSchool s)
        {
            string kind = host.Text.Get(s.Kind == ServiceKind.Elementary ? TextKeys.KindElementary : TextKeys.KindHighSchool);
            string name = string.IsNullOrEmpty(s.Name) ? kind : s.Name;
            if (!s.Built)
            {
                return s.PupilsMissing > 0
                    ? host.Text.Get(TextKeys.PrivateWaiting, name, s.PupilsMissing)
                    : host.Text.Get(TextKeys.PrivateWaitingOther, name);
            }
            string mode = host.Text.Get(s.Mode == PrivateSchoolMode.Taxed ? TextKeys.PrivateMode0
                : s.Mode == PrivateSchoolMode.TaxExempt ? TextKeys.PrivateMode1 : TextKeys.PrivateMode2);
            return host.Text.Get(TextKeys.PrivateRow, name, Rounding.Whole(s.Pupils), Rounding.Whole(s.Places), mode,
                Rounding.Whole(s.Quality), host.Money(s.Monthly));
        }

        /// <summary>
        /// 2.1.0: the private schools of the base game, with the Education filter only. The share is
        /// private pupils over private plus public primary and high school users.
        /// 2.7.0: a "Go" button on each row, built or not. It only moves the camera; it does not pick a building.
        /// </summary>
        private void FillPrivateSchools(IReadOnlyList<PrivateSchool> schools, IReadOnlyList<BuildingReport> buildings)
        {
            if (schools == null || !host.Filter.Contains(Category.Education))
            {
                return;
            }

            List<PrivateSchool> list = schools.Where(s => s.Kind == ServiceKind.Elementary || s.Kind == ServiceKind.HighSchool)
                .OrderByDescending(s => s.Pupils).ToList();
            if (list.Count == 0)
            {
                return;
            }

            const int limit = 40;   // A large city draws a page of rows, like the buildings
            double privatePupils = list.Where(s => s.Built).Sum(s => (double)s.Pupils);
            double publicPupils = (buildings ?? Array.Empty<BuildingReport>())
                .Where(b => b.Snapshot.Kind == ServiceKind.Elementary || b.Snapshot.Kind == ServiceKind.HighSchool)
                .Sum(b => (double)b.Snapshot.Users);
            int share = PrivateSchool.SharePercent(privatePupils, publicPupils);
            double collects = list.Where(s => s.Monthly > 0f).Sum(s => (double)s.Monthly);
            double pays = list.Where(s => s.Monthly < 0f).Sum(s => -(double)s.Monthly);

            RectTransform title = SGModUIResources.AddRow(listRows, 56);
            _ = Text(title, "<b>" + host.Text.Get(TextKeys.PrivateTitle, list.Count) + "</b>", (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 46, 30);
            RectTransform note = SGModUIResources.AddRow(listRows, 56);
            _ = Text(note, Muted(host.Text.Get(TextKeys.PrivateNote, Rounding.Whole((float)privatePupils), share,
                host.Money((float)collects), host.Money((float)pays))), (int)BuildingsSide, 4, (int)RowWidth - (int)BuildingsSide - 40, 48, 26);
            foreach (PrivateSchool s in list.Take(limit))
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 52);
                string text = PrivateText(host, s);
                // 2.7.0: the text stops before the "Go" button. The camera moves to the school, built or not: its lot already exists.
                _ = Text(row, text, (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 130, 44, 26);
                float sx = s.X, sy = s.Y, sz = s.Z;
                _ = MakeButton(row, host.Text.Get(TextKeys.ActionGo), RowWidth - 120f, 6f, 110f, 40f, 26,
                    () => host.ShowStop(new MapPoint(sx, sy, sz)), false);
            }
        }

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
                object monthly = b.MonthlyCost.HasValue ? host.Money(b.MonthlyCost.Value) : (object)"\u2014";
                _ = Text(row, host.Text.Get(TextKeys.OtherModsRow, b.TypeName ?? host.Text.Get("cityadvisor.card.building"), b.Workers, monthly),
                    (int)BuildingsSide, 6, (int)RowWidth - (int)BuildingsSide - 40, 44, 26);
            }
        }

        private void FillBuildings(IReadOnlyList<BuildingReport> buildings, ProblemTexts texts)
        {
            if (host.Filter.Contains(Category.Transport))
            {
                LineLegend();
                FerryLegend();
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
            RectTransform h = (RectTransform)RoundedBox(head, indent, 0f, RowWidth - indent, headHeight, Palette.RowBackground, CornerRadius).transform;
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
                RectTransform row = SGModUIResources.AddRow(listRows, 106f);
                bool chosen = host.HighlightLine == line.Id;
                int id = line.Id;
                Color colour = new(line.R, line.G, line.B, 1f);
                RectTransform r = BarRow(row, 0f, RowWidth, 100f, chosen ? Palette.SelectedRow : Palette.RowBackground, chosen ? colour : null, () => host.FocusLine(id));
                if (chosen)
                {
                    _ = Box(r, RowWidth - 44f, 18f, 28f, 28f, Palette.ActiveButton, null, UiSprites.Check);
                }
                _ = Box(r, 14f, 16f, 32f, 32f, Palette.InkOnChip, null, UiSprites.Disc);
                _ = Box(r, 18f, 20f, 24f, 24f, colour, null, UiSprites.Disc);
                _ = Text(r, "<b>" + host.Text.Get(TextKeys.LegendLine, line.Number) + "</b>", 58, 10, 190, 44, 31);
                TransitLineStats st = line.Stats;
                // 1.6.0 §1.9.3: while the game warms up, the riders and the cost per rider are "…"; buses, stops and km are real.
                bool warmingUp = host.Report?.Overview?.WarmingUp == true;
                string numbers = st == null
                    ? Muted(host.Text.Get(TextKeys.LegendNoStats))
                    : host.Text.Get(TextKeys.LegendNumbers, warmingUp ? "…" : st.Users, st.Assigned, st.Optimal, st.Stops,
                        (st.LengthMeters / 1000f).ToString("0.0", host.Text.Culture), warmingUp ? "…" : st.Users > 0 ? host.Money(st.CostPerCommuter) : "–");
                if (st != null && st.MissingBuses > 0)
                {
                    numbers = Amber(numbers);
                }
                _ = Text(r, numbers, 250, 12, (int)RowWidth - (chosen ? 310 : 270), 42, 28);
                if (st != null && !warmingUp)
                {
                    _ = Text(r, LineMoney(st), 250, 54, (int)RowWidth - (chosen ? 310 : 270), 40, 26);
                }
                SGModUIResources.SetTooltip(r.parent, host.Text.Get(TextKeys.LegendRowTooltip));
            }

            // 1.6.0 style: with 2 lines or more, one row with the totals of the lines that have numbers.
            if (lines.Count >= 2 && host.Report?.Overview?.WarmingUp != true)
            {
                List<TransitLineStats> withStats = lines.Where(l => l.Stats != null).Select(l => l.Stats).ToList();
                if (withStats.Count >= 2)
                {
                    float tickets = withStats.Sum(s => s.Tickets);
                    float cost = withStats.Sum(s => s.TotalCost);
                    RectTransform total = SGModUIResources.AddRow(listRows, 52f);
                    _ = Text(total, host.Text.Get(TextKeys.LegendMoneyTotal, host.Money(tickets), host.Money(cost),
                        Balance(tickets - cost)), 10, 8, (int)RowWidth - 20, 40, 27);
                }
            }
        }

        /// <summary>
        /// The other-mod lines, one group per kind (ferries, cable cars, other lines), with the same rows: a click shows the line on the map.
        /// A group with no line is not drawn. Nothing without that mod (2.5.1).
        /// </summary>
        private void FerryLegend()
        {
            IReadOnlyList<OutsideLine> ferries = host.Ferries;
            if (ferries == null || ferries.Count == 0)
            {
                return;
            }

            foreach (TransitMode kind in new[] { TransitMode.Ferry, TransitMode.CableCar, TransitMode.OtherLine })
            {
                List<OutsideLine> group = ferries.Where(f => f.Shape.Mode == kind).ToList();
                if (group.Count > 0)
                {
                    FerryGroup(kind, group);
                }
            }
        }

        private void FerryGroup(TransitMode kind, List<OutsideLine> group)
        {
            LineWords words = FerryText.WordsOf(kind);
            RectTransform head = SGModUIResources.AddRow(listRows, 52f);
            TMPro.TextMeshProUGUI title = Text(head, "<b>" + host.Text.Get(words.Title, group.Count) + "</b>", 10, 8, 520, 44, 31);
            float helpX = 10f + Mathf.Min(title.GetPreferredValues(title.text, 10000f, 0f).x, 520f) + 14f;
            Help(head, "ferries" + kind, words.Help, helpX, 10f, helpX, HelpSize);
            if (group.Any(f => f.Shape.Id == host.HighlightLine))
            {
                int chosenId = host.HighlightLine;
                _ = MakeButton(head, host.Text.Get(TextKeys.LegendShowAll), RowWidth - 310f, 4f, 300f, 44f, 27, () => host.FocusLine(chosenId), false);
            }

            foreach (OutsideLine ferry in group)
            {
                int id = ferry.Shape.Id;
                bool chosen = host.HighlightLine == id;
                bool reason = host.FerryText.Reason(ferry) != null;
                Color colour = new(ferry.Shape.R, ferry.Shape.G, ferry.Shape.B, 1f);
                RectTransform row = SGModUIResources.AddRow(listRows, reason ? 186f : 146f);
                RectTransform r = BarRow(row, 0f, RowWidth, reason ? 180f : 140f, chosen ? Palette.SelectedRow : Palette.RowBackground, chosen ? colour : null, () => host.FocusLine(id));
                int width = (int)RowWidth - (chosen ? 118 : 78);
                if (chosen)
                {
                    _ = Box(r, RowWidth - 44f, 18f, 28f, 28f, Palette.ActiveButton, null, UiSprites.Check);
                }
                _ = Box(r, 14f, 16f, 32f, 32f, Palette.InkOnChip, null, UiSprites.Disc);
                _ = Box(r, 18f, 20f, 24f, 24f, colour, null, UiSprites.Disc);
                // The name has a row of its own: the player can write a long one.
                _ = Text(r, "<b>" + host.FerryText.Name(ferry) + "</b>", 58, 10, width, 44, 31);
                string numbers = host.FerryText.Numbers(ferry);
                _ = Text(r, FerryText.NeedsAction(ferry) ? Amber(numbers) : numbers, 58, 52, width, 42, 28);
                _ = Text(r, Muted(host.FerryText.TimesAndMoney(ferry)), 58, 94, width, 40, 26);
                if (reason)
                {
                    _ = Text(r, Muted(host.FerryText.Reason(ferry)), 58, 134, width, 40, 26);
                }
                SGModUIResources.SetTooltip(r.parent, host.Text.Get(TextKeys.LegendRowTooltip));
                if (chosen)
                {
                    StopRows(ferry);
                }
            }
        }

        /// <summary>2.5.1: the stops of the chosen line, one row of 48 each. A click moves the camera to the stop.</summary>
        private void StopRows(OutsideLine ferry)
        {
            for (int i = 0; i < ferry.Stops.Count; i++)
            {
                OutsideStop stop = ferry.Stops[i];
                MapPoint at = stop.At;
                RectTransform row = SGModUIResources.AddRow(listRows, 48f);
                RectTransform r = BarRow(row, 58f, RowWidth - 58f, 44f, Palette.RowBackground, null, () => host.ShowStop(at));
                string label = host.FerryText.StopRow(ferry, stop, i);
                _ = Text(r, stop.Connected == false ? Amber(label) : label, 10, 6, (int)RowWidth - 78, 36, 26);
            }
        }

        /// <summary>The money line of one bus line: tickets, cost and balance, or the free-ticket text.</summary>
        private string LineMoney(TransitLineStats st)
        {
            if (st.FreeTickets)
            {
                return host.Text.Get(TextKeys.LegendMoneyFree, host.Money(st.TotalCost), host.Money(st.TicketsIfPaid));
            }
            string text = host.Text.Get(TextKeys.LegendMoney, host.Money(st.Tickets), host.Money(st.TotalCost), Balance(st.Balance));
            if (st.RidersMissing > 0)
            {
                text += " · " + host.Text.Get(TextKeys.LegendMoneyNeed, st.RidersMissing);
            }
            return text;
        }

        /// <summary>A balance in green when it is 0 or more, in red when it is negative.</summary>
        private string Balance(float value)
        {
            return Colored(host.Money(value), value >= 0f ? Palette.InkGreen : Palette.InkRed);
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
                _ = Ui.IconDisc(r, 10f, middle - 26f, 52f, statusColor, category, Palette.IconOnDisc(b.Category, b.Snapshot.Kind));
            }
            else
            {
                Sprite picture = host.BuildingIcon(b.Snapshot.NativeType);
                if (picture != null)
                {
                    _ = Box(r, 17f, middle - 19f, 38f, 38f, Color.white, null, picture);
                }
                else
                {
                    _ = Box(r, 22f, middle - 14f, 28f, 28f, Palette.ForBuilding(b.Category, b.Snapshot.Kind), null, UiSprites.Disc);
                }
            }
            // Columns: name | usage bar | % | status | Go. Long texts are cut with an ellipsis, never mid-word.
            _ = Text(r, texts.BuildingName(b), 76, middle - 23f, 410, 46, 33);
            // 2.7.0: a closed building says "No service": its bar is shorter, so the words fit in every language.
            float barWidth = b.IsOpen ? 240f : 150f;
            float chipLeft = 500f + barWidth + 20f;
            _ = RoundedBox(r, 500f, middle - 6f, barWidth, 12f, Palette.Track, 6f);
            if (b.Usage > 0f)
            {
                _ = RoundedBox(r, 500f, middle - 6f, Mathf.Max(12f, barWidth * Mathf.Clamp01(b.Usage)), 12f, statusColor, 6f);
            }
            string chip = b.IsOpen ? texts.Chip(b) + " " + host.Insight.Arrow(b.Snapshot.Trend) : texts.Chip(b);
            _ = Text(r, chip.TrimEnd(), chipLeft, middle - 23f, (int)(870f - chipLeft), 46, 33);
            if (full)
            {
                _ = Text(r, Tag(b, texts), 880, middle - 20f, 200, 40, 29);
            }

            // "Go" flies the camera there, in both the building list and the problem sub-rows.
            _ = MakeButton(r, host.Text.Get(TextKeys.ActionGo), RowWidth - left - 130f, middle - 26f, 110f, 52f, 31,
                () => host.Select(b.Snapshot.LotIndex, true), false);
        }

        // ---------- Detail box ----------

        /// <summary>A text that wraps at a width, keeps its size, and ends with "…" when its height is cut.</summary>
        private static void Wrapped(RectTransform parent, string s, float x, float y, float width, int size, float height)
        {
            TMPro.TextMeshProUGUI label = Text(parent, s, x, Mathf.Floor(y), (int)width, Mathf.CeilToInt(height), size, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = Scaled(size);
        }

        private void FillDetail(CityReport report, ProblemTexts texts)
        {
            if (cityMode)
            {
                return;
            }

            if (detailHeight <= 0f)
            {
                return;
            }

            BuildingReport b = Find(report, host.SelectedLot);
            if (b == null)
            {
                _ = Text(detail, Muted(host.Text.Get(TextKeys.DetailEmpty)), (int)BuildingsSide, 8, (int)Width - 60, 40, 29);
                return;
            }

            Image inner = BorderedBox(detail, 0f, 0f, Width, detailHeight, Palette.RowBackground, Palette.Border);
            RectTransform box = NewContainer(inner.transform, -BorderWidth, -BorderWidth, Width, detailHeight);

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
            string fix = texts.Fix(b);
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
                : texts.Status(b);
            Color chipColour = severity == Severity.Info ? Palette.InkBlue : Palette.ChipOf(severity);
            Image chip = RoundedBox(box, x, 14f, 100f, 44f, chipColour, 22f);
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
            Image border = RoundedBox(content, 0f, 0f, HelpWidth, 100f, Palette.ActiveButton, CornerRadius);
            border.raycastTarget = true;
            helpCard = (RectTransform)border.transform;
            Image sheet = RoundedBox(helpCard, 3f, 3f, HelpWidth - 6f, 94f, Palette.RowBackground, CornerRadius - 3f);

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

        // ---------- Gauges of the services ----------

        /// <summary>What a gauge shows: the share of its line, the colour of the state, and the value under the name.</summary>
        private readonly struct GaugeValue
        {
            public GaugeValue(float share, Color state, string text, bool known = true)
            {
                Share = share;
                State = state;
                Text = text;
                Known = known;
            }

            public float Share { get; }
            public Color State { get; }
            public string Text { get; }

            /// <summary>False: no buildings, or the city is not read yet. The gauge has no number of problems then.</summary>
            public bool Known { get; }
        }

        /// <summary>One service: its gauge, its name and its use. A click adds it to the filter or takes it out. The rest of its data is in the tooltip.</summary>
        private void GaugeCell(CategorySummary c, float x, float y, PanelZones zones, IReadOnlyCollection<Category> filter, ProblemTexts texts)
        {
            const float w = PanelLayout.GaugeCellWidth;
            void Click()
            {
                scrollToTop = true;
                host.ToggleFilter(c.Category);
            }

            // Chosen: a filled box with a copper border. The content keeps the coordinates of the cell in both looks.
            Image hit;
            RectTransform r;
            if (filter.Contains(c.Category))
            {
                const float border = 3f;
                hit = BorderedBox(top, x, y, w, zones.CellHeight, Palette.SelectedRow, Palette.Accent, Click, border);
                r = NewContainer(hit.transform, -border, -border, w, zones.CellHeight);
            }
            else
            {
                hit = Box(top, x, y, w, zones.CellHeight, Color.clear, Click);
                r = (RectTransform)hit.transform;
            }

            GaugeValue v = GaugeOf(c);
            float size = zones.GaugeSize, gaugeX = (w - size) / 2f, gaugeY = zones.Compact ? 8f : 16f;
            _ = Ui.Gauge(r, gaugeX, gaugeY, size, v.Share, v.State, host.IconFor(c.Category), Palette.IconOnDisc(c.Category, ServiceKind.None));
            float nameY = gaugeY + size + (zones.Compact ? 2f : 6f);
            _ = Text(r, texts.CategoryName(c.Category), 8f, nameY, (int)w - 16, 44, 30, TMPro.TextAlignmentOptions.Center);
            _ = Text(r, "<b>" + v.Text + "</b>", 8f, nameY + 42f, (int)w - 16, 44, 30, TMPro.TextAlignmentOptions.Center);

            // 1.4.2 T1: the count is the cards of the Problems list, so the numbers add up to the "Services" badge.
            (Severity level, int count) = ProblemCounts.Chip(host.Advice, c.Category);
            if (count > 0 && v.Known)
            {
                float d = zones.Compact ? 40f : 48f;
                float badgeX = gaugeX + (size * 0.9f) - (d / 2f), badgeY = gaugeY + (size * 0.12f) - (d / 2f);
                _ = Box(r, badgeX - 3f, badgeY - 3f, d + 6f, d + 6f, Palette.ButtonBackground, null, UiSprites.Disc);
                Image badge = Box(r, badgeX, badgeY, d, d, Palette.ChipOf(level), null, UiSprites.Disc);
                _ = Text(badge.transform, "<b>" + BadgeLabel.Of(count, host.Text.Culture) + "</b>", 0f, 0f, (int)d, (int)d, 26, TMPro.TextAlignmentOptions.Center)
                    .color = Palette.ChipInkOf(level);
            }
            SGModUIResources.SetTooltip(hit, GaugeTip(c, v, level, count, texts));
        }

        private GaugeValue GaugeOf(CategorySummary c)
        {
            GaugeValue none = new(0f, Palette.Track, Muted(host.Text.Get(TextKeys.CardNone)), false);
            GaugeValue reading = new(0f, Palette.Track, "…", false);
            if (c.Category == Category.Nature)
            {
                // The nature near the homes (0 to 100, by residents): green from 50, gold from 35, red below.
                NatureSummary nature = host.Report.Nature;
                if (nature == null || !nature.HasHomes)
                {
                    return none;
                }
                if (host.Report.Overview?.Settling == true)
                {
                    return reading;   // 1.4.0 C5: just after a load the nature comes from empty maps
                }
                Color band = nature.Band == NatureBand.Good ? Palette.InkGreen : nature.Band == NatureBand.Fair ? Palette.InkWatch : Palette.InkRed;
                return new GaugeValue(Mathf.Clamp01(nature.Average / 100f), band,
                    Colored(Rounding.Whole(nature.Average).ToString(host.Text.Culture) + " / 100", band));
            }
            if (c.Count == 0)
            {
                return none;
            }
            if (c.Category.IsUtility() && host.Report.Overview?.WarmingUp == true)
            {
                return reading;   // 1.6.0 §1.9.3: the network share is not real yet
            }
            if (c.Category == Category.Transport)
            {
                float inUse = UsageCalculator.Fleet(c.FleetInUse, c.FleetSize);
                Color fleet = UsageInk(inUse, c.Category);
                return new GaugeValue(inUse, fleet, Colored(c.FleetInUse.ToString(host.Text.Culture) + " / " + c.FleetSize.ToString(host.Text.Culture), fleet));
            }
            if (c.FireCount > 0)
            {
                // 1.7.1: the police (and prisons) first, then the fire stations. The line shows the higher of the two.
                bool both = c.Count > c.FireCount;
                float worst = both ? Mathf.Max(c.Usage, c.FireUsage) : c.FireUsage;
                return new GaugeValue(worst, UsageInk(worst, c.Category),
                    (both ? UsageText(c.Usage, c.Category) + Muted(" · ") : string.Empty) + UsageText(c.FireUsage, c.Category));
            }
            return new GaugeValue(c.Usage, UsageInk(c.Usage, c.Category), UsageText(c.Usage, c.Category));
        }

        private string UsageText(float usage, Category category)
        {
            return Colored(host.Text.Get(TextKeys.CardPercent, Rounding.Whole(usage * 100f)), UsageInk(usage, category));
        }

        /// <summary>The colour of a use in the panel, for lines and texts: the inks of the theme, which read on its surfaces.</summary>
        internal static Color UsageInk(float usage, Category category)
        {
            return UsageScale.LevelOf(usage, true, category) switch
            {
                UsageLevel.Over => Palette.InkRed,
                UsageLevel.Full => Palette.InkAmber,
                UsageLevel.Watch => Palette.InkWatch,
                UsageLevel.Good => Palette.InkGreen,
                UsageLevel.Low => Palette.InkBlue,
                _ => Palette.InkMuted,
            };
        }

        /// <summary>All the data of a service, one per line: buildings, cost, use, problems, and what is full or at risk.</summary>
        private string GaugeTip(CategorySummary c, GaugeValue v, Severity level, int count, ProblemTexts texts)
        {
            List<string> lines = new() { "<b>" + texts.CategoryName(c.Category) + "</b>" };
            if (c.Category != Category.Nature)
            {
                lines.Add(host.Text.Get(TextKeys.TabBuildings, c.Count));
                if (c.Cost > 0f)
                {
                    lines.Add(host.Text.Get(TextKeys.PanelMonthlyCost, host.Money(c.Cost)));
                }
            }
            if (v.Known)
            {
                if (c.FireCount > 0)
                {
                    if (c.Count > c.FireCount)
                    {
                        lines.Add(host.KindName(ServiceKind.Police) + ": " + host.Text.Get(TextKeys.CardUsage, Rounding.Whole(c.Usage * 100f)));
                    }
                    lines.Add(host.KindName(ServiceKind.Fire) + ": " + host.Text.Get(TextKeys.CardUsage, Rounding.Whole(c.FireUsage * 100f)));
                }
                else if (c.Category is not (Category.Nature or Category.Transport))   // The buses have their own line
                {
                    lines.Add(host.Text.Get(c.Category.IsUtility() ? TextKeys.CardNetwork : TextKeys.CardUsage, Rounding.Whole(c.Usage * 100f)));
                }
                if (c.Category != Category.Nature || count > 0)
                {
                    lines.Add(level == Severity.Ok ? host.Text.Get(TextKeys.CardOk)
                        : host.Text.Get(level == Severity.Watch ? TextKeys.PanelHeaderWatch : TextKeys.TabProblems, count));
                }
            }
            if (c.Category == Category.Transport && c.Count > 0)
            {
                lines.Add(host.Text.Get(TextKeys.PanelBuses, c.FleetInUse, c.FleetSize, c.FleetNeeded));
            }
            lines.AddRange(Notes(c));
            return string.Join("\n", lines);
        }

        /// <summary>What a service has to say apart from its use: homes or buildings at risk, the game's alerts, what is full now or soon; the parks.</summary>
        private List<string> Notes(CategorySummary c)
        {
            List<string> notes = new();
            if (c.Category == Category.Nature)
            {
                NatureSummary nature = host.Report.Nature;
                if (nature != null && nature.HasHomes && host.Report.Overview?.Settling != true)
                {
                    notes.Add(host.Text.Get(TextKeys.CardNatureBelow, Rounding.Whole(nature.ShareBelowGood)));
                }
                IReadOnlyList<ParkSnapshot> parks = host.Report.Parks;
                if (parks != null && parks.Count > 0)
                {
                    // Park lots (ServiceType.Park): their number and the monthly cost of the budget line Parks.
                    notes.Add(host.Text.Get(TextKeys.CardParks, parks.Count, host.Money(parks.Sum(p => p.MonthlyCost))));
                }
                return notes;
            }
            if (c.Count == 0)
            {
                return notes;
            }
            if (c.HomesAtRisk > 0)
            {
                notes.Add(host.Text.Get(HealthKeys.Counted(TextKeys.CardHomesAtRisk, c.HomesAtRisk), c.HomesAtRisk));
            }
            if (c.AtRisk > 0)
            {
                notes.Add(host.Text.Get(HealthKeys.Counted(TextKeys.CardAtRisk, c.AtRisk), c.AtRisk));
            }
            if (c.GameAlerts > 0)
            {
                notes.Add(host.Text.Get(TextKeys.CardGameAlerts, c.GameAlerts));
            }
            string filling = c.Category.IsUtility() || c.Category == Category.Transport ? string.Empty : host.Insight.Filling(c);
            if (filling.Length > 0)
            {
                notes.Add(filling);
            }
            return notes;
        }

        /// <summary>
        /// The line of what is chosen: the name (and the sub-types), the buildings, their cost, and for one service its notes and its (?).
        /// The tooltip has it in full.
        /// </summary>
        private void ServiceLine(CityReport report, ViewFilter view, IReadOnlyCollection<Category> filter, ProblemTexts texts, ViewTotals totals,
            int buildings, float y, float width)
        {
            CategorySummary only = filter.Count == 1 ? report.Categories.FirstOrDefault(c => c.Category == filter.First()) : null;
            string names = view.HasKindFilter
                ? texts.CategoryName(filter.First()) + " · " + KindNames(view)
                : string.Join(", ", filter.OrderBy(c => c).Select(texts.CategoryName));
            List<string> parts = new() { "<b>" + names + "</b>" };
            bool nature = only?.Category == Category.Nature;
            if (!nature)
            {
                parts.Add(host.Text.Get(TextKeys.TabBuildings, buildings));
                if (totals.Cost > 0f)
                {
                    parts.Add(host.Text.Get(TextKeys.PanelMonthlyCost, host.Money(totals.Cost)));
                }
            }
            if (only != null)
            {
                parts.AddRange(Notes(only));
            }

            // What makes crime, and what lowers it. Where nature comes from, and the game's own overlay.
            string helpKey = nature ? TextKeys.CardNatureHelp : only?.Category == Category.Security && only.AtRisk > 0 ? TextKeys.HelpCrime : null;
            float room = helpKey != null ? width - HelpSize - 12f : width;
            TMPro.TextMeshProUGUI label = Text(top, string.Join(" · ", parts), 0f, y + 6f, (int)room, 42, 30);
            Tooltip(top, 0f, y, room, PanelLayout.BarHeight, string.Join("\n", parts));
            if (helpKey != null)
            {
                float x = DrawnWidth(label, room) + 12f;
                Help(top, nature ? "nature" : "crime.help", helpKey, x, y + 9f, x, HelpSize);
            }
        }

        // ---------- Helpers ----------

        /// <summary>
        /// The status of a building. An open utility without its own problem shows the problem of its network
        /// (e.g. "Water Network at 97 %"): the building is fine, but the city-wide network is not.
        /// </summary>
        private string Tag(BuildingReport b, ProblemTexts texts)
        {
            Advice fleet = FleetProblemOf(b);
            if (fleet != null)
            {
                // 2.1.0: the short status ("Few free buses"). The title of the card did not fit in the column: tiny and cut.
                return Colored(host.Text.Get(ProblemKeys.Status(fleet.Group.Problem)), Palette.ForSeverity(fleet.Severity));
            }

            Advice network = NetworkProblemOf(b);
            return network != null
                ? Colored(host.AdviceTexts.Title(network), Palette.ForSeverity(network.Severity))
                : Colored(texts.Status(b), Palette.ForSeverity(ShownSeverity(b)));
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

        internal static string Amber(string s)
        {
            return Colored(s, Palette.InkAmber);
        }

        internal static string Green(string s)
        {
            return Colored(s, Palette.InkGreen);
        }

        internal static RectTransform NewContainer(Transform parent, float x, float y, float w, float h)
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

        /// <summary>The corner radius of cards and rows (buttons are pills). An inner box has this less the border, so the border has the same width in the corners.</summary>
        internal const float CornerRadius = 16f;

        /// <summary>A box with round corners (nine-slice). The radius is in canvas units, whatever the pixels per unit of the canvas; never more than half the box.</summary>
        internal static Image RoundedBox(Transform parent, float x, float y, float w, float h, Color color, float radius, Action onClick = null)
        {
            Image img = Box(parent, x, y, w, h, color, onClick, UiSprites.Rounded);
            float r = Mathf.Max(1f, Mathf.Min(radius, Mathf.Min(w, h) / 2f));
            img.pixelsPerUnitMultiplier = UiSprites.RoundedRadius / (r * Mathf.Max(0.01f, img.pixelsPerUnit));
            return img;
        }

        /// <summary>The border of every button, card and row (rule R3 of the design review).</summary>
        internal const float BorderWidth = 2f;

        /// <summary>
        /// A box with a border: the outer box has the colour of the border and the click, the inner one the fill. Returns the inner box
        /// (labels, tooltips and repaints go there). It catches the mouse for its tooltip; the click goes up to the outer box.
        /// </summary>
        internal static Image BorderedBox(Transform parent, float x, float y, float w, float h, Color fill, Color border, Action onClick = null,
            float thickness = BorderWidth, float radius = CornerRadius)
        {
            radius = Mathf.Min(radius, Mathf.Min(w, h) / 2f);
            Image outer = RoundedBox(parent, x, y, w, h, border, radius, onClick);
            Image inner = RoundedBox(outer.transform, thickness, thickness, w - (2f * thickness), h - (2f * thickness), fill, radius - thickness);
            inner.raycastTarget = onClick != null;
            return inner;
        }

        /// <summary>
        /// A row of a list: the border, the fill, and with <paramref name="bar"/> a colour bar in place of the left border. Returns a container
        /// with the row's own coordinates (0, 0 is its outer corner).
        /// </summary>
        internal static RectTransform BarRow(Transform parent, float x, float w, float h, Color fill, Color? bar, Action onClick = null)
        {
            // With a bar, the outer box has its colour and the border starts after it: the bar follows the round corners.
            Image outer = RoundedBox(parent, x, 0f, w, h, bar ?? Palette.Border, CornerRadius, onClick);
            float left = bar.HasValue ? SeverityBar : BorderWidth;
            if (bar.HasValue)
            {
                _ = RoundedBox(outer.transform, left, 0f, w - left, h, Palette.Border, CornerRadius);
            }
            _ = RoundedBox(outer.transform, left, BorderWidth, w - left - BorderWidth, h - (2f * BorderWidth), fill, CornerRadius - BorderWidth);
            return NewContainer((RectTransform)outer.transform, 0f, 0f, w, h);
        }

        /// <summary>The "on" look and the main action of a window: a copper pill, dark text, no border. Returns the inner box (see <see cref="BorderedBox"/>).</summary>
        internal static Image PrimaryButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick)
        {
            return LabelledButton(parent, label, x, y, w, h, size, onClick, true);
        }

        /// <summary>The look of every other button: a pill with a border, body ink.</summary>
        internal static Image SecondaryButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick)
        {
            return LabelledButton(parent, label, x, y, w, h, size, onClick, false);
        }

        /// <summary>A switch, a tab or a choice: primary when it is on, secondary when it is off.</summary>
        internal static Image MakeButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick, bool active)
        {
            return active ? PrimaryButton(parent, label, x, y, w, h, size, onClick) : SecondaryButton(parent, label, x, y, w, h, size, onClick);
        }

        private static Image LabelledButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick, bool primary)
        {
            float radius = h / 2f;
            Image bg;
            if (primary)
            {
                // The same two boxes as the other look: what is drawn on the button does not move when it turns on.
                Image pill = RoundedBox(parent, x, y, w, h, Color.white, radius, onClick);
                Ui.Shade(pill, Palette.AccentTop, Palette.AccentBottom);
                bg = Box(pill.transform, BorderWidth, BorderWidth, w - (2f * BorderWidth), h - (2f * BorderWidth), Color.clear);
                bg.raycastTarget = onClick != null;
            }
            else
            {
                bg = BorderedBox(parent, x, y, w, h, Palette.ButtonBackground, Palette.Border, onClick, BorderWidth, radius);
            }
            if (!string.IsNullOrEmpty(label))
            {
                const float pad = BorderWidth + 4f;
                Text(bg.transform, "<b>" + label + "</b>", 4f, 0f, (int)(w - (2f * pad)), (int)(h - (2f * BorderWidth)), size, TMPro.TextAlignmentOptions.Center).color =
                    primary ? Palette.InkOnActive : Palette.Ink;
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

        /// <summary>The width of a text on one line, at a font size (with the text size). Measured, not drawn.</summary>
        private float MeasureWidth(string s, int size)
        {
            _ = Measure(string.Empty, 10000f, size);   // Makes the hidden label and sets its size
            return Mathf.Ceil(measurer.GetPreferredValues(s, 10000f, 0f).x) + 2f;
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
