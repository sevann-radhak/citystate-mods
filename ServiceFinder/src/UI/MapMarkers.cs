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
        }

        private readonly List<Marker> pool = new();
        private GameObject host;
        private RectTransform canvasRect;
        private TMPro.TMP_FontAsset font;
        private Action<int> onClick;
        private Func<Category, Sprite> iconOf;
        private int activeCount;
        private int selectedLot = -1;

        /// <summary>Builds the overlay canvas. Clicks report the lot index of the building.</summary>
        public void Create(Action<int> clickHandler, Func<Category, Sprite> iconLookup)
        {
            onClick = clickHandler;
            iconOf = iconLookup;
            host = new GameObject("Service Finder Overlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            CanvasScaler scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(3840f, 2160f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)host.transform;
            font = SGModUIResources._ != null ? SGModUIResources._.label.font : null;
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
        public void Rebuild(IReadOnlyList<BuildingReport> buildings, ProblemTexts texts, Category? filter, bool show, int selected)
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
                    if (filter.HasValue && report.Category != filter.Value)
                    {
                        continue;
                    }

                    Marker marker = activeCount < pool.Count ? pool[activeCount] : AddMarker();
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

        /// <summary>Called every frame after the camera has moved: puts each marker on its building.</summary>
        public void Project(bool showLabels, float markerScale, Camera cam)
        {
            if (host == null || cam == null)
            {
                return;
            }

            Rect rect = canvasRect.rect;
            float phase = Mathf.Repeat(Time.time, PulseSeconds) / PulseSeconds;

            for (int i = 0; i < activeCount; i++)
            {
                Marker m = pool[i];
                var world = new Vector3(m.Building.X, m.Building.Y + 30f, m.Building.Z);
                Vector3 screen = cam.WorldToScreenPoint(world);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect);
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
            m.Icon.sprite = iconOf != null && iconOf(b.Category) != null ? iconOf(b.Category) : UiSprites.Disc;
            m.Icon.color = Palette.ForCategory(b.Category);
            m.Name.text = texts.BuildingName(report);
            m.Chip.color = m.StatusColor;
            m.ChipText.text = texts.Chip(report);
            m.ChipText.color = Palette.Dark;

            // Pulse only on critical buildings: red ones, and grey ones without service.
            m.Pulsing = report.Diagnosis.Severity == Severity.Critical || !report.IsOpen;
            m.Pulse.gameObject.SetActive(m.Pulsing);
        }

        /// <summary>Closed buildings are grey, critical ones red, the rest use the usage band.</summary>
        private static Color StatusColorOf(BuildingReport report)
        {
            if (!report.IsOpen)
            {
                return Palette.Grey;
            }

            return report.Diagnosis.Severity == Severity.Critical ? Palette.Red : Palette.ForUsage(report.Level);
        }

        private Marker AddMarker()
        {
            var m = new Marker();
            var go = new GameObject("SF Marker", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            m.Root = (RectTransform)go.transform;
            Center(m.Root, 0f, 0f, 130f, 130f);

            m.Pulse = Img(m.Root, UiSprites.Ring, Color.white, 130f, 130f);
            _ = Img(m.Root, UiSprites.Disc, Palette.DarkOutline, 104f, 104f);
            m.Ring = Img(m.Root, UiSprites.Ring, Color.white, 96f, 96f);
            m.Badge = Img(m.Root, UiSprites.Disc, Palette.Dark, 80f, 80f, 0f, 0f, true);
            m.Icon = Img(m.Root, UiSprites.Disc, Color.white, 46f, 46f);

            Button button = m.Badge.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = m.Badge;
            button.onClick.AddListener(() => { if (m.Building != null && onClick != null) { onClick(m.Building.LotIndex); } });

            // Label under the badge: dark pill with the name and a coloured chip with the usage.
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(m.Root, false);
            var label = (RectTransform)labelGo.transform;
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
            var go = new GameObject("Text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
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
            var go = new GameObject("Img", typeof(RectTransform), typeof(Image));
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
