using CityAdvisor.src.Core.Fleet;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// One small screen icon per vehicle (SPEC v8.4), on the canvas of the building markers and under them: a disc in
    /// the colour of the category with a white ring (a bus: the ring in its line colour) and the category glyph. The
    /// icon is 6 m above TrafficAgent.lanePosition and glides between two reads in 0.25 s. Pooled.
    /// </summary>
    public sealed class VehicleMarkers
    {
        /// <summary>The icon size in canvas units: 44 on the 3840 x 2160 canvas is 22 px on a 1080p screen.</summary>
        public const float Size = 44f;
        public const float HighlightScale = 1.6f;
        public const float HighlightSeconds = 5f;
        public const float GlideSeconds = 0.25f;
        public const float Lift = 6f;
        private const float HoverReach = 18f;   // Canvas units from the icon centre

        /// <summary>What a marker shows. Colours are chosen by the caller.</summary>
        public readonly struct Look
        {
            public Look(Color fill, Color ring, Sprite glyph)
            {
                Fill = fill;
                Ring = ring;
                Glyph = glyph;
            }

            public Color Fill { get; }
            public Color Ring { get; }
            public Sprite Glyph { get; }
        }

        private sealed class Marker
        {
            public RectTransform Root;
            public Image Ring, Fill, Glyph;
            public VehicleSnapshot Vehicle;
            public Vector3 From, To;
            public bool Used;
        }

        private readonly List<Marker> pool = new();
        private readonly Dictionary<int, Marker> byAgent = new();
        private RectTransform layer;
        private MapMarkers map;
        private Action<VehicleSnapshot> onClick;
        private float readTime;
        private int activeCount;
        private int highlightLot = -1;
        private float highlightUntil;

        /// <summary>Icons on the map now.</summary>
        public int ActiveCount => activeCount;

        /// <summary>The vehicle under the mouse after the last <see cref="Project"/>, if any.</summary>
        public VehicleSnapshot? Hovered { get; private set; }

        /// <summary>The lot whose vehicles are drawn bigger now; -1 when none.</summary>
        public int HighlightLot => Time.unscaledTime < highlightUntil ? highlightLot : -1;

        public void Create(MapMarkers markers, Action<VehicleSnapshot> clickHandler)
        {
            Destroy();
            map = markers;
            onClick = clickHandler;
            RectTransform canvas = markers.CanvasRect;
            if (canvas == null)
            {
                return;
            }

            GameObject go = new("CA Vehicles", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.transform.SetAsFirstSibling();   // Under the building markers, like the focus rings
            layer = (RectTransform)go.transform;
            layer.anchorMin = layer.anchorMax = layer.pivot = new Vector2(0.5f, 0.5f);
            layer.anchoredPosition = Vector2.zero;
            layer.sizeDelta = Vector2.zero;
        }

        public void Destroy()
        {
            if (layer != null)
            {
                UnityEngine.Object.Destroy(layer.gameObject);
            }

            layer = null;
            pool.Clear();
            byAgent.Clear();
            activeCount = 0;
            Hovered = null;
        }

        /// <summary>Draws the vehicles of a lot bigger for <see cref="HighlightSeconds"/>.</summary>
        public void Highlight(int lotIndex)
        {
            highlightLot = lotIndex;
            highlightUntil = Time.unscaledTime + HighlightSeconds;
        }

        /// <summary>
        /// The vehicles of a new read. An icon that was on the map glides from where it is to the new place; a new
        /// one starts there.
        /// </summary>
        public void Set(IReadOnlyList<VehicleSnapshot> vehicles, Func<VehicleSnapshot, Look> lookOf)
        {
            if (layer == null)
            {
                return;
            }

            float t = Glide();
            foreach (Marker m in pool)
            {
                m.Used = false;
            }

            // First the vehicles that already have an icon: it glides on from where it is now.
            Dictionary<int, Marker> next = new();
            List<VehicleSnapshot> fresh = new();
            foreach (VehicleSnapshot v in vehicles)
            {
                if (byAgent.TryGetValue(v.AgentIndex, out Marker m) && !m.Used)
                {
                    m.Used = true;
                    m.From = m.Root.gameObject.activeSelf ? Vector3.Lerp(m.From, m.To, t) : new Vector3(v.X, v.Y + Lift, v.Z);
                    Bind(m, v, lookOf);
                    next[v.AgentIndex] = m;
                }
                else if (!next.ContainsKey(v.AgentIndex))
                {
                    fresh.Add(v);
                }
            }

            // Then the new vehicles take the free icons.
            Stack<Marker> free = new();
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (!pool[i].Used)
                {
                    free.Push(pool[i]);
                }
            }
            foreach (VehicleSnapshot v in fresh)
            {
                Marker m;
                if (free.Count > 0)
                {
                    m = free.Pop();
                }
                else
                {
                    m = NewMarker();
                    pool.Add(m);
                }
                m.Used = true;
                m.From = new Vector3(v.X, v.Y + Lift, v.Z);
                Bind(m, v, lookOf);
                next[v.AgentIndex] = m;
            }

            byAgent.Clear();
            foreach (KeyValuePair<int, Marker> pair in next)
            {
                byAgent[pair.Key] = pair.Value;
            }
            activeCount = next.Count;
            foreach (Marker m in pool)
            {
                if (!m.Used && m.Root.gameObject.activeSelf)
                {
                    m.Root.gameObject.SetActive(false);
                }
            }
            readTime = Time.unscaledTime;
        }

        public void Clear()
        {
            foreach (Marker m in pool)
            {
                m.Used = false;
                if (m.Root.gameObject.activeSelf)
                {
                    m.Root.gameObject.SetActive(false);
                }
            }
            byAgent.Clear();
            activeCount = 0;
            Hovered = null;
        }

        /// <summary>Puts each icon on its vehicle for this frame. An icon under the open panel is hidden.</summary>
        public void Project(Camera cam, RectTransform panel, float markerScale)
        {
            Hovered = null;
            if (layer == null || cam == null || activeCount == 0)
            {
                return;
            }

            Rect rect = map.CanvasRect.rect;
            Rect? under = map.PanelArea(panel);
            float t = Glide();
            int lot = HighlightLot;
            bool hoverable = map.ToCanvas(Input.mousePosition, out Vector2 mouse);
            float best = float.MaxValue;
            foreach (Marker m in pool)
            {
                if (!m.Used)
                {
                    continue;
                }

                Vector3 screen = cam.WorldToScreenPoint(Vector3.Lerp(m.From, m.To, t));
                Vector2 local = default;
                bool visible = screen.z > 0f && map.ToCanvas(screen, out local) && MapMarkers.InsideCanvas(local, rect)
                    && !(under.HasValue && MapMarkers.Covered(local, under.Value));
                if (m.Root.gameObject.activeSelf != visible)
                {
                    m.Root.gameObject.SetActive(visible);
                }
                if (!visible)
                {
                    continue;
                }

                m.Root.anchoredPosition = local;
                float scale = Mathf.Lerp(1f, 0.75f, Mathf.InverseLerp(300f, 3000f, screen.z)) * markerScale;
                if (m.Vehicle.OwnerLot == lot)
                {
                    scale *= HighlightScale;
                    m.Root.SetAsLastSibling();
                }
                m.Root.localScale = new Vector3(scale, scale, 1f);

                if (hoverable)
                {
                    float reach = HoverReach * scale;
                    float d = (local - mouse).sqrMagnitude;
                    if (d < reach * reach && d < best)
                    {
                        best = d;
                        Hovered = m.Vehicle;
                    }
                }
            }
        }

        /// <summary>The place of a vehicle's icon now (it glides between reads), 6 m above the road. False without an icon.</summary>
        public bool TryWorldOf(int agentIndex, out Vector3 world)
        {
            if (byAgent.TryGetValue(agentIndex, out Marker m) && m.Used)
            {
                world = Vector3.Lerp(m.From, m.To, Glide());
                return true;
            }

            world = default;
            return false;
        }

        /// <summary>0 at a read, 1 after <see cref="GlideSeconds"/>.</summary>
        private float Glide()
        {
            return Mathf.Clamp01((Time.unscaledTime - readTime) / GlideSeconds);
        }

        private static void Bind(Marker m, VehicleSnapshot v, Func<VehicleSnapshot, Look> lookOf)
        {
            m.To = new Vector3(v.X, v.Y + Lift, v.Z);
            m.Vehicle = v;
            Look look = lookOf(v);
            m.Ring.color = look.Ring;
            m.Fill.color = look.Fill;
            Sprite glyph = look.Glyph ?? UiSprites.Disc;
            if (m.Glyph.sprite != glyph)
            {
                m.Glyph.sprite = glyph;
            }
        }

        private Marker NewMarker()
        {
            Marker m = new();
            GameObject go = new("CA Vehicle", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            m.Root = (RectTransform)go.transform;
            Center(m.Root, Size);
            m.Ring = Img(m.Root, UiSprites.Disc, Color.white, Size, true);
            m.Fill = Img(m.Root, UiSprites.Disc, Color.grey, Size - 10f, false);
            m.Glyph = Img(m.Root, UiSprites.Disc, Palette.Dark, Size * 0.5f, false);

            _ = m.Ring.gameObject.AddComponent<WheelThrough>();   // 2.2.1: the wheel zooms over the icon, the click stays with it
            Button button = m.Ring.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = m.Ring;
            button.onClick.AddListener(() => { if (m.Used) { onClick?.Invoke(m.Vehicle); } });
            go.SetActive(false);
            return m;
        }

        private static Image Img(Transform parent, Sprite sprite, Color color, float size, bool raycast)
        {
            GameObject go = new("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Center((RectTransform)go.transform, size);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = raycast;
            return img;
        }

        private static void Center(RectTransform rt, float size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
        }
    }
}
