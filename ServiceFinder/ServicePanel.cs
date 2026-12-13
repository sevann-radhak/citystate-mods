using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ServiceFinder
{
    // The window: category cards (filters), two tabs (Problemas first), and a detail box for the selected building.
    public class ServicePanel
    {
        private const float W = 1340f;
        private const int TabProblems = 0, TabBuildings = 1;

        private static readonly Color PanelBg = new(0.04f, 0.12f, 0.12f, 0.92f);
        private static readonly Color CardBg = new(0.07f, 0.20f, 0.20f, 1f);
        private static readonly Color ActiveBg = new(0.12f, 0.34f, 0.33f, 1f);
        private static readonly Color Track = new(0.02f, 0.07f, 0.07f, 1f);

        private const string Red = "<color=#ff5a4a>";
        private const string Gold = "<color=#ffd84a>";
        private const string Green = "<color=#6fdc6a>";
        private const string Grey = "<color=#8a9694>";

        private GameObject window;
        private RectTransform top, listRows, detail;
        private int tab = TabProblems;
        private readonly HashSet<string> expanded = new();

        public bool IsOpen => window != null;

        public void Reset()
        {
            window = null;
            top = listRows = detail = null;
            tab = TabProblems;
            expanded.Clear();
        }

        public void Open()
        {
            if (window != null)
            {
                return;
            }

            SGModUIResources kit = SGModUIResources._;
            RectTransform w = kit.CreateWindow("Servicios públicos", 1400, 1900, out RectTransform content, () => Reset());
            window = w.gameObject;
            // Right side of the screen, so the map stays visible
            w.anchorMin = new Vector2(1f, 0.5f);
            w.anchorMax = new Vector2(1f, 0.5f);
            w.pivot = new Vector2(1f, 0.5f);
            w.anchoredPosition = new Vector2(-60f, 0f);

            top = NewContainer(content, 0f, 0f, W, 1480f);
            _ = kit.CreateScrollList(content, 0, 650, (int)W, 820, out listRows);
            detail = NewContainer(content, 0f, 1490f, W, 330f);
            _ = Text(content, Grey + "F6 marcadores  ·  F9 panel  ·  Clic en un edificio: lo selecciona</color>", 0, 1830, (int)W, 44, 26);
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

        public void Refresh()
        {
            if (window == null || top == null)
            {
                return;
            }

            ServiceFinderMod mod = ServiceFinderMod.Instance;
            ServiceData d = mod.data;
            // Keep the scroll position of the list (the list is rebuilt on every refresh)
            ScrollRect sr = listRows?.GetComponentInParent<ScrollRect>();
            float scrollPos = sr != null ? sr.verticalNormalizedPosition : 1f;
            Clear(top);
            Clear(listRows);
            Clear(detail);

            // Header: totals in one line
            _ = Text(top, "<b>" + d.buildings.Count + "</b> edificios   ·   " + Red + d.crit + " críticos</color>   ·   " + Gold + d.warn + " avisos</color>", 0, 0, (int)W, 50, 34);

            // Category cards: 4 x 2. Click = filter.
            for (int i = 0; i < d.categories.Length; i++)
            {
                float x = i % 4 * 340f;
                float y = 70f + (i / 4 * 210f);
                Card(d.categories[i], x, y, mod.filter);
            }

            // Filter line
            string shown = mod.filter == null ? "Mostrando: todos los servicios" : "Mostrando: " + mod.filter.name;
            _ = Text(top, shown, 0, 490, 900, 50, 30);
            if (mod.filter != null)
            {
                _ = MakeButton(top, "Quitar filtro", 1040, 490, 300, 50, 28, () => mod.SetFilter(null), false);
            }

            // Tabs
            int problemCount = 0, buildingCount = 0;
            foreach (ProblemGroup g in d.problems)
            {
                if (mod.filter == null || g.cat == mod.filter)
                {
                    problemCount++;
                }
            }

            foreach (Building b in d.buildings)
            {
                if (mod.filter == null || b.cat == mod.filter)
                {
                    buildingCount++;
                }
            }

            _ = MakeButton(top, "Problemas (" + problemCount + ")", 0, 560, 400, 64, 30, () => { tab = TabProblems; Refresh(); }, tab == TabProblems);
            _ = MakeButton(top, "Edificios (" + buildingCount + ")", 420, 560, 400, 64, 30, () => { tab = TabBuildings; Refresh(); }, tab == TabBuildings);

            if (tab == TabProblems)
            {
                FillProblems(d, mod.filter);
            }
            else
            {
                FillBuildings(d, mod, mod.filter);
            }

            if (sr != null)
            {
                Canvas.ForceUpdateCanvases();
                sr.verticalNormalizedPosition = scrollPos;
            }

            FillDetail(mod);
        }

        // ---------- Problemas ----------

        private void FillProblems(ServiceData d, Category filter)
        {
            int shown = 0;
            foreach (ProblemGroup g in d.problems)
            {
                if (filter != null && g.cat != filter)
                {
                    continue;
                }

                shown++;
                RectTransform row = SGModUIResources.AddRow(listRows, 150);
                Image card = Box(row, 0f, 0f, W - 10f, 140f, PanelBg, null);
                RectTransform r = (RectTransform)card.transform;
                _ = Box(r, 0f, 0f, 8f, 140f, SevColor(g.sev));
                _ = Text(r, "<b>" + g.title + "</b>", 28, 12, (int)(W - 330f), 44, 32);
                _ = Text(r, g.cause, 28, 56, (int)(W - 330f), 34, 24);
                _ = Text(r, Green + "Solución:</color> " + g.fix, 28, 92, (int)(W - 330f), 34, 24);

                bool open = expanded.Contains(g.key);
                string key = g.key;
                _ = MakeButton(r, open ? "Ocultar" : "Ver " + g.items.Count, W - 290f, 40f, 240f, 60f, 28, () =>
                {
                    if (!expanded.Remove(key))
                    {
                        _ = expanded.Add(key);
                    }

                    Refresh();
                }, false);

                if (open)
                {
                    foreach (Building b in g.items)
                    {
                        BuildingRow(b, 70f, false);
                    }
                }
            }
            if (shown == 0)
            {
                RectTransform row = SGModUIResources.AddRow(listRows, 80);
                _ = Text(row, Green + "Sin problemas en los servicios.</color>", 20, 20, (int)W, 50, 32);
            }
        }

        // ---------- Edificios ----------

        private void FillBuildings(ServiceData d, ServiceFinderMod mod, Category filter)
        {
            List<Building> list = new();
            foreach (Building b in d.buildings)
            {
                if (filter == null || b.cat == filter)
                {
                    list.Add(b);
                }
            }
            // Most urgent first, then the fullest
            list.Sort((a, b) =>
            {
                int s = b.dx.sev.CompareTo(a.dx.sev);
                return s != 0 ? s : b.usage.CompareTo(a.usage);
            });
            foreach (Building b in list)
            {
                BuildingRow(b, 76f, true);
            }
        }

        // One building: name, usage bar, value and status. Click = select (no camera move).
        private void BuildingRow(Building b, float h, bool full)
        {
            ServiceFinderMod mod = ServiceFinderMod.Instance;
            RectTransform row = SGModUIResources.AddRow(listRows, h);
            bool sel = mod.selected == b;
            Image bg = Box(row, 0f, 0f, W - 10f, h - 6f, sel ? ActiveBg : PanelBg, () => mod.Select(b, false));
            RectTransform r = (RectTransform)bg.transform;
            _ = Box(r, 14f, ((h - 6f) / 2f) - 14f, 28f, 28f, b.cat.color, null, UiSprites.Disc);
            _ = Text(r, b.name, 56, 12, 520, 44, 30);
            _ = Box(r, 600f, ((h - 6f) / 2f) - 4f, 330f, 10f, Track);
            _ = Box(r, 600f, ((h - 6f) / 2f) - 4f, 330f * Mathf.Clamp01(b.usage), 10f, b.statusColor);
            _ = Text(r, b.chip, 950, 12, 160, 44, 30);
            if (full)
            {
                _ = Text(r, Tag(b), 1120, 12, 200, 44, 26);
            }

            if (!full)
            {
                // Sub-row inside a problem card: "Ir" flies the camera there
                _ = MakeButton(r, "Ir", W - 150f, 8f, 110f, 50f, 28, () => mod.Select(b, true), false);
            }
        }

        // ---------- Detail ----------

        private void FillDetail(ServiceFinderMod mod)
        {
            RectTransform box = (RectTransform)Box(detail, 0f, 0f, W, 320f, PanelBg).transform;
            Building b = mod.selected;
            if (b == null)
            {
                _ = Text(box, Grey + "Elige un edificio en la lista o en el mapa para ver sus datos.</color>", 30, 130, (int)W - 60, 50, 30);
                return;
            }

            _ = Text(box, "<b>" + b.name + "</b>   " + Tag(b), 30, 16, (int)W - 60, 50, 36);
            Metric(box, 30f, 84f, "Usuarios", b.cat.utility ? "Red al " + Mathf.RoundToInt(b.usage * 100f) + " %"
                : Mathf.RoundToInt(b.users) + " / " + Mathf.RoundToInt(b.capacity) + "  (" + Mathf.RoundToInt(b.usage * 100f) + " %)");
            Metric(box, 400f, 84f, "Trabajadores", b.jobs > 0f ? Mathf.RoundToInt(b.workers) + " / " + Mathf.RoundToInt(b.jobs) : "—");
            Metric(box, 770f, 84f, "Financiación", Mathf.RoundToInt(b.funding) + " %");
            Metric(box, 1030f, 84f, "Diseño", "×" + b.layoutYield.ToString("0.0"));

            string cause = b.dx.cause == "" ? "Sin problemas." : b.dx.cause;
            string fix = b.dx.fix == "" ? "Ninguna acción necesaria." : b.dx.fix;
            _ = Text(box, "<b>Problema:</b> " + cause, 30, 190, (int)W - 380, 60, 28, true);
            _ = Text(box, Green + "<b>Solución:</b></color> " + fix, 30, 250, (int)W - 380, 60, 28, true);
            _ = MakeButton(box, "Ir al edificio", W - 330f, 240f, 300f, 60f, 28, () => mod.Select(b, true), true);
        }

        private void Metric(RectTransform parent, float x, float y, string label, string value)
        {
            _ = Text(parent, Grey + label + "</color>", (int)x, (int)y, 340, 34, 24);
            _ = Text(parent, "<b>" + value + "</b>", (int)x, (int)y + 34, 340, 44, 32);
        }

        // ---------- Cards ----------

        private void Card(Category c, float x, float y, Category filter)
        {
            ServiceFinderMod mod = ServiceFinderMod.Instance;
            bool on = filter == c;
            Image bg = Box(top, x, y, 320f, 190f, on ? ActiveBg : CardBg, () => mod.SetFilter(c));
            RectTransform r = (RectTransform)bg.transform;
            _ = Box(r, 0f, 0f, 320f, 6f, c.color);
            if (c.icon != null)
            {
                _ = Box(r, 18f, 26f, 46f, 46f, c.color, null, c.icon);
            }

            _ = Text(r, c.name, 76, 30, 230, 40, 30);
            _ = Text(r, "<b>" + c.Count + "</b>", 18, 72, 290, 64, 56);

            string sub;
            if (c.Count == 0)
            {
                sub = Grey + "Ninguno</color>";
            }
            else
            {
                sub = (c.utility ? "red " : "uso ") + Mathf.RoundToInt(c.Usage * 100f) + " %";
                if (c.crit > 0)
                {
                    sub += "   " + Red + c.crit + " críticos</color>";
                }
                else if (c.warn > 0)
                {
                    sub += "   " + Gold + c.warn + " avisos</color>";
                }
                else
                {
                    sub += "   " + Green + "OK</color>";
                }
            }
            _ = Text(r, sub, 18, 138, 290, 34, 24);
            _ = Box(r, 18f, 176f, 284f, 6f, Track);
            if (c.Count > 0)
            {
                _ = Box(r, 18f, 176f, 284f * Mathf.Clamp01(c.Usage), 6f, ServiceData.UsageColor(c.Usage));
            }
        }

        // ---------- Helpers ----------

        private static Color SevColor(Sev s)
        {
            return s switch
            {
                Sev.Crit => new Color(1f, 0.35f, 0.29f),
                Sev.Warn => new Color(1f, 0.85f, 0.29f),
                Sev.Info => new Color(0.35f, 0.6f, 1f),
                _ => new Color(0.43f, 0.87f, 0.42f),
            };
        }

        private static string Tag(Building b)
        {
            string hex = ColorUtility.ToHtmlStringRGB(SevColor(b.dx.sev));
            return "<color=#" + hex + ">" + b.dx.title + "</color>";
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

        // A rectangle with top-left anchor, y going down. With a click handler it is a button.
        private static Image Box(Transform parent, float x, float y, float w, float h, Color c, Action onClick = null, Sprite sprite = null)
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
            img.color = c;
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = onClick != null;
            if (onClick != null)
            {
                Button b = go.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = img;
                b.onClick.AddListener(() => onClick());
            }
            return img;
        }

        private Image MakeButton(Transform parent, string label, float x, float y, float w, float h, int size, Action onClick, bool active)
        {
            Image bg = Box(parent, x, y, w, h, active ? ActiveBg : CardBg, onClick);
            _ = Text((RectTransform)bg.transform, "<b>" + label + "</b>", 0, 0, (int)w, (int)h, size, TMPro.TextAlignmentOptions.Center);
            return bg;
        }

        private static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size,
            TMPro.TextAlignmentOptions align = TMPro.TextAlignmentOptions.TopLeft)
        {
            return Text(parent, s, x, y, w, h, size, align, false);
        }

        private static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size, bool wrap)
        {
            return Text(parent, s, x, y, w, h, size, TMPro.TextAlignmentOptions.TopLeft, wrap);
        }

        private static TMPro.TextMeshProUGUI Text(Transform parent, string s, float x, float y, int w, int h, int size,
            TMPro.TextAlignmentOptions align, bool wrap)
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
                child.SetParent(null, false);   // Out of the layout at once
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }
    }
}
