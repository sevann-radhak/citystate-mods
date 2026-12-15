using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The small card of the chosen vehicle (SPEC v8.5), on the canvas of the map markers: title ("Bus · Line 2"),
    /// owner ("Depot #1"), state and speed, an optional note, the "Follow" button and a close button. It stands above
    /// the vehicle icon and stays inside the screen. The texts come from the caller.
    /// </summary>
    public sealed class VehicleCard
    {
        private const float Width = 600f;
        private const float Height = 290f;
        private const float Gap = 60f;   // Canvas units between the vehicle and the bottom of the card

        private RectTransform root;
        private TextMeshProUGUI title, owner, state, note, buttonText;
        private Image buttonImage;
        private Action onFollow, onClose;
        private Vector3 lastWorld;
        private bool hasWorld;

        public bool IsShown => root != null && root.gameObject.activeSelf;

        public void Create(RectTransform canvas, TMP_FontAsset font, Action followClicked, Action closeClicked)
        {
            Destroy();
            if (canvas == null)
            {
                return;
            }

            onFollow = followClicked;
            onClose = closeClicked;
            GameObject go = new("CA Vehicle Card", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            root = (RectTransform)go.transform;
            Place(root, 0f, 0f, Width, Height);

            Image back = Img(root, Palette.Pill, Width, Height, 0f, 0f);
            back.raycastTarget = true;   // Clicks on the card do not reach the map
            title = Text(root, font, -30f, 100f, Width - 120f, 56f, 42, FontStyles.Bold);
            owner = Text(root, font, 0f, 48f, Width - 60f, 48f, 34, FontStyles.Normal);
            state = Text(root, font, 0f, 0f, Width - 60f, 48f, 34, FontStyles.Normal);
            note = Text(root, font, 0f, -46f, Width - 60f, 44f, 30, FontStyles.Italic);
            note.color = Palette.Gold;

            buttonImage = Img(root, Palette.ActiveButton, 300f, 64f, 0f, -102f);
            buttonImage.raycastTarget = true;
            buttonText = Text(buttonImage.transform, font, 0f, 0f, 290f, 64f, 34, FontStyles.Bold);
            buttonText.alignment = TextAlignmentOptions.Center;
            AddButton(buttonImage, () => onFollow?.Invoke());

            Image close = Img(root, Palette.DarkOutline, 56f, 56f, (Width / 2f) - 40f, (Height / 2f) - 40f);
            close.raycastTarget = true;
            TextMeshProUGUI x = Text(close.transform, font, 0f, 0f, 56f, 56f, 34, FontStyles.Bold);
            x.alignment = TextAlignmentOptions.Center;
            x.text = "X";
            AddButton(close, () => onClose?.Invoke());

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
        }

        /// <summary>Fills the card. <paramref name="canFollow"/> false greys the button (parked or gone vehicle).</summary>
        public void Set(string titleText, string ownerText, string stateText, string noteText, string button, bool canFollow, bool following)
        {
            if (root == null)
            {
                return;
            }

            title.text = titleText ?? string.Empty;
            owner.text = ownerText ?? string.Empty;
            state.text = stateText ?? string.Empty;
            note.text = noteText ?? string.Empty;
            buttonText.text = button ?? string.Empty;
            bool active = canFollow || following;
            buttonImage.color = active ? Palette.ActiveButton : Palette.Grey;
            buttonText.color = active ? Palette.InkOnActive : Palette.Dark;
        }

        public void Hide()
        {
            hasWorld = false;
            if (root != null && root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Puts the card above the vehicle for this frame. Without a place (the vehicle is gone) the card stays at
        /// the last one. The card is kept inside the canvas.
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
            Vector3 screen = cam.WorldToScreenPoint(lastWorld);
            Vector2 local;
            if (screen.z <= 0f || !map.ToCanvas(screen, out local))
            {
                local = new Vector2(0f, rect.yMin + (Height / 2f) + 40f);   // Behind the camera: bottom centre
            }
            else
            {
                local += new Vector2(0f, Gap + (Height / 2f));
            }

            const float margin = 20f;
            local.x = Mathf.Clamp(local.x, rect.xMin + (Width / 2f) + margin, rect.xMax - (Width / 2f) - margin);
            local.y = Mathf.Clamp(local.y, rect.yMin + (Height / 2f) + margin, rect.yMax - (Height / 2f) - margin);
            root.anchoredPosition = local;
            root.SetAsLastSibling();
        }

        private static void AddButton(Image target, Action click)
        {
            Button button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            button.onClick.AddListener(() => click());
        }

        private static TextMeshProUGUI Text(Transform parent, TMP_FontAsset font, float x, float y, float w, float h, int size, FontStyles style)
        {
            GameObject go = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                t.font = font;
            }

            t.fontSize = size;
            t.enableAutoSizing = true;   // A long text (some languages) shrinks to fit the card
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Round(size * 0.6f);
            t.fontStyle = style;
            t.alignment = TextAlignmentOptions.Left;
            t.color = Color.white;
            t.richText = false;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;   // Ellipsis hides a line taller than its box
            t.raycastTarget = false;
            return t;
        }

        private static Image Img(Transform parent, Color color, float w, float h, float x, float y)
        {
            GameObject go = new("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
