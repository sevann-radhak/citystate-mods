using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ServiceFinder.src.UI
{
    /// <summary>
    /// Markers on a screen-space canvas: icon, status ring, name label and a pulse for problems.
    /// Markers are pooled and reused between rebuilds.
    /// </summary>
    public sealed class MapMarkers
    {
        private const float PulseSeconds = 1.6f;
        private const float LabelMaxDistance = 4000f;

        private sealed class Marker
        {
            public RectTransform Root;
            public Image Pulse, Ring, Badge, Icon, Chip;
            public GameObject Label;
            public TMPro.TextMeshProUGUI Name, ChipText;
            public BuildingSnapshot Building;
            public Color StatusColor;
            public bool Pulsing;
            public TMPro.TextMeshProUGUI Level;
            public string TipText;
        }

        private readonly List<Marker> pool = new();
        private GameObject host;
        private RectTransform canvasRect;
        private TMPro.TMP_FontAsset font;
        private Action<int> onClick;
        private Func<Category, Sprite> iconOf;
        private Func<int, Sprite> nativeOf;
        private int activeCount;
        private int selectedLot = -1;

        // Suggested place: a double ring with a label. One at a time.
        private RectTransform suggestRoot;
        private Image suggestRing, suggestOuter;
        private TMPro.TextMeshProUGUI suggestText;
        private Vector3 suggestAt;
        private bool suggestOn;
        private bool inspectorOpen;   // The game's info panel is open: our markers step aside

        /// <summary>Tooltip text of a marker (hover). Null = no tooltip.</summary>
        public Func<BuildingReport, string> TooltipOf { get; set; }

        /// <summary>Markers shown in the last rebuild.</summary>
        public int ActiveCount => activeCount;

        /// <summary>The game's info panel is open or closed. While open, the selected marker is hidden.</summary>
        public void SetInspectorOpen(bool open)
        {
            inspectorOpen = open;
        }

        /// <summary>Builds the overlay canvas. Clicks report the lot index of the building.</summary>
        public void Create(Action<int> clickHandler, Func<Category, Sprite> iconLookup, Func<int, Sprite> nativeLookup)
        {
            onClick = clickHandler;
            iconOf = iconLookup;
            nativeOf = nativeLookup;
            host = new GameObject("Service Finder Overlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Same layer as the game's own building icons: every window of the game and of the mod draws above them.
            Canvas alert = MainInterface._?.alertCanvas;
            if (alert != null)
            {
                canvas.sortingLayerID = alert.sortingLayerID;
                canvas.sortingOrder = alert.sortingOrder;
            }
            else
            {
                canvas.sortingOrder = -10;
            }
            CanvasScaler scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(3840f, 2160f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)host.transform;
            font = SGModUIResources._?.label.font;
            CreateSuggestion();
        }

        /// <summary>Shows or hides the suggested place. The position is in world space; the label is the text.</summary>
        public void SetSuggestion(bool show, Vector3 world, string label, Color color)
        {
            suggestOn = show && suggestRoot != null;
            suggestAt = world;
            if (!suggestOn)
            {
                if (suggestRoot != null && suggestRoot.gameObject.activeSelf)
                {
                    suggestRoot.gameObject.SetActive(false);
                }
                return;
            }

            suggestText.text = label ?? string.Empty;
            suggestRing.color = color;
            suggestOuter.color = color;
        }

        public void Destroy()
        {
            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            host = null;
            pool.Clear();
            activeCount = 0;
        }

        /// <summary>Shows one marker per building that passes the category filter.</summary>
        public void Rebuild(IReadOnlyList<BuildingReport> buildings, ProblemTexts texts, ViewFilter view, bool show, int selected)
        {
            selectedLot = selected;
            activeCount = 0;
            if (host == null)
            {
                return;
            }

            if (show)
            {
                foreach (BuildingReport report in buildings)
                {
                    if (view != null && !view.PassesBuilding(report))
                    {
                        continue;
                    }

                    if (activeCount == pool.Count)
                    {
                        pool.Add(NewMarker());
                    }

                    Marker marker = pool[activeCount];
                    activeCount++;
                    Bind(marker, report, texts);
                }
            }

            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < activeCount;
                if (pool[i].Root.gameObject.activeSelf != on)
                {
                    pool[i].Root.gameObject.SetActive(on);
                }
            }
        }

        /// <summary>Hides the whole marker layer (a game tool or menu is open). The markers keep their state.</summary>
        public void SetHidden(bool hidden)
        {
            host?.SetActive(!hidden);
        }

        /// <summary>The panel's rectangle in canvas space, or null when no panel is open.</summary>
        private Rect? PanelArea(RectTransform panel)
        {
            if (panel == null || !panel.gameObject.activeInHierarchy)
            {
                return null;
            }

            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector3 local = canvasRect.InverseTransformPoint(corner);
                minX = Mathf.Min(minX, local.x);
                minY = Mathf.Min(minY, local.y);
                maxX = Mathf.Max(maxX, local.x);
                maxY = Mathf.Max(maxY, local.y);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>True when the marker's centre is inside the panel, with half a marker of margin.</summary>
        private static bool Covered(Vector2 local, Rect area)
        {
            const float half = 65f;
            return local.x > area.xMin - half && local.x < area.xMax + half
                && local.y > area.yMin - half && local.y < area.yMax + half;
        }

        /// <summary>Called every frame after the camera has moved: puts each marker on its building.
        /// A marker under the open panel is hidden, so the panel is never covered.</summary>
        public void Project(bool showLabels, float markerScale, Camera cam, RectTransform panel)
        {
            if (host == null || cam == null)
            {
                return;
            }

            Rect rect = canvasRect.rect;
            Rect? under = PanelArea(panel);
            float phase = Mathf.Repeat(Time.time, PulseSeconds) / PulseSeconds;

            if (suggestOn)
            {
                Vector3 at = new(suggestAt.x, suggestAt.y + 30f, suggestAt.z);
                Vector3 screenAt = cam.WorldToScreenPoint(at);
                Vector2 localAt = default;
                bool shown = screenAt.z > 0f && ToCanvas(screenAt, out localAt) && InsideCanvas(localAt, rect)
                    && !(under.HasValue && Covered(localAt, under.Value));
                if (suggestRoot.gameObject.activeSelf != shown)
                {
                    suggestRoot.gameObject.SetActive(shown);
                }
                if (shown)
                {
                    suggestRoot.anchoredPosition = localAt;
                }
            }

            for (int i = 0; i < activeCount; i++)
            {
                Marker m = pool[i];
                Vector3 world = new(m.Building.X, m.Building.Y + 30f, m.Building.Z);
                Vector3 screen = cam.WorldToScreenPoint(world);
                Vector2 local = default;
                bool hiddenForInspector = inspectorOpen;   // The game's own panel wins over our markers
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !hiddenForInspector && !(under.HasValue && Covered(local, under.Value));
                if (!visible)
                {
                    if (m.Root.gameObject.activeSelf)
                    {
                        m.Root.gameObject.SetActive(false);
                    }

                    continue;
                }
                if (!m.Root.gameObject.activeSelf)
                {
                    m.Root.gameObject.SetActive(true);
                }

                m.Root.anchoredPosition = local;
                // Near: full size. Far: 60 %. The selected building is 25 % bigger.
                float scale = Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(300f, 3000f, screen.z)) * markerScale;
                if (m.Building.LotIndex == selectedLot)
                {
                    scale *= 1.25f;
                }

                m.Root.localScale = new Vector3(scale, scale, 1f);

                bool labels = showLabels && screen.z < LabelMaxDistance;
                if (m.Label.activeSelf != labels)
                {
                    m.Label.SetActive(labels);
                }

                if (m.Pulsing)
                {
                    m.Pulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.6f, phase);
                    Color c = m.StatusColor;
                    m.Pulse.color = new Color(c.r, c.g, c.b, 1f - phase);
                }
            }
        }

        private void CreateSuggestion()
        {
            GameObject go = new("SF Suggestion", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            suggestRoot = (RectTransform)go.transform;
            Center(suggestRoot, 0f, 0f, 140f, 140f);
            suggestOuter = Img(suggestRoot, UiSprites.Ring, Color.white, 140f, 140f);
            suggestRing = Img(suggestRoot, UiSprites.Ring, Color.white, 104f, 104f);
            Image pill = Img(suggestRoot, null, Palette.Pill, 420f, 52f, 0f, -92f);
            suggestText = MarkerText(pill.transform, 0f, 0f, 400f, 52f, 36, TMPro.TextAlignmentOptions.Center);
            suggestRoot.gameObject.SetActive(false);
        }

        private bool ToCanvas(Vector3 screen, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screen.x, screen.y), null, out local);
        }

        private static bool InsideCanvas(Vector2 local, Rect r)
        {
            const float margin = 150f;
            return local.x > r.xMin - margin && local.x < r.xMax + margin
                && local.y > r.yMin - margin && local.y < r.yMax + margin;
        }

        private void Bind(Marker m, BuildingReport report, ProblemTexts texts)
        {
            BuildingSnapshot b = report.Snapshot;
            m.Building = b;
            m.StatusColor = StatusColorOf(report);
            m.Ring.color = m.StatusColor;
            // The game's own picture of the building when it has one (white, as drawn); else the category glyph (dark).
            // The game's category icon first (cross, cap, shield...). The building's own picture only when there is none.
            Sprite category = iconOf != null ? iconOf(b.Category) : null;
            if (category != null)
            {
                m.Icon.sprite = category;
                m.Icon.color = Palette.Dark;
            }
            else
            {
                Sprite native = nativeOf != null ? nativeOf(b.NativeType) : null;
                m.Icon.sprite = native ?? UiSprites.Disc;
                m.Icon.color = native != null ? Color.white : Palette.Dark;
            }
            // The badge takes the game's colour of the service type; the glyph is dark on it.
            m.Badge.color = Palette.ForBuilding(b.Category, b.Kind);
            m.Level.text = LevelNumeral(b.Kind);
            m.Level.transform.parent.gameObject.SetActive(m.Level.text.Length > 0);
            string tip = TooltipOf?.Invoke(report);
            if (tip != null && tip != m.TipText)
            {
                m.TipText = tip;
                SGModUIResources.SetTooltip(m.Badge, tip);
            }
            m.Name.text = texts.BuildingName(report);
            m.Chip.color = m.StatusColor;
            m.ChipText.text = texts.Chip(report);
            m.ChipText.color = Palette.Dark;

            // Pulse only on critical buildings: red ones, and grey ones without service.
            m.Pulsing = report.Diagnosis.Severity == Severity.Critical || !report.IsOpen;
            m.Pulse.gameObject.SetActive(m.Pulsing);
        }

        /// <summary>Roman numeral of an education level: I primary, II secondary, III higher. Empty for other buildings. </summary>
        internal static string LevelNumeral(ServiceFinder.src.Core.Domain.ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceFinder.src.Core.Domain.ServiceKind.Elementary: return "I";
                case ServiceFinder.src.Core.Domain.ServiceKind.HighSchool: return "II";
                case ServiceFinder.src.Core.Domain.ServiceKind.University: return "III";
                default: return string.Empty;
            }
        }

        private static Color StatusColorOf(BuildingReport report)
        {
            return !report.IsOpen ? Palette.Grey : report.Diagnosis.Severity == Severity.Critical ? Palette.Red : Palette.ForUsage(report.Level);
        }

        private Marker NewMarker()
        {
            Marker m = new();
            GameObject go = new("SF Marker", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            m.Root = (RectTransform)go.transform;
            Center(m.Root, 0f, 0f, 130f, 130f);

            m.Pulse = Img(m.Root, UiSprites.Ring, Color.white, 130f, 130f);
            _ = Img(m.Root, UiSprites.Disc, Palette.DarkOutline, 104f, 104f);
            m.Ring = Img(m.Root, UiSprites.Ring, Color.white, 96f, 96f);
            m.Badge = Img(m.Root, UiSprites.Disc, Palette.Dark, 80f, 80f, 0f, 0f, true);
            // Education level badge (I, II, III) in a small dark pill at the top right of the badge.
            Image levelPill = Img(m.Root, null, Palette.Dark, 44f, 32f, 40f, 34f);
            m.Level = MarkerText(levelPill.transform, 0f, 0f, 44f, 32f, 28, TMPro.TextAlignmentOptions.Center);
            m.Level.color = Palette.InkOnActive;
            levelPill.gameObject.SetActive(false);
            m.Icon = Img(m.Root, UiSprites.Disc, Color.white, 46f, 46f);

            Button button = m.Badge.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = m.Badge;
            button.onClick.AddListener(() => { if (m.Building != null && onClick != null) { onClick(m.Building.LotIndex); } });

            // Label under the badge: dark pill with the name and a coloured chip with the usage.
            GameObject labelGo = new("Label", typeof(RectTransform));
            labelGo.transform.SetParent(m.Root, false);
            RectTransform label = (RectTransform)labelGo.transform;
            Center(label, 0f, -86f, 540f, 58f);
            m.Label = labelGo;
            Image pill = Img(label, null, Palette.Pill, 540f, 58f);
            m.Name = MarkerText(pill.transform, -64f, 0f, 328f, 58f, 42, TMPro.TextAlignmentOptions.Left);
            m.Chip = Img(pill.rectTransform, null, Color.white, 130f, 40f, 168f, 0f);
            m.ChipText = MarkerText(m.Chip.transform, 0f, 0f, 130f, 40f, 34, TMPro.TextAlignmentOptions.Center);
            return m;
        }

        private TMPro.TextMeshProUGUI MarkerText(Transform parent, float x, float y, float w, float h, int size, TMPro.TextAlignmentOptions align)
        {
            GameObject go = new("Text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            Center((RectTransform)go.transform, x, y, w, h);
            TextMeshProUGUI t = go.GetComponent<TMPro.TextMeshProUGUI>();
            if (font != null)
            {
                t.font = font;
            }

            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.richText = true;
            t.enableWordWrapping = false;
            t.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        private static Image Img(Transform parent, Sprite sprite, Color color, float w, float h, float x = 0f, float y = 0f, bool raycast = false)
        {
            GameObject go = new("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Center((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = raycast;
            return img;
        }

        private static void Center(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
