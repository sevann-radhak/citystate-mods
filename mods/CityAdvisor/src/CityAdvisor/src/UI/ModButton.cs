using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Settings;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The mod's own button. It floats over the map, can be dragged like a bubble, snaps just above the
    /// game's bottom bar (magnet) and can dock into that bar. Docking is checked every 2 s; a failed check
    /// puts the icon back on the map and it stays there until the next scene load.
    /// </summary>
    public sealed class ModButton
    {
        public const float Size = 112f;
        public const float MagnetDistance = 80f;
        /// <summary>Docking into the game's toolbar was not stable in play: the icon stays floating.</summary>
        private const bool DockEnabled = false;
        private const float CheckSeconds = 2f;
        private const float EdgeMargin = 12f;
        private const string DockFailedWarning = "Dock failed: using floating icon";

        private readonly IconPlacement placement;
        private readonly Action toggle;
        private readonly Action<string> warn;
        private readonly Action save;

        private GameObject go;
        private RectTransform rect;
        private RectTransform floatArea;
        private RectTransform bar;
        private bool dockBroken;
        private bool dragMoved;
        private float nextCheck;
        private int screenW, screenH;
        private float lastAreaW, lastAreaH;

        public ModButton(IconPlacement placement, Action toggle, Action<string> warn, Action save)
        {
            this.placement = placement;
            this.toggle = toggle;
            this.warn = warn;
            this.save = save;
        }

        public bool IsCreated => go != null;
        public bool IsDocked { get; private set; }

        /// <summary>Creates the icon. False when the game's kit is not ready: the caller then uses the toolbar.</summary>
        private Button iconButton;
        private Image badgeDisc;
        private Image paperMark;
        private TMPro.TextMeshProUGUI badgeText;

        /// <summary>Back to the default place on the right edge. The saved place is cleared.</summary>
        public void ResetPosition()
        {
            // Default place: the right edge, middle height, docked when the game's bar is there.
            placement.dock = true;
            placement.x = 1f;
            placement.y = 0.45f;
            placement.hasPosition = false;
            placement.anchored = false;
            Float();
            save?.Invoke();
        }

        /// <summary>The game language changed: the icon's tooltip follows it.</summary>
        public void SetTooltip(string text)
        {
            if (iconButton != null)
            {
                SGModUIResources.SetTooltip(iconButton, text);
            }
        }

        public bool Create(Sprite icon, string tooltip)
        {
            Destroy();
            dockBroken = false;
            try
            {
                SGModUIResources kit = SGModUIResources._;
                floatArea = kit != null ? kit.parent : null;
                if (floatArea == null)
                {
                    return false;
                }

                Button button = kit.CreateIconButton(floatArea, icon, 0f, 0f, Size, () => { if (!dragMoved) { toggle(); } }, tooltip);
                iconButton = button;
                if (button == null)
                {
                    return false;
                }

                go = button.gameObject;
                rect = (RectTransform)go.transform;
                rect.sizeDelta = new Vector2(Size, Size);
                ModButtonDrag drag = go.AddComponent<ModButtonDrag>();
                drag.Bind(this);

                bar = BottomBar();
                if (DockEnabled && placement.dock && IsShown(bar))
                {
                    Dock(false);
                }
                else
                {
                    Float();
                }
                return true;
            }
            catch (Exception e)
            {
                warn?.Invoke("Floating icon not created: " + e.Message);
                Destroy();
                return false;
            }
        }

        /// <summary>The number of problems (Warning and Critical cards) on the icon: a red disc with the count. Hidden at 0.</summary>
        public void SetBadge(int count)
        {
            if (iconButton == null)
            {
                return;
            }

            if (badgeDisc == null)
            {
                // The same badge as the tabs of the panel (red disc, white ring, thin dark line), at the top right corner of the icon.
                float d = BadgeLabel.Diameter(1f);
                (badgeDisc, badgeText) = ServicePanel.CountBadge(iconButton.transform, Size - d + 8f, 0f, d, Math.Max(1, count));
            }

            bool show = count > 0;
            if (badgeDisc.gameObject.activeSelf != show)
            {
                badgeDisc.gameObject.SetActive(show);
            }
            if (show)
            {
                ServicePanel.SetBadgeCount(badgeText, count, BadgeLabel.Diameter(1f));
            }
        }

        /// <summary>2.5.0: the mark of a new yearly paper: a small sheet at the bottom left corner of the icon. It is not a problem: no red, no number.</summary>
        public void SetPaper(bool show)
        {
            if (iconButton == null || (paperMark == null && !show))
            {
                return;
            }
            if (paperMark == null)
            {
                const float d = 44f;
                paperMark = ServicePanel.Box(iconButton.transform, -6f, Size - d + 6f, d, d, Palette.BadgeOuter, null, UiSprites.Disc);
                Transform disc = ServicePanel.Box(paperMark.transform, 2f, 2f, d - 4f, d - 4f, Palette.Accent, null, UiSprites.Disc).transform;
                Transform sheet = ServicePanel.Box(disc, 10f, 8f, 20f, 24f, Palette.BadgeRing).transform;
                _ = ServicePanel.Box(sheet, 3f, 4f, 14f, 4f, Palette.BadgeOuter);
                _ = ServicePanel.Box(sheet, 3f, 11f, 14f, 2f, Palette.BadgeOuter);
                _ = ServicePanel.Box(sheet, 3f, 15f, 14f, 2f, Palette.BadgeOuter);
                _ = ServicePanel.Box(sheet, 3f, 19f, 9f, 2f, Palette.BadgeOuter);
            }
            if (paperMark.gameObject.activeSelf != show)
            {
                paperMark.gameObject.SetActive(show);
            }
        }

        public void Destroy()
        {
            paperMark = null;
            badgeDisc = null;
            badgeText = null;
            if (go != null)
            {
                UnityEngine.Object.Destroy(go);
            }

            go = null;
            rect = null;
            IsDocked = false;
        }

        /// <summary>The settings toggle changed: dock or float the icon now.</summary>
        public void ApplyDockSetting()
        {
            if (go == null)
            {
                return;
            }

            bar = BottomBar();
            if (DockEnabled && placement.dock && !IsDocked && IsShown(bar))
            {
                dockBroken = false;
                Dock(false);
            }
            else if (!placement.dock && IsDocked)
            {
                Undock(null);
            }
        }

        /// <summary>Every frame: keeps the icon inside the screen and runs the dock health check.</summary>
        public void Tick()
        {
            if (go == null || rect == null)
            {
                return;
            }

            // The canvas is laid out again some frames after a resolution or UI scale change: watch the area's own size,
            // not only the screen's, or the icon is placed with the old size and lands in the middle of the screen.
            float areaW = floatArea != null ? floatArea.rect.width : 0f;
            float areaH = floatArea != null ? floatArea.rect.height : 0f;
            if (Screen.width != screenW || Screen.height != screenH || !Mathf.Approximately(areaW, lastAreaW) || !Mathf.Approximately(areaH, lastAreaH))
            {
                screenW = Screen.width;
                screenH = Screen.height;
                lastAreaW = areaW;
                lastAreaH = areaH;
                if (!IsDocked)
                {
                    Float();
                }
            }

            if (IsDocked)
            {
                if (Time.realtimeSinceStartup >= nextCheck)
                {
                    nextCheck = Time.realtimeSinceStartup + CheckSeconds;
                    if (DockGuard.Check(rect, bar) == DockState.Failed)
                    {
                        Undock(DockFailedWarning);
                    }
                }
            }
            else
            {
                bar = BottomBar();
                // The shared bar may start inactive: dock as soon as it is shown, unless docking failed before.
                if (DockEnabled && placement.dock && !dockBroken && IsShown(bar))
                {
                    Dock(false);
                }
            }
        }

        // ---- Drag handling (called by ModButtonDrag) ----

        internal void PointerDown()
        {
            dragMoved = false;
        }

        internal void BeginDrag(PointerEventData e)
        {
            dragMoved = true;
            if (IsDocked)
            {
                Undock(null);
                placement.dock = false;
                save?.Invoke();
            }

            // Drag on the root canvas: no parent with a mask or a layout can hide the icon while it moves.
            if (rect != null && floatArea != null)
            {
                Canvas root = floatArea.GetComponentInParent<Canvas>();
                if (root != null)
                {
                    rect.SetParent(root.rootCanvas.transform, true);
                    rect.SetAsLastSibling();
                }
            }
        }

        internal void Drag(PointerEventData e)
        {
            if (!dragMoved || IsDocked || rect == null)
            {
                return;
            }

            // Follows the pointer on the root canvas, for overlay and camera canvases alike.
            RectTransform root = rect.root as RectTransform;
            if (root != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(root, e.position, e.pressEventCamera, out Vector3 world))
            {
                rect.position = new Vector3(world.x, world.y, rect.position.z);
            }
        }

        internal void EndDrag(PointerEventData e)
        {
            if (!dragMoved || IsDocked || floatArea == null || rect == null)
            {
                return;
            }

            // Back into the floating area, then the magnet above the shared toolbar (only when it is shown).
            Vector3 world = rect.position;
            rect.SetParent(floatArea, true);
            Vector3 local = floatArea.InverseTransformPoint(world);
            rect.anchoredPosition = Clamp(new Vector2(local.x - floatArea.rect.xMin, local.y - floatArea.rect.yMin));

            bar = BottomBar();
            Vector2 p = rect.anchoredPosition;
            float barTop = BarTopInFloatArea();
            if (IsShown(bar) && !float.IsNaN(barTop) && Mathf.Abs(p.y - (Size / 2f) - barTop) <= MagnetDistance)
            {
                p.y = barTop + (Size / 2f);
                rect.anchoredPosition = Clamp(p);
            }

            SavePosition();
        }

        // ---- Floating and docking ----

        /// <summary>Puts the icon at its saved place in the floating area, clamped inside it.</summary>
        private void Float()
        {
            if (floatArea == null || rect == null)
            {
                return;
            }

            rect.SetParent(floatArea, false);
            rect.localScale = Vector3.one;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(Size, Size);
            float w = floatArea.rect.width;
            float h = floatArea.rect.height;
            IconAnchor anchor = CurrentAnchor(w, h);
            (float px, float py) = anchor.Place(w, h, Size, EdgeMargin);
            rect.anchoredPosition = new Vector2(px, py);
            IsDocked = false;
        }

        /// <summary>The saved anchor; a place saved before 1.4.0 is converted once and saved; none: the default.</summary>
        private IconAnchor CurrentAnchor(float w, float h)
        {
            if (!placement.hasPosition)
            {
                return IconAnchor.Default(h);
            }

            if (!placement.anchored && w > 1f && h > 1f)
            {
                Store(IconAnchor.FromFractions(placement.x, placement.y, w, h));
                save?.Invoke();
            }

            return new IconAnchor(placement.right, placement.top, placement.dx, placement.dy);
        }

        private void Store(IconAnchor anchor)
        {
            placement.anchored = true;
            placement.right = anchor.Right;
            placement.top = anchor.Top;
            placement.dx = anchor.Dx;
            placement.dy = anchor.Dy;
        }

        private void Dock(bool byDrop)
        {
            if (bar == null || dockBroken || rect == null)
            {
                Float();
                return;
            }

            // The shared toolbar's layout places the icon; only its size is set here.
            rect.SetParent(bar, false);
            rect.SetAsLastSibling();
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(Size, Size);
            IsDocked = true;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            Canvas.ForceUpdateCanvases();

            if (DockGuard.Check(rect, bar) == DockState.Failed)
            {
                Undock(DockFailedWarning);
                return;
            }

            if (byDrop)
            {
                placement.dock = true;
                save?.Invoke();
            }
        }

        /// <summary>Back to the floating area. A reason means the dock failed: no docking again until the next scene.</summary>
        private void Undock(string reason)
        {
            IsDocked = false;
            if (reason != null)
            {
                dockBroken = true;
                warn?.Invoke(reason);
            }
            Float();
        }

        private static bool IsShown(RectTransform target)
        {
            return target != null && target.gameObject.activeInHierarchy;
        }

        /// <summary>The shared mod toolbar (bottom centre), or null when the kit has none yet.</summary>
        private static RectTransform BottomBar()
        {
            try
            {
                SGModUIResources kit = SGModUIResources._;
                return kit != null && kit.modToolBar != null ? kit.modToolBar.transform as RectTransform : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Height of the bar's top edge in the floating area's space. NaN when unknown.</summary>
        private float BarTopInFloatArea()
        {
            if (bar == null || floatArea == null)
            {
                return float.NaN;
            }

            Vector3[] corners = new Vector3[4];
            bar.GetWorldCorners(corners);
            return Mathf.Max(floatArea.InverseTransformPoint(corners[1]).y, floatArea.InverseTransformPoint(corners[2]).y);
        }

        private Vector2 Clamp(Vector2 p)
        {
            if (floatArea == null)
            {
                return p;
            }

            float w = floatArea.rect.width;
            float h = floatArea.rect.height;
            float half = Size / 2f;
            return new Vector2(Mathf.Clamp(p.x, half, Mathf.Max(half, w - half)), Mathf.Clamp(p.y, half, Mathf.Max(half, h - half)));
        }

        private void SavePosition()
        {
            if (floatArea == null || rect == null)
            {
                return;
            }

            float w = Mathf.Max(1f, floatArea.rect.width);
            float h = Mathf.Max(1f, floatArea.rect.height);
            placement.hasPosition = true;
            placement.x = Mathf.Clamp01(rect.anchoredPosition.x / w);
            placement.y = Mathf.Clamp01(rect.anchoredPosition.y / h);
            Store(IconAnchor.From(rect.anchoredPosition.x, rect.anchoredPosition.y, w, h));
            save?.Invoke();
        }
    }

    /// <summary>Pointer events of the icon. Forwards them to <see cref="ModButton"/>.</summary>
    public sealed class ModButtonDrag : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private ModButton owner;

        public void Bind(ModButton button)
        {
            owner = button;
        }

        public void OnPointerDown(PointerEventData eventData) { owner?.PointerDown(); }
        public void OnBeginDrag(PointerEventData eventData) { owner?.BeginDrag(eventData); }
        public void OnDrag(PointerEventData eventData) { owner?.Drag(eventData); }
        public void OnEndDrag(PointerEventData eventData) { owner?.EndDrag(eventData); }
    }
}
