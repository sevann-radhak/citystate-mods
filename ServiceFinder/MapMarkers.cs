using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ServiceFinder
{
    // Markers drawn on a screen-space canvas: icon, status ring, name label and a pulse for problems.
    public class MapMarkers
    {
        private class Marker
        {
            public RectTransform root;
            public Image pulse, outline, ring, badge, icon;
            public GameObject label;
            public Image chip;
            public TMPro.TextMeshProUGUI name, chipText;
            public Building b;
            public bool pulsing;
        }

        private static readonly Color Dark = new(0.04f, 0.12f, 0.12f, 1f);
        private static readonly Color DarkOutline = new(0.02f, 0.06f, 0.06f, 1f);
        private static readonly Color Pill = new(0.04f, 0.12f, 0.12f, 0.92f);

        private GameObject host;
        private RectTransform canvasRect;
        private TMPro.TMP_FontAsset font;
        private Action<Building> onClick;
        private readonly List<Marker> pool = new();
        private int activeCount;
        private Building selected;

        public void Create(Action<Building> clickHandler)
        {
            onClick = clickHandler;
            host = new GameObject("Service Finder Overlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            CanvasScaler scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(3840f, 2160f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)host.transform;
            font = SGModUIResources._.label.font;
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

        // Shows one marker per building that passes the filter. Markers are reused between calls.
        public void Rebuild(List<Building> items, Category filter, bool show, Building sel)
        {
            selected = sel;
            activeCount = 0;
            if (host == null)
            {
                return;
            }

            if (show)
            {
                foreach (Building b in items)
                {
                    if (filter != null && b.cat != filter)
                    {
                        continue;
                    }

                    Marker m = activeCount < pool.Count ? pool[activeCount] : AddMarker();
                    activeCount++;
                    Bind(m, b);
                }
            }
            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < activeCount;
                if (pool[i].root.gameObject.activeSelf != on)
                {
                    pool[i].root.gameObject.SetActive(on);
                }
            }
        }

        // Called every frame after the camera has moved: puts each marker on its building.
        public void Project(ServiceFinderMod.Settings s, Camera cam)
        {
            if (host == null || cam == null)
            {
                return;
            }

            Rect r = canvasRect.rect;
            float t = Mathf.Repeat(Time.time, 1.6f) / 1.6f;   // Pulse phase, 1.6 s loop

            for (int i = 0; i < activeCount; i++)
            {
                Marker m = pool[i];
                Vector3 sp = cam.WorldToScreenPoint(m.b.pos + (Vector3.up * 30f));
                Vector2 local = Vector2.zero;
                bool visible = sp.z > 0f;
                if (visible)
                {
                    visible = RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(sp.x, sp.y), null, out local);
                }

                if (visible)
                {
                    visible = local.x > r.xMin - 150f && local.x < r.xMax + 150f && local.y > r.yMin - 150f && local.y < r.yMax + 150f;
                }

                if (!visible)
                {
                    if (m.root.gameObject.activeSelf)
                    {
                        m.root.gameObject.SetActive(false);
                    }

                    continue;
                }
                if (!m.root.gameObject.activeSelf)
                {
                    m.root.gameObject.SetActive(true);
                }

                m.root.anchoredPosition = local;
                float dist = sp.z;
                // Near: full size. Far: 60 %. The selected building is 25 % bigger.
                float sc = Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(300f, 3000f, dist)) * s.markerScale;
                if (m.b == selected)
                {
                    sc *= 1.25f;
                }

                m.root.localScale = new Vector3(sc, sc, 1f);

                bool labels = s.showLabels && dist < 4000f;
                if (m.label.activeSelf != labels)
                {
                    m.label.SetActive(labels);
                }

                if (m.pulsing)
                {
                    m.pulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.6f, t);
                    Color c = m.b.statusColor;
                    m.pulse.color = new Color(c.r, c.g, c.b, 1f - t);
                }
            }
        }

        private void Bind(Marker m, Building b)
        {
            m.b = b;
            m.ring.color = b.statusColor;
            m.icon.sprite = b.cat.icon ?? UiSprites.Disc;
            m.icon.color = b.cat.color;
            m.name.text = b.name;
            m.chip.color = b.statusColor;
            m.chipText.text = b.chip;
            m.chipText.color = Dark;
            // Pulse only on critical buildings: red ones, and grey ones without service.
            m.pulsing = b.dx.sev == Sev.Crit;
            m.pulse.gameObject.SetActive(m.pulsing);
        }

        private Marker AddMarker()
        {
            var m = new Marker();
            var go = new GameObject("SF Marker", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            m.root = (RectTransform)go.transform;
            Center(m.root, 0f, 0f, 130f, 130f);

            m.pulse = Img(m.root, UiSprites.Ring, Color.white, 130f, 130f);
            m.outline = Img(m.root, UiSprites.Disc, DarkOutline, 104f, 104f);
            m.ring = Img(m.root, UiSprites.Ring, Color.white, 96f, 96f);
            m.badge = Img(m.root, UiSprites.Disc, Dark, 80f, 80f, 0f, 0f, true);
            m.icon = Img(m.root, UiSprites.Disc, Color.white, 46f, 46f);

            Button btn = m.badge.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = m.badge;
            btn.onClick.AddListener(() => { if (m.b != null && onClick != null) { onClick(m.b); } });

            // Label under the badge: dark pill with the name and a coloured chip with the usage.
            var lblGo = new GameObject("Label", typeof(RectTransform));
            lblGo.transform.SetParent(m.root, false);
            var lbl = (RectTransform)lblGo.transform;
            Center(lbl, 0f, -86f, 540f, 58f);
            m.label = lblGo;
            Image pill = Img(lbl, null, Pill, 540f, 58f);
            m.name = MarkerText(pill.transform, -64f, 0f, 328f, 58f, 42, TMPro.TextAlignmentOptions.Left);
            m.chip = Img(pill.rectTransform, null, Color.white, 130f, 40f, 168f, 0f);
            m.chipText = MarkerText(m.chip.transform, 0f, 0f, 130f, 40f, 34, TMPro.TextAlignmentOptions.Center);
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

        private static Image Img(Transform parent, Sprite s, Color c, float w, float h, float x = 0f, float y = 0f, bool ray = false)
        {
            var go = new GameObject("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Center((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = s;
            img.color = c;
            img.preserveAspect = true;
            img.raycastTarget = ray;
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
