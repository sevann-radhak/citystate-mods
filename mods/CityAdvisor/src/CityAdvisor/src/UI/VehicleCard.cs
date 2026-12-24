using CityAdvisor.src.Core.Fleet;
using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The card of the chosen vehicle (SPEC v8.5, 1c), on the canvas of the map markers. The same window kit and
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
        private const float TitleHeight = 68f;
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
                .Append(model.Title).Append('|').Append(model.Chip).Append('|').Append(model.BarLabel).Append('|')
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
        /// </summary>
        public void Project(MapMarkers map, Camera cam, Vector3? world)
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
            Vector2 local = root.anchoredPosition;
            if (!dragged)
            {
                Vector3 screen = cam.WorldToScreenPoint(lastWorld);
                if (screen.z <= 0f || !map.ToCanvas(screen, out local))
                {
                    local = new Vector2(0f, rect.yMin + (height / 2f) + 40f);   // Behind the camera: bottom centre
                }
                else
                {
                    // Beside the vehicle: on its right, or on its left near the right edge.
                    float right = local.x + Gap + (Width / 2f);
                    local.x = right + (Width / 2f) < rect.xMax - 20f ? right : local.x - Gap - (Width / 2f);
                }
            }

            const float margin = 20f;
            local.x = Mathf.Clamp(local.x, rect.xMin + (Width / 2f) + margin, rect.xMax - (Width / 2f) - margin);
            local.y = Mathf.Clamp(local.y, rect.yMin + (height / 2f) + margin, rect.yMax - (height / 2f) - margin);
            root.anchoredPosition = local;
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

            Image back = ServicePanel.Box(root, 0f, 0f, Width, height, Palette.Sheet);
            back.raycastTarget = true;   // Clicks on the card do not reach the map
            back.preserveAspect = false;

            // Title bar: icon, title, close. It is the handle to drag the card.
            Image bar = ServicePanel.Box(root, 0f, 0f, Width, TitleHeight, Palette.Header);
            bar.preserveAspect = false;
            bar.raycastTarget = true;
            CardDrag drag = bar.gameObject.AddComponent<CardDrag>();
            drag.Target = root;
            drag.Moved = () => dragged = true;
            if (icon != null)
            {
                Image iconImage = ServicePanel.Box(bar.transform, 14f, 12f, 44f, 44f, Palette.HeaderInk, null, icon);
                iconImage.raycastTarget = false;
            }
            TMPro.TextMeshProUGUI title = ServicePanel.Text(bar.transform, "<b>" + model.Title + "</b>", 70f, 12f, (int)(Width - 140f), 46, 30);
            title.color = Palette.HeaderInk;
            title.raycastTarget = false;
            _ = ServicePanel.PrimaryButton(bar.transform, "X", Width - 58f, 10f, 48f, 48f, 28, () => onClose?.Invoke());

            float y = TitleHeight + 14f;

            // State chip. None when the vehicle is gone: its state is not known.
            if (!string.IsNullOrEmpty(model.Chip))
            {
                Color chipColour = ChipColour(model.ChipKind);
                TMPro.TextMeshProUGUI chipText = ServicePanel.Text(root, "<b>" + model.Chip + "</b>", 0f, 0f, (int)(Width - (2f * Pad)), 40, 26);
                float chipWidth = Mathf.Min(Width - (2f * Pad), chipText.preferredWidth + 32f);
                UnityEngine.Object.Destroy(chipText.gameObject);
                Image chip = ServicePanel.Box(root, Pad, y, chipWidth, 40f, chipColour);
                chip.preserveAspect = false;
                TMPro.TextMeshProUGUI chipLabel = ServicePanel.Text(chip.transform, "<b>" + model.Chip + "</b>", 0f, 0f, (int)chipWidth, 40, 26,
                    TMPro.TextAlignmentOptions.Center);
                chipLabel.color = Palette.InkOn(chipColour);
                y += 54f;
            }

            // Rows: grey label over the value. The value wraps.
            float textWidth = Width - (2f * Pad);
            for (int i = 0; i < model.Rows.Count; i++)
            {
                CardRow row = model.Rows[i];
                TMPro.TextMeshProUGUI label = ServicePanel.Text(root, row.Label, Pad, y, (int)textWidth, (int)LabelHeight, LabelSize);
                label.color = Palette.TextInk(Palette.InkMuted);
                y += LabelHeight;

                bool dot = i == 0 && lineColour.HasValue;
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
                Image track = ServicePanel.Box(root, Pad, y, textWidth, 16f, Palette.Track);
                track.preserveAspect = false;
                float fill = Mathf.Clamp01(model.BarFill.Value);
                if (fill > 0f)
                {
                    Image filled = ServicePanel.Box(root, Pad, y, textWidth * fill, 16f, lineColour ?? Palette.ActiveButton);
                    filled.preserveAspect = false;
                }
                y += 28f;
            }

            if (!string.IsNullOrEmpty(note))
            {
                TMPro.TextMeshProUGUI noteText = ServicePanel.Text(root, "<i>" + note + "</i>", Pad, y, (int)textWidth, 40, 26, wrap: true);
                noteText.color = Palette.TextInk(Palette.InkAmber);
                y += 44f;
            }

            // Buttons: "Go to destination" and "Show route" share a row; "Follow" has its own.
            y += 6f;
            if (model.ShowsRouteButtons)
            {
                float half = (textWidth - 12f) / 2f;
                _ = Button(destinationText, Pad, y, half, false, true, () => onDestination?.Invoke());
                _ = Button(routeText, Pad + half + 12f, y, half, routeShown, true, () => onRoute?.Invoke());
                y += ButtonHeight + 12f;
            }
            _ = Button(followText, Pad, y, textWidth, following, canFollow || following, () => onFollow?.Invoke());
            y += ButtonHeight + Pad;

            height = y;
            root.sizeDelta = new Vector2(Width, height);
            back.rectTransform.sizeDelta = new Vector2(Width, height);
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

        private static Color ChipColour(ChipKind kind)
        {
            switch (kind)
            {
                case ChipKind.OnRoad: return Palette.ChipOk;
                case ChipKind.Stopped: return Palette.ChipWarning;
                case ChipKind.AtStop: return Palette.InkBlue;
                case ChipKind.OnScene: return Palette.FireRed;   // 1.8.0
                default: return Palette.Track;
            }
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
