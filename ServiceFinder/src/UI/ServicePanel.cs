using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ServiceFinder.src.UI
{
    /// <summary>
    /// The window: category cards (filters), two tabs (Problems first), and a detail box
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
        private const float ListTop = 614f;
        private const float ListHeight = 708f;
        private const float DetailTop = 1336f;
        private const float DetailHeight = 340f;
        private const float FooterTop = 1684f;

        private const float CardWidth = 311f;
        private const float CardHeight = 190f;
        private const float RowWidth = Width - 56f;   // Space for the scroll bar
        private const float MinTextScale = 0.7f;      // Long translations shrink down to this, then cut

        private const int TabProblems = 0;
        private const int TabBuildings = 1;

        private GameObject window;
        private RectTransform top, listRows, detail;
        private int tab = TabProblems;
        private readonly HashSet<string> expanded = new();
        private IPanelHost host;

        public bool IsOpen => window != null;

        public void Open(IPanelHost panelHost, string title)
        {
            if (window != null)
            {
                return;
            }

            host = panelHost;
            SGModUIResources kit = SGModUIResources._;
            RectTransform w = kit.CreateWindow(title, WindowWidth, WindowHeight, out RectTransform content, Reset);
            window = w.gameObject;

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
            Refresh();
        }

        public void Close()
        {
            if (window != null)
            {
                SGModUIResources.CloseWindow(window);
            }

            Reset();
        }

        private void Reset()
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
            Clear(top);
            Clear(listRows);
            Clear(detail);

            CityReport report = host.Report;
            ProblemTexts texts = host.Texts;
            Category? filter = host.Filter;

            _ = Text(top, Header(report), 0, 0, (int)Width, 52, 38);
            for (int i = 0; i < report.Categories.Count; i++)
            {
                float x = i % 4 * (CardWidth + 20f);
                float y = 64f + (i / 4 * (CardHeight + 16f));
                Card(report.Categories[i], x, y, filter, texts);
            }

            string filterLine = filter.HasValue
                ? host.Text.Get(TextKeys.PanelShowing, texts.CategoryName(filter.Value))
                : host.Text.Get(TextKeys.PanelShowingAll);
            _ = Text(top, filterLine, 0, 474, 900, 50, 33);
            if (filter.HasValue)
            {
                _ = MakeButton(top, host.Text.Get(TextKeys.PanelClearFilter), Width - 300f, 472f, 300f, 52f, 30, host.ClearFilter, false);
            }

            int problemCount = PanelQueries.ProblemsFor(report, filter).Count;
            int buildingCount = PanelQueries.BuildingsFor(report, filter).Count;
            _ = MakeButton(top, host.Text.Get(TextKeys.TabProblems, problemCount), 0, 534, 400, 64, 33,
                () => { tab = TabProblems; Refresh(); }, tab == TabProblems);
            _ = MakeButton(top, host.Text.Get(TextKeys.TabBuildings, buildingCount), 420, 534, 400, 64, 33,
                () => { tab = TabBuildings; Refresh(); }, tab == TabBuildings);

            if (tab == TabProblems)
            {
                FillProblems(report, filter, texts);
            }
            else
            {
                FillBuildings(report, filter, texts);
            }

            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = scrollPos;
            }
            FillDetail(report, texts);
        }

        private string Header(CityReport report)
        {
            return host.Text.Get(TextKeys.PanelSummary, report.Buildings.Count, report.CriticalCount, report.WarningCount);
        }

        // ---------- Problems tab ----------

        private void FillProblems(CityReport report, Category? filter, ProblemTexts texts)
        {
            IReadOnlyList<ProblemGroup> groups = PanelQueries.ProblemsFor(report, filter);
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
                    foreach (BuildingReport b in group.Buildings)
                    {
                        BuildingRow(b, 78f, false, texts);
                    }
                }
            }

            if (groups.Count == 0)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 80);
                _ = Text(row, Green(host.Text.Get(TextKeys.ProblemsNone)), 20, 16, (int)RowWidth - 40, 50, 35);
            }
        }

        // ---------- Buildings tab ----------

        private void FillBuildings(CityReport report, Category? filter, ProblemTexts texts)
        {
            foreach (BuildingReport b in PanelQueries.BuildingsFor(report, filter))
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
            _ = Box(r, 14f, middle - 14f, 28f, 28f, Palette.ForCategory(b.Category), null, UiSprites.Disc);
            _ = Text(r, texts.BuildingName(b), 56, middle - 23f, 510, 46, 33);
            _ = Box(r, 580f, middle - 6f, 300f, 12f, Palette.Track);
            _ = Box(r, 580f, middle - 6f, 300f * Mathf.Clamp01(b.Usage), 12f, statusColor);
            _ = Text(r, texts.Chip(b), 900, middle - 23f, 140, 46, 33);
            if (full)
            {
                _ = Text(r, Tag(b, texts), 1046, middle - 20f, 196, 40, 29);
            }

            if (!full)
            {
                // Sub-row inside a problem card: "Go" flies the camera there.
                _ = MakeButton(r, host.Text.Get(TextKeys.ActionGo), RowWidth - 140f, middle - 26f, 120f, 52f, 31,
                    () => host.Select(b.Snapshot.LotIndex, true), false);
            }
        }

        // ---------- Detail box ----------

        private void FillDetail(CityReport report, ProblemTexts texts)
        {
            RectTransform box = (RectTransform)Box(detail, 0f, 0f, Width, DetailHeight, Palette.RowBackground).transform;
            BuildingReport b = Find(report, host.SelectedLot);
            if (b == null)
            {
                _ = Text(box, Muted(host.Text.Get(TextKeys.DetailEmpty)), 30, 144, (int)Width - 60, 50, 33);
                return;
            }

            BuildingSnapshot s = b.Snapshot;
            _ = Text(box, "<b>" + texts.BuildingName(b) + "</b>   " + Tag(b, texts), 30, 12, (int)Width - 60, 54, 39);

            string usersValue = s.Category.IsUtility()
                ? host.Text.Get(TextKeys.DetailNetwork, Rounding.Whole(b.Usage * 100f))
                : host.Text.Get(TextKeys.ValueRatio, Rounding.Whole(s.Users), Rounding.Whole(s.Capacity), Rounding.Whole(b.Usage * 100f));
            Metric(box, 30f, 340, host.Text.Get(TextKeys.DetailUsers), usersValue);
            string workers = s.Jobs > 0f
                ? host.Text.Get(TextKeys.ValueWorkers, Rounding.Whole(s.Workers), Rounding.Whole(s.Jobs))
                : "—";
            Metric(box, 390f, 320, host.Text.Get(TextKeys.DetailWorkers), workers);
            Metric(box, 730f, 250, host.Text.Get(TextKeys.DetailFunding), Rounding.Whole(s.FundingPercent) + " %");
            Metric(box, 1000f, 290, host.Text.Get(TextKeys.DetailDesign),
                host.Text.Get(TextKeys.ValueDesign, s.DesignYield.ToString("0.0", host.Text.Culture)));

            string cause = texts.Cause(b.Diagnosis);
            string fix = texts.Fix(b.Diagnosis);
            _ = Text(box, "<b>" + host.Text.Get(TextKeys.DetailProblem) + "</b> " + (cause.Length == 0 ? host.Text.Get(TextKeys.DetailNoProblem) : cause),
                30, 176, (int)Width - 380, 74, 31, wrap: true);
            _ = Text(box, Green("<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b>") + " " + (fix.Length == 0 ? host.Text.Get(TextKeys.DetailNoAction) : fix),
                30, 254, (int)Width - 380, 74, 31, wrap: true);
            _ = MakeButton(box, host.Text.Get(TextKeys.DetailGoTo), Width - 324f, 260f, 300f, 62f, 31,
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

        private void Metric(RectTransform parent, float x, int width, string label, string value)
        {
            _ = Text(parent, Muted(label), x, 76f, width, 38, 27);
            _ = Text(parent, "<b>" + value + "</b>", x, 114f, width, 48, 35);
        }

        // ---------- Category cards ----------

        private void Card(CategorySummary c, float x, float y, Category? filter, ProblemTexts texts)
        {
            bool active = filter.HasValue && filter.Value == c.Category;
            Image bg = Box(top, x, y, CardWidth, CardHeight, Palette.CardTint(c.Category, active),
                () => host.ToggleFilter(c.Category));
            RectTransform r = (RectTransform)bg.transform;
            _ = Box(r, 0f, 0f, CardWidth, 8f, Palette.ForCategory(c.Category));
            Sprite icon = host.IconFor(c.Category);
            if (icon != null)
            {
                _ = Box(r, 18f, 20f, 46f, 46f, Palette.IconTint(c.Category), null, icon);
            }

            _ = Text(r, texts.CategoryName(c.Category), 78, 20, 220, 46, 33);
            _ = Text(r, "<b>" + c.Count.ToString(host.Text.Culture) + "</b>", 18, 66, 275, 70, 48);

            string sub;
            if (c.Count == 0)
            {
                sub = Muted(host.Text.Get(TextKeys.CardNone));
            }
            else
            {
                int percent = Rounding.Whole(c.Usage * 100f);
                sub = host.Text.Get(c.Category.IsUtility() ? TextKeys.CardNetwork : TextKeys.CardUsage, percent);
                if (c.Critical > 0)
                {
                    sub += "   " + Red(host.Text.Get(TextKeys.CardCritical, c.Critical));
                }
                else if (c.Warning > 0)
                {
                    sub += "   " + Amber(host.Text.Get(TextKeys.CardWarning, c.Warning));
                }
                else
                {
                    sub += "   " + Green(host.Text.Get(TextKeys.CardOk));
                }
            }
            _ = Text(r, sub, 18, 134, 275, 38, 27);
            _ = Box(r, 18f, 175f, 275f, 7f, Palette.Track);
            if (c.Count > 0)
            {
                _ = Box(r, 18f, 175f, 275f * Mathf.Clamp01(c.Usage), 7f, Palette.UsageBar(UsageScale.LevelOf(c.Usage, true)));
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

        private static string Red(string s)
        {
            return Colored(s, Palette.InkRed);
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
        private static Image Box(Transform parent, float x, float y, float w, float h, Color color, Action onClick = null, Sprite sprite = null)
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

        private static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size,
            TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.TopLeft, bool wrap = false)
        {
            TMPro.TextMeshProUGUI label = SGModUIResources._.CreateLabel((RectTransform)parent, s, x, y, w, h, size, align, wrap: wrap);
            label.color = Palette.Ink;
            label.fontSizeMax = size;
            label.fontSizeMin = size * MinTextScale;
            label.enableAutoSizing = true;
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
