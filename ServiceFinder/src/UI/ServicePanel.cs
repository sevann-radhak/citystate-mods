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
        private const float Width = 1340f;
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
            RectTransform w = kit.CreateWindow(title, 1400, 1900, out RectTransform content, Reset);
            window = w.gameObject;

            // Right side of the screen, so the map stays visible.
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            top = NewContainer(content, 0f, 0f, Width, 1480f);
            _ = kit.CreateScrollList(content, 0, 650, (int)Width, 820, out listRows);
            detail = NewContainer(content, 0f, 1490f, Width, 330f);
            _ = Text(content, Grey(host.Text.Get(TextKeys.PanelFooter)), 0, 1830, (int)Width, 44, 26);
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

            ScrollRect scroll = listRows != null ? listRows.GetComponentInParent<ScrollRect>() : null;
            float scrollPos = scroll != null ? scroll.verticalNormalizedPosition : 1f;
            Clear(top);
            Clear(listRows);
            Clear(detail);

            CityReport report = host.Report;
            ProblemTexts texts = host.Texts;
            Category? filter = host.Filter;

            _ = Text(top, Header(report), 0, 0, (int)Width, 50, 34);
            for (int i = 0; i < report.Categories.Count; i++)
            {
                float x = i % 4 * 340f;
                float y = 70f + (i / 4 * 210f);
                Card(report.Categories[i], x, y, filter, texts);
            }

            string filterLine = filter.HasValue
                ? host.Text.Get(TextKeys.PanelShowing, texts.CategoryName(filter.Value))
                : host.Text.Get(TextKeys.PanelShowingAll);
            _ = Text(top, filterLine, 0, 490, 900, 50, 30);
            if (filter.HasValue)
            {
                _ = MakeButton(top, host.Text.Get(TextKeys.PanelClearFilter), 1040, 490, 300, 50, 28, host.ClearFilter, false);
            }

            int problemCount = PanelQueries.ProblemsFor(report, filter).Count;
            int buildingCount = PanelQueries.BuildingsFor(report, filter).Count;
            _ = MakeButton(top, host.Text.Get(TextKeys.TabProblems, problemCount), 0, 560, 400, 64, 30,
                () => { tab = TabProblems; Refresh(); }, tab == TabProblems);
            _ = MakeButton(top, host.Text.Get(TextKeys.TabBuildings, buildingCount), 420, 560, 400, 64, 30,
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
                RectTransform row = SGModUIResources.AddRow(listRows, 150);
                Image card = Box(row, 0f, 0f, Width - 10f, 140f, Palette.PanelBackground, null);
                RectTransform r = (RectTransform)card.transform;
                _ = Box(r, 0f, 0f, 8f, 140f, Palette.ForSeverity(group.Severity));
                _ = Text(r, "<b>" + texts.Title(group) + "</b>", 28, 12, (int)(Width - 330f), 44, 32);
                _ = Text(r, texts.Cause(group), 28, 56, (int)(Width - 330f), 34, 24);
                _ = Text(r, Green(host.Text.Get(TextKeys.DetailSolution)) + " " + texts.Fix(group), 28, 92, (int)(Width - 330f), 34, 24);

                string key = group.Key;
                bool open = expanded.Contains(key);
                string label = open ? host.Text.Get(TextKeys.ActionHide) : host.Text.Get(TextKeys.ActionView, group.Buildings.Count);
                _ = MakeButton(r, label, Width - 290f, 40f, 240f, 60f, 28, () =>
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
                        BuildingRow(b, 70f, false, texts);
                    }
                }
            }

            if (groups.Count == 0)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 80);
                _ = Text(row, Green(host.Text.Get(TextKeys.ProblemsNone)), 20, 20, (int)Width, 50, 32);
            }
        }

        // ---------- Buildings tab ----------

        private void FillBuildings(CityReport report, Category? filter, ProblemTexts texts)
        {
            foreach (BuildingReport b in PanelQueries.BuildingsFor(report, filter))
            {
                BuildingRow(b, 76f, true, texts);
            }
        }

        /// <summary>One building: name, usage bar, value and status. Click selects it.</summary>
        private void BuildingRow(BuildingReport b, float height, bool full, ProblemTexts texts)
        {
            RectTransform row = SGModUIResources.AddRow(listRows, height);
            bool selected = host.SelectedLot == b.Snapshot.LotIndex;
            Image bg = Box(row, 0f, 0f, Width - 10f, height - 6f, selected ? Palette.ActiveBackground : Palette.PanelBackground,
                () => host.Select(b.Snapshot.LotIndex, false));
            RectTransform r = (RectTransform)bg.transform;
            Color statusColor = b.IsOpen ? Palette.ForUsage(b.Level) : Palette.Grey;
            _ = Box(r, 14f, ((height - 6f) / 2f) - 14f, 28f, 28f, Palette.ForCategory(b.Category), null, UiSprites.Disc);
            _ = Text(r, texts.BuildingName(b), 56, 12, 520, 44, 30);
            _ = Box(r, 600f, ((height - 6f) / 2f) - 4f, 330f, 10f, Palette.Track);
            _ = Box(r, 600f, ((height - 6f) / 2f) - 4f, 330f * Mathf.Clamp01(b.Usage), 10f, statusColor);
            _ = Text(r, texts.Chip(b), 950, 12, 160, 44, 30);
            if (full)
            {
                _ = Text(r, Tag(b, texts), 1120, 12, 200, 44, 26);
            }

            if (!full)
            {
                // Sub-row inside a problem card: "Go" flies the camera there.
                _ = MakeButton(r, host.Text.Get(TextKeys.ActionGo), Width - 150f, 8f, 110f, 50f, 28,
                    () => host.Select(b.Snapshot.LotIndex, true), false);
            }
        }

        // ---------- Detail box ----------

        private void FillDetail(CityReport report, ProblemTexts texts)
        {
            RectTransform box = (RectTransform)Box(detail, 0f, 0f, Width, 320f, Palette.PanelBackground).transform;
            BuildingReport b = Find(report, host.SelectedLot);
            if (b == null)
            {
                _ = Text(box, Grey(host.Text.Get(TextKeys.DetailEmpty)), 30, 130, (int)Width - 60, 50, 30);
                return;
            }

            BuildingSnapshot s = b.Snapshot;
            _ = Text(box, "<b>" + texts.BuildingName(b) + "</b>   " + Tag(b, texts), 30, 16, (int)Width - 60, 50, 36);

            string usersValue = s.Category.IsUtility()
                ? host.Text.Get(TextKeys.DetailNetwork, Rounding.Whole(b.Usage * 100f))
                : host.Text.Get(TextKeys.ValueRatio, Rounding.Whole(s.Users), Rounding.Whole(s.Capacity), Rounding.Whole(b.Usage * 100f));
            Metric(box, 30f, 84f, host.Text.Get(TextKeys.DetailUsers), usersValue);
            string workers = s.Jobs > 0f
                ? host.Text.Get(TextKeys.ValueWorkers, Rounding.Whole(s.Workers), Rounding.Whole(s.Jobs))
                : "—";
            Metric(box, 400f, 84f, host.Text.Get(TextKeys.DetailWorkers), workers);
            Metric(box, 770f, 84f, host.Text.Get(TextKeys.DetailFunding), Rounding.Whole(s.FundingPercent) + " %");
            Metric(box, 1030f, 84f, host.Text.Get(TextKeys.DetailDesign),
                host.Text.Get(TextKeys.ValueDesign, s.DesignYield.ToString("0.0", host.Text.Culture)));

            string cause = texts.Cause(b.Diagnosis);
            string fix = texts.Fix(b.Diagnosis);
            _ = Text(box, "<b>" + host.Text.Get(TextKeys.DetailProblem) + "</b> " + (cause.Length == 0 ? host.Text.Get(TextKeys.DetailNoProblem) : cause),
                30, 190, (int)Width - 380, 60, 28, wrap: true);
            _ = Text(box, Green("<b>" + host.Text.Get(TextKeys.DetailSolution) + "</b>") + " " + (fix.Length == 0 ? host.Text.Get(TextKeys.DetailNoAction) : fix),
                30, 250, (int)Width - 380, 60, 28, wrap: true);
            _ = MakeButton(box, host.Text.Get(TextKeys.DetailGoTo), Width - 330f, 240f, 300f, 60f, 28,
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

        private void Metric(RectTransform parent, float x, float y, string label, string value)
        {
            _ = Text(parent, Grey(label), (int)x, (int)y, 340, 34, 24);
            _ = Text(parent, "<b>" + value + "</b>", (int)x, (int)y + 34, 340, 44, 32);
        }

        // ---------- Category cards ----------

        private void Card(CategorySummary c, float x, float y, Category? filter, ProblemTexts texts)
        {
            bool active = filter.HasValue && filter.Value == c.Category;
            Image bg = Box(top, x, y, 320f, 190f, active ? Palette.ActiveBackground : Palette.CardBackground,
                () => host.ToggleFilter(c.Category));
            RectTransform r = (RectTransform)bg.transform;
            _ = Box(r, 0f, 0f, 320f, 6f, Palette.ForCategory(c.Category));
            _ = Text(r, texts.CategoryName(c.Category), 76, 30, 230, 40, 30);
            _ = Text(r, "<b>" + c.Count.ToString(host.Text.Culture) + "</b>", 18, 72, 290, 64, 56);

            string sub;
            if (c.Count == 0)
            {
                sub = Grey(host.Text.Get(TextKeys.CardNone));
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
                    sub += "   " + Gold(host.Text.Get(TextKeys.CardWarning, c.Warning));
                }
                else
                {
                    sub += "   " + Green(host.Text.Get(TextKeys.CardOk));
                }
            }
            _ = Text(r, sub, 18, 138, 290, 34, 24);
            _ = Box(r, 18f, 176f, 284f, 6f, Palette.Track);
            if (c.Count > 0)
            {
                _ = Box(r, 18f, 176f, 284f * Mathf.Clamp01(c.Usage), 6f, Palette.ForUsage(UsageScale.LevelOf(c.Usage, true)));
            }
        }

        // ---------- Helpers ----------

        private static string Tag(BuildingReport b, ProblemTexts texts)
        {
            string hex = ColorUtility.ToHtmlStringRGB(Palette.ForSeverity(b.Diagnosis.Severity));
            return "<color=#" + hex + ">" + texts.Status(b.Diagnosis) + "</color>";
        }

        private static string Grey(string s)
        {
            return "<color=#8a9694>" + s + "</color>";
        }

        private static string Red(string s)
        {
            return "<color=#ff5a4a>" + s + "</color>";
        }

        private static string Gold(string s)
        {
            return "<color=#ffd84a>" + s + "</color>";
        }

        private static string Green(string s)
        {
            return "<color=#6fdc6a>" + s + "</color>";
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
            Image bg = Box(parent, x, y, w, h, active ? Palette.ActiveBackground : Palette.CardBackground, onClick);
            _ = Text((RectTransform)bg.transform, "<b>" + label + "</b>", 0, 0, (int)w, (int)h, size, TMPro.TextAlignmentOptions.Center);
            return bg;
        }

        private static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size,
            TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.TopLeft, bool wrap = false)
        {
            return SGModUIResources._.CreateLabel((RectTransform)parent, s, x, y, w, h, size, align, wrap: wrap);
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
