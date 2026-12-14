using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ServiceFinder.src.UI
{
    /// <summary>
    /// The window: category cards (filters), sub-type chips, two tabs (Problems first), and a detail box
    /// for the selected building. It reads the report through <see cref="IPanelHost"/>.
    /// </summary>
    public sealed class ServicePanel
    {
        // The kit window leaves 48 units on the sides and at the bottom, and 120 at the top (title).
        private const float WindowWidth = 1400f;
        private const float WindowHeight = 1900f;
        private const float Width = WindowWidth - 96f;
        private const float Height = WindowHeight - 168f;

        // Vertical layout inside the content area. The last element must end before Height.
        private const float ChipTop = 566f;     // Sub-type chips (only with a category that has them)
        private const float TabTop = 636f;      // Tabs and the rings button
        private const float ListTop = 712f;
        private const float ListHeight = 500f;
        private const float DetailTop = 1236f;
        private const float DetailHeight = 440f;
        private const float FooterTop = 1684f;

        // With no building selected, the detail is one short line at the foot, and the list takes the rest.
        private const float EmptyDetailHeight = 56f;
        private const float EmptyDetailTop = FooterTop - 64f;

        private const float CardWidth = 311f;
        private const float CardHeight = 210f;
        private const float RowWidth = Width - 56f;   // Space for the scroll bar
        private const float MinTextScale = 0.7f;      // Long translations shrink down to this, then cut
        private const float PlanLineHeight = 38f;     // One line of a proposal

        private const int TabProblems = 0;
        private const int TabBuildings = 1;

        private GameObject window;
        private RectTransform top, listRows, detail;
        private int tab = TabProblems;
        private readonly HashSet<string> expanded = new();
        private IPanelHost host;
        private bool scrollToTop = true;        // Next refresh starts the list at the top (tab, filter, sort, open)
        private float detailTop = DetailTop;
        private float detailHeight = DetailHeight;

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
            scrollToTop = true;
            SGModUIResources kit = SGModUIResources._;
            RectTransform w = kit.CreateWindow(title, WindowWidth, WindowHeight, out RectTransform content, OnWindowClosed);
            window = w.gameObject;
            StyleTitle(w);

            // Right side of the screen, so the map stays visible.
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            _ = Box(content, -20f, -12f, Width + 40f, Height + 24f, Palette.Sheet);
            top = NewContainer(content, 0f, 0f, Width, ListTop);
            ScrollRect list = kit.CreateScrollList(content, 0f, ListTop, Width, ListHeight, out listRows);
            Image listBackground = list.GetComponent<Image>();
            if (listBackground != null)
            {
                listBackground.sprite = null;
                listBackground.color = Palette.ListBackground;
            }

            detail = NewContainer(content, 0f, DetailTop, Width, DetailHeight);
            _ = Text(content, Muted(host.Text.Get(TextKeys.PanelFooter)), 0, FooterTop, (int)Width, 40, 28);
            Button gear = kit.CreateIconButton(content, UiSprites.Gear, Width - 56f, FooterTop - 4f, 56f,
                () => host.OpenSettings(), host.Text.Get(TextKeys.ConfigTooltip));
            Image gearBack = gear.GetComponent<Image>();
            if (gearBack != null)
            {
                gearBack.color = Palette.Ink;   // Dark disc behind the light gear: readable on the light panel
            }
            foreach (Image gearPart in gear.GetComponentsInChildren<Image>(true))
            {
                if (gearPart != gearBack)
                {
                    gearPart.color = Palette.Sheet;
                }
            }
            Refresh();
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
            top = listRows = detail = null;
            tab = TabProblems;
            expanded.Clear();
        }

        /// <summary>Rebuilds all content. The list keeps its scroll position.</summary>
        public void Refresh()
        {
            if (window == null || top == null)
            {
                return;
            }

            ScrollRect scroll = listRows?.GetComponentInParent<ScrollRect>();
            float scrollPos = scroll != null ? scroll.verticalNormalizedPosition : 1f;

            // The detail is one line when nothing is selected; the list grows to use the space.
            bool hasSelection = Find(host.Report, host.SelectedLot) != null;
            detailTop = hasSelection ? DetailTop : EmptyDetailTop;
            detailHeight = hasSelection ? DetailHeight : EmptyDetailHeight;
            if (scroll != null)
            {
                scroll.GetComponent<RectTransform>().sizeDelta = new Vector2(Width, detailTop - ListTop - 12f);
            }
            if (detail != null)
            {
                detail.anchoredPosition = new Vector2(0f, -detailTop);
                detail.sizeDelta = new Vector2(Width, detailHeight);
            }

            Clear(top);
            Clear(listRows);
            Clear(detail);

            CityReport report = host.Report;
            ProblemTexts texts = host.Texts;
            Category? filter = host.Filter;
            ViewFilter view = host.View;

            _ = Text(top, Header(report, view), 0, 0, (int)Width, 52, 38);
            for (int i = 0; i < report.Categories.Count; i++)
            {
                float x = i % 4 * (CardWidth + 20f);
                float y = 64f + (i / 4 * (CardHeight + 16f));
                Card(report.Categories[i], x, y, filter, texts);
            }

            // Line 508: what is shown. Line 566: sub-type chips of the category (only when it has them).
            string filterLine;
            if (filter.HasValue && view.HasKindFilter)
            {
                filterLine = host.Text.Get(TextKeys.ShowingSub, texts.CategoryName(filter.Value), KindNames(view));
            }
            else
            {
                filterLine = filter.HasValue
                    ? host.Text.Get(TextKeys.PanelShowing, texts.CategoryName(filter.Value))
                    : host.Text.Get(TextKeys.PanelShowingAll);
            }
            _ = Text(top, filterLine, 0, 508, filter.HasValue ? (int)Width - 340 : 900, 50, 33);
            if (filter.HasValue)
            {
                _ = MakeButton(top, host.Text.Get(TextKeys.PanelClearFilter), Width - 300f, 506f, 300f, 52f, 30,
                    () => { scrollToTop = true; host.ClearFilter(); }, false);
            }

            IReadOnlyList<ServiceKind> chips = host.ChipKinds;
            if (chips.Count > 0)
            {
                float chipWidth = (Width - (chips.Count - 1) * 12f) / chips.Count;
                for (int i = 0; i < chips.Count; i++)
                {
                    ServiceKind kind = chips[i];
                    Image chip = MakeButton(top, host.KindChip(kind), i * (chipWidth + 12f), ChipTop, chipWidth, 52f, 28,
                        () => { scrollToTop = true; host.ToggleKind(kind); }, host.IsKindChosen(kind));
                    // A colour dot: the building colour of the sub-type, so the chip and the map agree.
                    Image dot = Box((RectTransform)chip.transform, 12f, 14f, 24f, 24f, host.KindColour(kind), null, UiSprites.Disc);
                    // Education levels show their numeral (I, II, III), the same as the map badge.
                    string numeral = MapMarkers.LevelNumeral(kind);
                    if (numeral.Length > 0)
                    {
                        TMPro.TextMeshProUGUI n = Text((RectTransform)dot.transform, "<b>" + numeral + "</b>", 0, 0, 24, 24, 20, TMPro.TextAlignmentOptions.Center);
                        n.color = Palette.InkOnActive;
                    }
                }
            }

            // Tabs: counts come from the same view as the list, so they always match it.
            IReadOnlyList<ServiceCoverage> coverage = view.Coverage(report.Coverage).OrderByDescending(c => c.Demand).ToList();
            IReadOnlyList<ProblemGroup> groups = view.Problems(report.Problems).OrderByDescending(g => g.TotalUsers).ToList();
            IReadOnlyList<BuildingReport> buildings = view.Buildings(report.Buildings);
            _ = MakeButton(top, host.Text.Get(TextKeys.TabProblems, coverage.Count + groups.Count), 0, TabTop, 400, 64, 33,
                () => { tab = TabProblems; scrollToTop = true; Refresh(); }, tab == TabProblems);
            _ = MakeButton(top, host.Text.Get(TextKeys.TabBuildings, buildings.Count), 420, TabTop, 400, 64, 33,
                () => { tab = TabBuildings; scrollToTop = true; Refresh(); }, tab == TabBuildings);
            Image rings = MakeButton(top, host.Text.Get(TextKeys.RingsToggle), Width - 420f, TabTop, 420f, 64f, 33,
                host.ToggleRings, host.ShowRings);
            SGModUIResources.SetTooltip(rings, host.Text.Get(TextKeys.RingsTooltip));

            if (tab == TabProblems)
            {
                FillProblems(coverage, groups, texts);
            }
            else
            {
                FillBuildings(buildings, texts);
            }

            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = scrollToTop ? 1f : scrollPos;   // 1 = top of the list
            }
            scrollToTop = false;
            FillDetail(report, texts);
        }

        private string KindNames(ViewFilter view)
        {
            return string.Join(", ", view.Kinds.Select(k => host.KindName(k)));
        }

        private string Header(CityReport report, ViewFilter view)
        {
            IReadOnlyList<BuildingReport> shown = view.Buildings(report.Buildings);
            int critical = shown.Count(b => b.Diagnosis.Severity == Severity.Critical);
            int warning = shown.Count(b => b.Diagnosis.Severity == Severity.Warning);
            float cost = report.Categories.Sum(c => c.Cost);
            return cost > 0f
                ? host.Text.Get(TextKeys.PanelSummaryCost, shown.Count, critical, warning, host.Money(cost))
                : host.Text.Get(TextKeys.PanelSummary, shown.Count, critical, warning);
        }

        // ---------- Problems tab ----------

        private void FillProblems(IReadOnlyList<ServiceCoverage> coverage, IReadOnlyList<ProblemGroup> groups, ProblemTexts texts)
        {
            // "Do first": the problem that affects the most residents (the first in the sorted list).
            if (coverage.Count > 0 || groups.Count > 0)
            {
                DoFirst(coverage.Count > 0 ? coverage[0] : null, coverage.Count > 0 ? null : groups[0], texts);
            }

            foreach (ServiceCoverage c in coverage)
            {
                CoverageCard(c);
            }

            foreach (ProblemGroup group in groups)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 162);
                Image card = Box(row, 0f, 0f, RowWidth, 152f, Palette.RowBackground);
                RectTransform r = (RectTransform)card.transform;
                _ = Box(r, 0f, 0f, 8f, 152f, Palette.ForSeverity(group.Severity));
                _ = Text(r, "<b>" + texts.Title(group) + "</b>", 28, 10, (int)(RowWidth - 330f), 48, 35);
                _ = Text(r, texts.Cause(group), 28, 60, (int)(RowWidth - 330f), 38, 27);
                _ = Text(r, Green(host.Text.Get(TextKeys.DetailSolution)) + " " + texts.Fix(group), 28, 102, (int)(RowWidth - 330f), 38, 27);

                string key = group.Key;
                bool open = expanded.Contains(key);
                string label = open ? host.Text.Get(TextKeys.ActionHide) : host.Text.Get(TextKeys.ActionView, group.Buildings.Count);
                _ = MakeButton(r, label, RowWidth - 270f, 46f, 250f, 60f, 31, () =>
                {
                    if (!expanded.Remove(key))
                    {
                        _ = expanded.Add(key);
                    }

                    Refresh();
                }, false);

                if (open)
                {
                    foreach (BuildingReport b in group.Buildings.Where(host.View.PassesBuilding))
                    {
                        BuildingRow(b, 78f, false, texts);
                    }
                }
            }

            if (groups.Count == 0 && coverage.Count == 0)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 80);
                _ = Text(row, Green(host.Text.Get(TextKeys.ProblemsNone)), 20, 16, (int)RowWidth - 40, 50, 35);
            }
        }

        /// <summary>The first thing to fix. A coverage card gets its Plan button.</summary>
        private void DoFirst(ServiceCoverage coverage, ProblemGroup group, ProblemTexts texts)
        {
            RectTransform row = SGModUIResources.AddRow(listRows, 120);
            Image card = Box(row, 0f, 0f, RowWidth, 110f, Palette.ActiveButton);
            RectTransform r = (RectTransform)card.transform;
            string title = coverage != null ? host.CoverageTexts.Title(coverage) : texts.Title(group);
            _ = Text(r, "<b>" + host.Text.Get(TextKeys.DoFirst, title) + "</b>", 28, 12, (int)(RowWidth - 330f), 46, 34);
            string sub = coverage != null ? host.CoverageTexts.Cause(coverage) : texts.Cause(group);
            _ = Text(r, sub, 28, 60, (int)(RowWidth - 330f), 36, 26);
            if (coverage != null)
            {
                PlanCard active = host.ActivePlan;
                bool open = active != null && active.Key == coverage.Key;
                _ = MakeButton(r, open ? host.Plans.HideButton : host.Plans.ShowButton, RowWidth - 270f, 26f, 250f, 58f, 31,
                    () => host.TogglePlan(coverage), open);
            }
        }

        /// <summary>Lots without service, or with it too far away: one card with one "Plan" button.</summary>
        private void CoverageCard(ServiceCoverage c)
        {
            CoverageTexts texts = host.CoverageTexts;
            PlanCard plan = host.ActivePlan;
            bool open = plan != null && plan.Key == c.Key;
            float extra = 0f;
            if (open)
            {
                int lines = plan.HasSite ? plan.Lines.Count : 1;
                extra = 26f + lines * PlanLineHeight;
            }

            RectTransform row = SGModUIResources.AddRow(listRows, 162 + extra);
            Image card = Box(row, 0f, 0f, RowWidth, 152f + extra, Palette.RowBackground);
            RectTransform r = (RectTransform)card.transform;
            _ = Box(r, 0f, 0f, 8f, 152f + extra, Palette.ForSeverity(c.Severity));
            _ = Text(r, "<b>" + texts.Title(c) + "</b>", 28, 10, (int)(RowWidth - 330f), 48, 35);
            _ = Text(r, texts.Cause(c), 28, 60, (int)(RowWidth - 330f), 38, 27);
            _ = Text(r, Green(host.Text.Get(TextKeys.DetailSolution)) + " " + texts.Fix(c), 28, 102, (int)(RowWidth - 330f), 38, 27);
            _ = MakeButton(r, open ? host.Plans.HideButton : host.Plans.ShowButton, RowWidth - 270f, 46f, 250f, 60f, 31,
                () => host.TogglePlan(c), open);

            if (open)
            {
                _ = Box(r, 12f, 158f, RowWidth - 24f, extra - 8f, Palette.ListBackground);
                IReadOnlyList<string> lines = plan.HasSite ? plan.Lines : new[] { host.Plans.NoSite };
                for (int i = 0; i < lines.Count; i++)
                {
                    string line = i == 0 ? "<b>" + lines[i] + "</b>" : lines[i];
                    _ = Text(r, line, 28, 170f + (i * PlanLineHeight), (int)RowWidth - 56, (int)PlanLineHeight, 27);
                }
            }
        }

        // ---------- Buildings tab ----------

        private void FillBuildings(IReadOnlyList<BuildingReport> buildings, ProblemTexts texts)
        {
            // Two chip rows at the top of the list: sort, then status. The choice is saved.
            RectTransform controls = SGModUIResources.AddRow(listRows, 150f);
            RectTransform bar = (RectTransform)Box(controls, 0f, 0f, RowWidth, 150f, Color.clear).transform;
            _ = Text(bar, host.Insight.SortLabel, 0, 14, 170, 44, 31);
            _ = Text(bar, host.Insight.FilterLabel, 0, 86, 170, 44, 31);
            for (int i = 0; i < 4; i++)
            {
                BuildingSort sort = (BuildingSort)i;
                _ = MakeButton(bar, host.Insight.SortName(sort), 176f + (i * 270f), 8f, 262f, 56f, 30,
                    () => { scrollToTop = true; host.SetSort(sort); }, host.Sort == sort);
                BuildingFilter status = (BuildingFilter)i;
                _ = MakeButton(bar, host.Insight.FilterName(status), 176f + (i * 270f), 80f, 262f, 56f, 30,
                    () => { scrollToTop = true; host.SetStatusFilter(status); }, host.StatusFilter == status);
            }

            // The view already applied category, sub-types and status: only the order is left.
            foreach (BuildingReport b in BuildingOrder.Apply(buildings, null, host.Sort, BuildingFilter.All))
            {
                BuildingRow(b, 82f, true, texts);
            }
        }

        /// <summary>One building: name, usage bar, value and status. Click selects it.</summary>
        private void BuildingRow(BuildingReport b, float height, bool full, ProblemTexts texts)
        {
            RectTransform row = SGModUIResources.AddRow(listRows, height);
            bool selected = host.SelectedLot == b.Snapshot.LotIndex;
            Image bg = Box(row, 0f, 0f, RowWidth, height - 6f, selected ? Palette.SelectedRow : Palette.RowBackground,
                () => host.Select(b.Snapshot.LotIndex, false));
            RectTransform r = (RectTransform)bg.transform;
            Color statusColor = Palette.UsageBar(b.IsOpen ? b.Level : UsageLevel.Closed);
            float middle = (height - 6f) / 2f;
            // The game's category icon first; the building's own picture only when the category has none.
            Sprite category = host.IconFor(b.Category);
            if (category != null)
            {
                _ = Box(r, 10f, middle - 19f, 38f, 38f, Palette.IconTint(b.Category), null, category);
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
                _ = Text(r, Tag(b, texts), 880, middle - 20f, 220, 40, 29);
            }

            // "Go" flies the camera there, in both the building list and the problem sub-rows.
            _ = MakeButton(r, host.Text.Get(TextKeys.ActionGo), RowWidth - 130f, middle - 26f, 110f, 52f, 31,
                () => host.Select(b.Snapshot.LotIndex, true), false);
        }

        // ---------- Detail box ----------

        private void FillDetail(CityReport report, ProblemTexts texts)
        {
            RectTransform box = (RectTransform)Box(detail, 0f, 0f, Width, detailHeight, Palette.RowBackground).transform;
            BuildingReport b = Find(report, host.SelectedLot);
            if (b == null)
            {
                _ = Text(box, Muted(host.Text.Get(TextKeys.DetailEmpty)), 30, 8, (int)Width - 60, 40, 29);
                return;
            }

            BuildingSnapshot s = b.Snapshot;
            _ = Text(box, "<b>" + texts.BuildingName(b) + "</b>   " + Tag(b, texts), 30, 12, (int)Width - 60, 54, 39);

            // Row 1: users, workers, monthly cost, trend. Row 2: the service area (when the building has one).
            string usersValue = s.Category.IsUtility()
                ? host.Text.Get(TextKeys.DetailNetwork, Rounding.Whole(b.Usage * 100f))
                : host.Text.Get(TextKeys.ValueRatio, Rounding.Whole(s.Users), Rounding.Whole(s.Capacity), Rounding.Whole(b.Usage * 100f));
            Metric(box, 30f, 300, 76f, host.Text.Get(TextKeys.DetailUsers), usersValue);
            string workers = s.Jobs > 0f
                ? host.Text.Get(TextKeys.ValueWorkers, Rounding.Whole(s.Workers), Rounding.Whole(s.Jobs))
                : "—";
            Metric(box, 340f, 280, 76f, host.Text.Get(TextKeys.DetailWorkers), workers);
            bool utility = s.Category.IsUtility();
            string cost = s.MonthlyCost > 0f
                ? host.Insight.Cost(host.Money(s.MonthlyCost), utility || s.Users <= 0f ? "—" : host.Money(CostInsight.PerUser(s)))
                : "—";
            Metric(box, 640f, 380, 76f, host.Text.Get(TextKeys.CostLabel), cost);
            Metric(box, 1040f, 180, 76f, host.Text.Get(TextKeys.TrendLabel), host.Insight.Trend(s.Trend));
            ServiceArea(box, b);

            float median = CostInsight.MedianCost(report.Buildings, b.Category);
            if (CostInsight.IsExpensiveForUse(b, median))
            {
                _ = Text(box, Amber(host.Insight.Expensive()), Width - 340f, 282, 310, 74, 27, wrap: true);
            }

            string cause = texts.Cause(b.Diagnosis);
            string fix = texts.Fix(b.Diagnosis);
            _ = Text(box, "<b>" + host.Text.Get(TextKeys.DetailProblem) + "</b> " + (cause.Length == 0 ? host.Text.Get(TextKeys.DetailNoProblem) : cause),
                30, 292, (int)Width - 380, 70, 31, wrap: true);
            _ = Text(box, Green("<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b>") + " " + (fix.Length == 0 ? host.Text.Get(TextKeys.DetailNoAction) : fix),
                30, 368, (int)Width - 380, 70, 31, wrap: true);
            _ = MakeButton(box, host.Text.Get(TextKeys.ActionGo), Width - 324f, 366f, 300f, 62f, 31,
                () => host.Select(s.LotIndex, true), true);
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

        private void Metric(RectTransform parent, float x, int width, float y, string label, string value)
        {
            _ = Text(parent, Muted(label), x, y, width, 38, 27);
            _ = Text(parent, "<b>" + value + "</b>", x, y + 38f, width, 48, 35);
        }

        /// <summary>
        /// Second row of the detail: the service area of the building (lots, average and farthest distance).
        /// Utilities get one muted line instead. Buildings without a service area show nothing.
        /// </summary>
        private void ServiceArea(RectTransform box, BuildingReport b)
        {
            if (b.Snapshot.Category.IsUtility())
            {
                _ = Text(box, Muted(host.Text.Get(TextKeys.DetailCityWide)), 30, 190, (int)Width - 60, 40, 29);
                return;
            }

            Catchment area = host.CatchmentOf(b);
            if (area == null)
            {
                return;
            }

            string served = area.Count.ToString(host.Text.Culture);
            if (area.Count > CoverageOverlay.MaxCatchmentLines)
            {
                served += " " + host.Text.Get(TextKeys.DetailMoreLots, area.Count - CoverageOverlay.MaxCatchmentLines);
            }
            Metric(box, 30f, 300, 168f, host.Text.Get(TextKeys.DetailServed), served);
            Metric(box, 340f, 280, 168f, host.Text.Get(TextKeys.DetailAverageDistance),
                host.Text.Get(TextKeys.ValueMeters, Rounding.Whole(area.AverageMeters)));
            Metric(box, 640f, 380, 168f, host.Text.Get(TextKeys.DetailFarthest),
                host.Text.Get(TextKeys.ValueMeters, Rounding.Whole(area.FarthestMeters)));
        }

        // ---------- Category cards ----------

        private void Card(CategorySummary c, float x, float y, Category? filter, ProblemTexts texts)
        {
            bool active = filter.HasValue && filter.Value == c.Category;
            Image bg = Box(top, x, y, CardWidth, CardHeight, Palette.CardTint(c.Category, active),
                () => { scrollToTop = true; host.ToggleFilter(c.Category); });
            RectTransform r = (RectTransform)bg.transform;
            _ = Box(r, 0f, 0f, CardWidth, 8f, Palette.ForCategory(c.Category));
            Sprite icon = host.IconFor(c.Category);
            if (icon != null)
            {
                _ = Box(r, 18f, 20f, 46f, 46f, Palette.IconTint(c.Category), null, icon);
            }

            // Line 1: name. Line 2: count and cost. Line 3: usage and a status chip. Line 4: time to full.
            _ = Text(r, texts.CategoryName(c.Category), 78, 16, 220, 48, 36);
            _ = Text(r, "<b>" + c.Count.ToString(host.Text.Culture) + "</b>", 18, 62, 120, 64, 50);
            if (c.Cost > 0f)
            {
                _ = Text(r, Muted(host.Money(c.Cost)), 130, 80, 150, 40, 30);
            }

            if (c.Count == 0)
            {
                _ = Text(r, Muted(host.Text.Get(TextKeys.CardNone)), 18, 124, 275, 40, 30);
            }
            else
            {
                int percent = Rounding.Whole(c.Usage * 100f);
                _ = Text(r, "<b>" + host.Text.Get(c.Category.IsUtility() ? TextKeys.CardNetwork : TextKeys.CardUsage, percent) + "</b>",
                    18, 124, 180, 40, 30);

                // Status chip: the number of critical (red) or warning (amber) buildings; green "OK" when none.
                int count = c.Critical > 0 ? c.Critical : c.Warning;
                Color chip = c.Critical > 0 ? Palette.InkRed : c.Warning > 0 ? Palette.InkAmber : Palette.InkGreen;
                string chipText = count > 0 ? count.ToString(host.Text.Culture) : host.Text.Get(TextKeys.CardOk);
                Image badge = Box(r, 200f, 124f, 92f, 36f, chip);
                TMPro.TextMeshProUGUI badgeText = Text((RectTransform)badge.transform, "<b>" + chipText + "</b>", 0, 0, 92, 36, 27,
                    TMPro.TextAlignmentOptions.Center);
                badgeText.color = Palette.InkOnActive;

                if (c.SoonestFullMonths.HasValue && !c.Category.IsUtility())
                {
                    _ = Text(r, Muted(host.Insight.FullIn(c.SoonestFullMonths.Value)), 18, 160, 275, 36, 27);
                }
            }
            _ = Box(r, 18f, 194f, 275f, 7f, Palette.Track);
            if (c.Count > 0)
            {
                _ = Box(r, 18f, 194f, 275f * Mathf.Clamp01(c.Usage), 7f, Palette.UsageBar(UsageScale.LevelOf(c.Usage, true)));
            }
        }

        // ---------- Helpers ----------

        private static string Tag(BuildingReport b, ProblemTexts texts)
        {
            return Colored(texts.Status(b.Diagnosis), Palette.ForSeverity(b.Diagnosis.Severity));
        }

        private static string Colored(string s, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + s + "</color>";
        }

        private static string Muted(string s)
        {
            return Colored(s, Palette.InkMuted);
        }

        private static string Amber(string s)
        {
            return Colored(s, Palette.InkAmber);
        }

        private static string Green(string s)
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
            img.raycastTarget = onClick != null;
            if (onClick != null)
            {
                Button button = go.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = img;
                button.onClick.AddListener(() => onClick());
            }
            return img;
        }

        private Image MakeButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick, bool active)
        {
            Image bg = Box(parent, x, y, w, h, active ? Palette.ActiveButton : Palette.ButtonBackground, onClick);
            TMPro.TextMeshProUGUI text = Text((RectTransform)bg.transform, "<b>" + label + "</b>", 0, 0, (int)w, (int)h, size, TMPro.TextAlignmentOptions.Center);
            text.color = active ? Palette.InkOnActive : Palette.Ink;
            return bg;
        }

        /// <summary>
        /// One label. Auto-size shrinks the text down to 70 %. A one-line label never wraps and ends with an
        /// ellipsis when it still does not fit, so no word is cut in half.
        /// </summary>
        internal static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size,
            TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.TopLeft, bool wrap = false)
        {
            TMPro.TextMeshProUGUI label = SGModUIResources._.CreateLabel((RectTransform)parent, s, x, y, w, h, size, align, wrap: wrap);
            label.color = Palette.Ink;
            label.fontSizeMax = size;
            label.fontSizeMin = size * MinTextScale;
            label.enableAutoSizing = true;
            label.enableWordWrapping = wrap;
            label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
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
