using System;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The common parts of the "copper and glass" look (2.0.0). Top-left origin, y down, in the units of the game's canvas, like ServicePanel.Box.
    /// The windows take every colour from Palette and every shape from here or from UiSprites.
    /// </summary>
    internal static class Ui
    {
        public const float GlassRadius = 36f;
        public const float FriezeHeight = 20f;

        /// <summary>How much the title of a window goes down, so it is clear of the frieze.</summary>
        public const float TitleDrop = 16f;

        /// <summary>The size of a <see cref="Switch"/>.</summary>
        public const float SwitchWidth = 104f, SwitchHeight = 56f;

        /// <summary>The height a <see cref="SectionTitle"/> takes, with its line.</summary>
        public const float SectionTitleHeight = 48f;

        // ---------- Windows ----------

        /// <summary>
        /// The look of a window made by the game (CreateWindow): the frame of the game is clear, glass and a frieze go behind the content.
        /// Nothing of the game is destroyed or switched off, so the drag and the close button work as before. Call it one time for each window.
        /// </summary>
        public static void Window(RectTransform window)
        {
            Image frame = window.GetComponent<Image>();
            if (frame != null)
            {
                Color c = frame.color;
                frame.color = new Color(c.r, c.g, c.b, 0f);
            }

            Image glass = Glass(window, 0f, 0f);
            RectTransform g = glass.rectTransform;
            g.anchorMin = Vector2.zero;
            g.anchorMax = Vector2.one;
            g.offsetMin = Vector2.zero;
            g.offsetMax = Vector2.zero;
            Frieze(g);
            Title(window);
        }

        /// <summary>
        /// The glass behind a card that is not a window of the game: the first child of its root. It takes the mouse, so clicks do not reach the map.
        /// A card that knows its height at the end can call this last, or set the size of the returned image.
        /// </summary>
        public static Image Glass(RectTransform root, float w, float h, float radius = GlassRadius)
        {
            // The corner is set for the radius asked, not for this size: a window gives the size later.
            Image glass = ServicePanel.RoundedBox(root, 0f, 0f, Mathf.Max(w, 2f * radius), Mathf.Max(h, 2f * radius), Color.white, radius);
            glass.rectTransform.sizeDelta = new Vector2(w, h);
            glass.name = "Glass";
            glass.raycastTarget = true;
            Shade(glass, Palette.GlassTop, Palette.GlassBottom);
            glass.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            glass.transform.SetAsFirstSibling();
            return glass;
        }

        /// <summary>The border motif along the top of the glass, clear of the round corners.</summary>
        private static void Frieze(RectTransform glass)
        {
            Image frieze = ServicePanel.Box(glass, 0f, 0f, 0f, FriezeHeight, Palette.FriezeLine, null, UiSprites.Frieze);
            frieze.type = Image.Type.Tiled;
            frieze.pixelsPerUnitMultiplier = UiSprites.FriezeTileHeight / (FriezeHeight * Mathf.Max(0.01f, frieze.pixelsPerUnit));   // One tile in the height
            RectTransform f = frieze.rectTransform;
            f.anchorMin = new Vector2(0f, 1f);
            f.anchorMax = Vector2.one;
            f.pivot = new Vector2(0.5f, 1f);
            f.anchoredPosition = Vector2.zero;
            f.sizeDelta = new Vector2(-2f * GlassRadius, FriezeHeight);
        }

        private static void Title(RectTransform window)
        {
            RectTransform title = ServicePanel.FindChild(window, "Title") as RectTransform;
            if (title == null)
            {
                return;
            }

            title.anchoredPosition += new Vector2(0f, -TitleDrop);
            Image bar = title.GetComponent<Image>();
            if (bar == null)
            {
                bar = title.gameObject.AddComponent<Image>();
            }
            bar.color = Color.clear;
            bar.raycastTarget = true;   // The handle to drag the window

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
            CloseLook(title);
        }

        /// <summary>
        /// The game's close button is grey on grey in the light theme. A disc and a line of the mod go over it, without taking the mouse:
        /// the button and its click stay the game's. The dark theme keeps the look of the game.
        /// </summary>
        private static void CloseLook(RectTransform title)
        {
            Button close = title.GetComponentInChildren<Button>(true);
            if (close == null || Palette.IsDark)
            {
                return;
            }

            const float smallest = 56f, line = 6f;
            Rect r = ((RectTransform)close.transform).rect;
            float size = Mathf.Max(smallest, Mathf.Min(r.width, r.height)), wide = size * 0.4f;
            RectTransform look = ServicePanel.NewContainer(close.transform, (r.width - size) / 2f, (r.height - size) / 2f, size, size);
            _ = ServicePanel.BorderedBox(look, 0f, 0f, size, size, Palette.ButtonBackground, Palette.Border, null, ServicePanel.BorderWidth, size / 2f);
            _ = ServicePanel.RoundedBox(look, (size - wide) / 2f, (size - line) / 2f, wide, line, Palette.Accent, line / 2f);
            foreach (Image image in look.GetComponentsInChildren<Image>(true))
            {
                image.raycastTarget = false;
            }
        }

        /// <summary>A scroll list without a background of its own. It still takes the mouse, for the scroll wheel.</summary>
        public static void ClearList(ScrollRect list)
        {
            Image background = list.GetComponent<Image>();
            if (background == null)
            {
                return;
            }

            background.sprite = null;
            // A Mask on the same object cuts the rows with the alpha of this image: 0 would hide them all.
            Color almostClear = Palette.GlassTop;
            almostClear.a = 1f / 255f;
            background.color = list.GetComponent<Mask>() != null ? almostClear : Color.clear;
            background.raycastTarget = true;
        }

        /// <summary>A vertical gradient on an image. The image must be white: the gradient is its colour.</summary>
        public static void Shade(Image image, Color top, Color bottom)
        {
            Gradient gradient = image.gameObject.AddComponent<Gradient>();
            gradient.Top = top;
            gradient.Bottom = bottom;
        }

        // ---------- Gauges ----------

        /// <summary>A disc, its empty line, the line of the use (0 to 1) in the colour of the state, and an icon. Returns the container.</summary>
        public static RectTransform Gauge(Transform parent, float x, float y, float size, float share, Color state, Sprite icon, Color iconColour)
        {
            RectTransform r = GaugeRing(parent, x, y, size, share, state);
            Icon(r, size, icon, iconColour);
            return r;
        }

        /// <summary>The same gauge with a number in place of the icon. The text can have tags and a second line; it shrinks to fit.</summary>
        public static RectTransform GaugeText(Transform parent, float x, float y, float size, float share, Color state, string text)
        {
            RectTransform r = GaugeRing(parent, x, y, size, share, state);
            float w = size * 0.72f, h = size * 0.6f;   // Inside the line
            _ = ServicePanel.Text(r, "<b>" + text + "</b>", (size - w) / 2f, (size - h) / 2f, (int)w, (int)h, Mathf.RoundToInt(size * 0.24f),
                TMPro.TextAlignmentOptions.Center);
            return r;
        }

        /// <summary>A disc with a whole ring and an icon: for a thing that has no use to show.</summary>
        public static RectTransform IconDisc(Transform parent, float x, float y, float size, Color ring, Sprite icon, Color iconColour)
        {
            RectTransform r = ServicePanel.NewContainer(parent, x, y, size, size);
            _ = ServicePanel.Box(r, 0f, 0f, size, size, Palette.ButtonBackground, null, UiSprites.GaugeDisc);
            _ = ServicePanel.Box(r, 0f, 0f, size, size, ring, null, UiSprites.GaugeRing);
            Icon(r, size, icon, iconColour);
            return r;
        }

        private static RectTransform GaugeRing(Transform parent, float x, float y, float size, float share, Color state)
        {
            RectTransform r = ServicePanel.NewContainer(parent, x, y, size, size);
            _ = ServicePanel.Box(r, 0f, 0f, size, size, Palette.ButtonBackground, null, UiSprites.GaugeDisc);
            _ = ServicePanel.Box(r, 0f, 0f, size, size, Palette.Track, null, UiSprites.GaugeTrack);
            _ = ServicePanel.Box(r, 0f, 0f, size, size, state, null, UiSprites.GaugeArc(share));
            return r;
        }

        private static void Icon(Transform parent, float size, Sprite icon, Color colour)
        {
            if (icon != null)
            {
                float s = size * 0.5f;
                _ = ServicePanel.Box(parent, (size - s) / 2f, (size - s) / 2f, s, s, colour, null, icon);
            }
        }

        // ---------- Controls ----------

        /// <summary>A round button with a symbol; copper when it is active. Returns the inner image, like ServicePanel.MakeButton.</summary>
        public static Image RoundButton(Transform parent, float x, float y, float size, Sprite sprite, Action onClick, string tooltip, bool active = false)
        {
            Image button = ServicePanel.MakeButton(parent, null, x, y, size, size, 30, onClick, active);
            float inner = size - (2f * ServicePanel.BorderWidth), s = size * 0.5f;
            _ = ServicePanel.Box(button.transform, (inner - s) / 2f, (inner - s) / 2f, s, s, active ? Palette.InkOnActive : Palette.Accent, null, sprite);
            if (!string.IsNullOrEmpty(tooltip))
            {
                SGModUIResources.SetTooltip(button, tooltip);
            }
            return button;
        }

        /// <summary>
        /// A switch: copper with the ball at the right when it is on. When it is not enabled a click does nothing; put its tooltip on the returned image.
        /// It does not repaint itself: build it again after the change.
        /// </summary>
        public static Image Switch(Transform parent, float x, float y, bool on, bool enabled, Action onClick)
        {
            bool copper = on && enabled;
            Image track = ServicePanel.RoundedBox(parent, x, y, SwitchWidth, SwitchHeight, copper ? Color.white : Palette.Track, SwitchHeight / 2f,
                enabled ? onClick : null);
            track.raycastTarget = true;   // Also when it is off limits: for the tooltip
            if (copper)
            {
                Shade(track, Palette.AccentTop, Palette.AccentBottom);
            }

            const float ball = 44f, gap = (SwitchHeight - ball) / 2f;
            _ = ServicePanel.Box(track.transform, on ? SwitchWidth - gap - ball : gap, gap, ball, ball,
                copper ? Palette.InkOnActive : enabled ? Palette.InkMuted : Palette.Border, null, UiSprites.GaugeDisc);
            return track;
        }

        // ---------- Lines and titles ----------

        /// <summary>A thin line between two rows.</summary>
        public static Image Divider(Transform parent, float x, float y, float w)
        {
            return ServicePanel.Box(parent, x, y, w, 2f, Palette.DividerLine);
        }

        /// <summary>
        /// The title of a section, with a line below it. It takes <see cref="SectionTitleHeight"/>. <paramref name="room"/> is the space at the right
        /// for a (?) or a button: the text ends before it, and the line keeps the whole width.
        /// </summary>
        public static TMPro.TextMeshProUGUI SectionTitle(Transform parent, string text, float x, float y, float w, float room = 0f)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(parent, "<b>" + text + "</b>", x, y, (int)(w - room), 42, 30);
            label.color = Palette.TextInk(Palette.Accent);
            _ = Divider(parent, x, y + SectionTitleHeight - 2f, w);
            return label;
        }
    }
}
