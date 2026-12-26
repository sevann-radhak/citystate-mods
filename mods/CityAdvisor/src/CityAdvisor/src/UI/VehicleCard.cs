using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Layout;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The card of the chosen vehicle (SPEC v8.5, 1c), on its own canvas (1.8.1). The same window kit and
    /// colours as the panel: a teal title bar with the vehicle icon, its title ("Bus · Line 2") and a close button;
    /// a state chip; rows with a small grey label over the value; the bus bar of the line; the buttons "Go to
    /// destination", "Show route" and "Follow". The texts wrap. It opens beside the vehicle and stays inside the
    /// screen; after the player drags it by the title bar it stays where it was put. The texts come from the caller.
    /// </summary>
    public sealed class VehicleCard
    {
        /// <summary>Canvas units: 280 px at the panel's 2 × scale.</summary>
        public const float Width = 560f;

        private const float Pad = 20f;
        private const float HeadHeight = 156f;   // The disc of 116 with its margins: the title bar that drags the card
        private const float DiscSize = 116f;
        private const float CloseSize = 56f;
        private const float ButtonHeight = 54f;
        private const float Gap = 60f;   // Canvas units between the vehicle and the card
        private const int LabelSize = 26;  // 13 px
        private const float LabelHeight = 34f;
        private const float ValueHeight = 40f;
        private const int ValueSize = 30;  // 15 px

        private RectTransform root;
        private Action onFollow, onClose, onDestination, onRoute;
        private Vector3 lastWorld;
        private bool hasWorld;
        private bool dragged;
        private string shownKey;
        private float height = 300f;

        public bool IsShown => root != null && root.gameObject.activeSelf;

        public void Create(RectTransform canvas, Action followClicked, Action closeClicked, Action destinationClicked, Action routeClicked)
        {
            Destroy();
            if (canvas == null)
            {
                return;
            }

            onFollow = followClicked;
            onClose = closeClicked;
            onDestination = destinationClicked;
            onRoute = routeClicked;
            GameObject go = new("CA Vehicle Card", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            root = (RectTransform)go.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(Width, height);
            go.SetActive(false);
        }

        public void Destroy()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }

            root = null;
            hasWorld = false;
            dragged = false;
            shownKey = null;
        }

        /// <summary>
        /// Fills the card. Rebuilt only when a text changes. <paramref name="canFollow"/> false greys the "Follow"
        /// button (parked or gone vehicle).
        /// </summary>
        public void Set(VehicleCardModel model, Sprite icon, Color? lineColour, string note, string followText, bool canFollow,
            bool following, string destinationText, string routeText, bool routeShown)
        {
            if (root == null || model == null)
            {
                return;
            }

            StringBuilder key = new StringBuilder()
                .Append(model.Title).Append('|').Append(model.Chip).Append('|').Append(model.Speed).Append('|').Append(model.BarLabel).Append('|')
                .Append(model.BarFill?.ToString("0.00") ?? "-").Append('|').Append(note).Append('|').Append(followText)
                .Append(canFollow).Append(following).Append(routeShown).Append(model.ShowsRouteButtons).Append(lineColour.HasValue)
                .Append(ServicePanel.TextScale.ToString("0.00")).Append((int)Palette.Theme);   // A new theme builds the card again
            foreach (CardRow row in model.Rows)
            {
                key.Append('|').Append(row.Label).Append('=').Append(row.Value);
            }
            if (key.ToString() == shownKey)
            {
                return;
            }

            shownKey = key.ToString();
            Build(model, icon, lineColour, note, followText, canFollow, following, destinationText, routeText, routeShown);
        }

        /// <summary>1.8.0: true when the screen point (pixels) is on the card. A click there is City Advisor's own.</summary>
        public bool ContainsScreenPoint(Vector2 point)
        {
            return root != null && root.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(root, point, null);
        }

        public void Hide()
        {
            hasWorld = false;
            dragged = false;
            if (root != null && root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Puts the card beside the vehicle for this frame. Without a place (the vehicle is gone) the card stays at the
        /// last one. A card the player dragged stays where it is. The card is kept inside the canvas.
        /// 1.8.1: it stands above the game's bottom bar and beside the open windows (canvas units).
        /// </summary>
        public void Project(MapMarkers map, Camera cam, Vector3? world, IReadOnlyList<Box> windows)
        {
            if (root == null || cam == null)
            {
                return;
            }

            if (world.HasValue)
            {
                lastWorld = world.Value;
                hasWorld = true;
            }
            if (!hasWorld)
            {
                return;
            }

            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
            }

            Rect rect = map.CanvasRect.rect;
            var area = new Box(rect.xMin, rect.yMin, rect.xMax, rect.yMax);
            (float X, float Y) place;
            if (dragged)
            {
                place = VehicleCardPlace.Inside(area, root.anchoredPosition.x, root.anchoredPosition.y, Width, height);
            }
            else
            {
                Vector3 screen = cam.WorldToScreenPoint(lastWorld);
                place = screen.z > 0f && map.ToCanvas(screen, out Vector2 local)
                    ? VehicleCardPlace.Beside(area, windows, local.x, local.y, Width, height, Gap)
                    : VehicleCardPlace.Inside(area, 0f, rect.yMin, Width, height);   // Behind the camera: bottom centre
            }
            root.anchoredPosition = new Vector2(place.X, place.Y);
            root.SetAsLastSibling();
        }

        /// <summary>A new vehicle: the card opens beside it again.</summary>
        public void ResetPlace()
        {
            dragged = false;
        }

        private void Build(VehicleCardModel model, Sprite icon, Color? lineColour, string note, string followText, bool canFollow,
            bool following, string destinationText, string routeText, bool routeShown)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            }

            // Head: the icon in a disc of the state's colour, the title, the state. The bar is transparent: it is the handle to drag the card.
            Image bar = ServicePanel.Box(root, 0f, 0f, Width, HeadHeight, Color.clear);
            bar.preserveAspect = false;
            bar.raycastTarget = true;
            CardDrag drag = bar.gameObject.AddComponent<CardDrag>();
            drag.Target = root;
            drag.Moved = () => dragged = true;
            Color state = StateInk(model.ChipKind);
            _ = Ui.IconDisc(bar.transform, Pad, 20f, DiscSize, state, icon, Palette.Ink);
            float titleX = Pad + DiscSize + 20f;
            float titleWidth = Width - Pad - CloseSize - 12f - titleX;
            TMPro.TextMeshProUGUI title = ServicePanel.Text(bar.transform, "<b>" + model.Title + "</b>", titleX, 24f, (int)titleWidth, 48, 34);
            title.raycastTarget = false;

            // State and speed on one line. None when the vehicle is gone: its state is not known.
            if (!string.IsNullOrEmpty(model.Chip))
            {
                string stateLine = model.Speed == null ? model.Chip : model.Chip + "  \u00B7  " + model.Speed;
                TMPro.TextMeshProUGUI chip = ServicePanel.Text(bar.transform, "<b>" + stateLine + "</b>", titleX, 78f, (int)titleWidth, 40, 28);
                chip.color = Palette.TextInk(state);
                chip.raycastTarget = false;
            }
            _ = Ui.RoundButton(bar.transform, Width - Pad - CloseSize, 20f, CloseSize, UiSprites.Close, () => onClose?.Invoke(), null);

            float y = HeadHeight + 4f;

            // Rows: the name on the left and the value beside it. A value too long for its column goes under the name, as before.
            float textWidth = Width - (2f * Pad);
            float nameColumn = textWidth * 0.4f;
            float valueColumn = textWidth - nameColumn - 12f;
            for (int i = 0; i < model.Rows.Count; i++)
            {
                CardRow row = model.Rows[i];
                bool dot = i == 0 && lineColour.HasValue;
                float dotWidth = dot ? 30f : 0f;
                if (Wide(row.Value, ValueSize) + dotWidth <= valueColumn - 4f)
                {
                    TMPro.TextMeshProUGUI name = ServicePanel.Text(root, row.Label, Pad, y + 6f, (int)nameColumn, (int)LabelHeight, LabelSize);
                    name.color = Palette.TextInk(Palette.InkMuted);
                    float x = Pad + nameColumn + 12f;
                    if (dot)
                    {
                        _ = ServicePanel.Box(root, x, y + 15f, 22f, 22f, lineColour.Value, null, UiSprites.Disc);
                    }
                    _ = ServicePanel.Text(root, row.Value, x + dotWidth, y + 4f, (int)(valueColumn - dotWidth), (int)ValueHeight, ValueSize);
                    y += ValueHeight + 10f;
                    continue;
                }

                TMPro.TextMeshProUGUI label = ServicePanel.Text(root, row.Label, Pad, y, (int)textWidth, (int)LabelHeight, LabelSize);
                label.color = Palette.TextInk(Palette.InkMuted);
                y += LabelHeight;

                float valueX = dot ? Pad + 30f : Pad;
                if (dot)
                {
                    _ = ServicePanel.Box(root, Pad, y + 9f, 22f, 22f, lineColour.Value, null, UiSprites.Disc);
                }
                TMPro.TextMeshProUGUI value = ServicePanel.Text(root, row.Value, valueX, y, (int)(textWidth - (valueX - Pad)), (int)ValueHeight, ValueSize, wrap: true);
                value.enableAutoSizing = false;
                value.fontSize = ServicePanel.Scaled(ValueSize);
                value.overflowMode = TMPro.TextOverflowModes.Overflow;
                float h = Mathf.Max(ValueHeight, Mathf.Ceil(value.GetPreferredValues(row.Value, textWidth - (valueX - Pad), 0f).y) + 2f);
                value.rectTransform.sizeDelta = new Vector2(textWidth - (valueX - Pad), h);
                y += h + 8f;
            }

            // The bus bar: buses on the line against the game's optimal number.
            if (model.BarFill.HasValue)
            {
                TMPro.TextMeshProUGUI barLabel = ServicePanel.Text(root, model.BarLabel, Pad, y, (int)textWidth, (int)LabelHeight, LabelSize);
                barLabel.color = Palette.TextInk(Palette.InkMuted);
                y += LabelHeight + 2f;
                _ = ServicePanel.RoundedBox(root, Pad, y, textWidth, 16f, Palette.Track, 8f);
                float fill = Mathf.Clamp01(model.BarFill.Value);
                if (fill > 0f)
                {
                    _ = ServicePanel.RoundedBox(root, Pad, y, Mathf.Max(16f, textWidth * fill), 16f, lineColour ?? Palette.ActiveButton, 8f);
                }
                y += 28f;
            }

            if (!string.IsNullOrEmpty(note))
            {
                TMPro.TextMeshProUGUI noteText = ServicePanel.Text(root, "<i>" + note + "</i>", Pad, y, (int)textWidth, 40, 26, wrap: true);
                noteText.color = Palette.TextInk(Palette.InkAmber);
                y += 44f;
            }

            // Buttons: "Follow" first, in copper; then "Show route" and "Go to destination" in the same line when all three fit.
            y += 6f;
            bool follows = canFollow || following;
            if (model.ShowsRouteButtons)
            {
                const float gap = 12f;
                float third = (textWidth - (2f * gap)) / 3f;
                if (Wide(BoldOf(followText), 26) + 24f <= third && Wide(BoldOf(routeText), 26) + 24f <= third
                    && Wide(BoldOf(destinationText), 26) + 24f <= third)
                {
                    _ = Button(followText, Pad, y, third, !following, follows, () => onFollow?.Invoke());
                    _ = Button(routeText, Pad + third + gap, y, third, routeShown, true, () => onRoute?.Invoke());
                    _ = Button(destinationText, Pad + (2f * (third + gap)), y, third, false, true, () => onDestination?.Invoke());
                    y += ButtonHeight + Pad;
                }
                else
                {
                    _ = Button(followText, Pad, y, textWidth, !following, follows, () => onFollow?.Invoke());
                    y += ButtonHeight + gap;
                    float half = (textWidth - gap) / 2f;
                    _ = Button(routeText, Pad, y, half, routeShown, true, () => onRoute?.Invoke());
                    _ = Button(destinationText, Pad + half + gap, y, half, false, true, () => onDestination?.Invoke());
                    y += ButtonHeight + Pad;
                }
            }
            else
            {
                _ = Button(followText, Pad, y, textWidth, !following, follows, () => onFollow?.Invoke());
                y += ButtonHeight + Pad;
            }

            height = y;
            root.sizeDelta = new Vector2(Width, height);
            _ = Ui.Glass(root, Width, height);   // The glass is the back; it takes the clicks, so they do not reach the map
        }

        private Image Button(string label, float x, float y, float w, bool active, bool enabled, Action click)
        {
            if (enabled)
            {
                return ServicePanel.MakeButton(root, label, x, y, w, ButtonHeight, 26, click, active);
            }

            // Not available (parked or gone vehicle): grey, no click.
            Image bg = ServicePanel.BorderedBox(root, x, y, w, ButtonHeight, Palette.Grey, Palette.Border);
            TMPro.TextMeshProUGUI text = ServicePanel.Text(bg.transform, "<b>" + label + "</b>", 4f, 0f, (int)w - 12, (int)ButtonHeight - 4, 26,
                TMPro.TextAlignmentOptions.Center);
            text.color = Palette.InkOn(Palette.Grey);
            text.raycastTarget = false;
            return bg;
        }

        /// <summary>The colour of the state: the ring of the disc and the text of the state. From Palette, so both themes read it.</summary>
        private static Color StateInk(ChipKind kind)
        {
            switch (kind)
            {
                case ChipKind.OnRoad: return Palette.InkGreen;
                case ChipKind.Stopped: return Palette.InkAmber;
                case ChipKind.AtStop: return Palette.InkBlue;
                case ChipKind.OnScene: return Palette.InkRed;   // 1.8.0
                default: return Palette.InkMuted;
            }
        }

        private static string BoldOf(string s) => "<b>" + s + "</b>";

        /// <summary>The width of a text in one line at its size. The probe label is removed.</summary>
        private float Wide(string s, int size)
        {
            TMPro.TextMeshProUGUI probe = ServicePanel.Text(root, string.Empty, 0f, 0f, 10000, 40, size);
            probe.enableAutoSizing = false;
            probe.fontSize = ServicePanel.Scaled(size);
            float width = Mathf.Ceil(probe.GetPreferredValues(s, 10000f, 0f).x);
            UnityEngine.Object.Destroy(probe.gameObject);
            return width;
        }

        /// <summary>Moves the card with the mouse while the title bar is dragged.</summary>
        internal sealed class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
        {
            public RectTransform Target;
            public Action Moved;

            public void OnBeginDrag(PointerEventData eventData)
            {
                Moved?.Invoke();
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (Target == null)
                {
                    return;
                }

                Canvas canvas = Target.GetComponentInParent<Canvas>();
                float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                Target.anchoredPosition += eventData.delta / scale;
                Moved?.Invoke();
            }
        }
    }
}
