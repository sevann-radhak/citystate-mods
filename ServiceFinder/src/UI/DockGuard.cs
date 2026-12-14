using System;
using UnityEngine;

namespace ServiceFinder.src.UI
{
    /// <summary>Result of one health check of a docked icon.</summary>
    public enum DockState
    {
        Healthy,   // Docked and on screen
        Waiting,   // The target is inactive (not shown yet): no decision, check again later
        Failed,    // The target is active but the icon is not usable there
    }

    /// <summary>
    /// Health check for the docked icon. Docking uses the game's shared mod toolbar, which may be
    /// inactive for a while after a scene starts. An inactive target is waited for, never a failure.
    /// </summary>
    public static class DockGuard
    {
        /// <summary>Test switch: when true, a docked icon always fails its check. Keep false in releases.</summary>
        public static readonly bool ForceFailure = false;

        public static DockState Check(RectTransform button, Transform target)
        {
            try
            {
                if (ForceFailure)
                {
                    return DockState.Failed;
                }

                if (target == null || button == null)
                {
                    return DockState.Failed;
                }

                if (!target.gameObject.activeInHierarchy)
                {
                    return DockState.Waiting;
                }

                return button.parent != target || button.sizeDelta.x <= 0f || button.sizeDelta.y <= 0f
                    ? DockState.Failed
                    : OnScreen(button) ? DockState.Healthy : DockState.Failed;
            }
            catch (Exception)
            {
                return DockState.Failed;
            }
        }

        /// <summary>Compares screen points, not world corners. Overlay canvases use no camera.</summary>
        private static bool OnScreen(RectTransform button)
        {
            Canvas root = button.GetComponentInParent<Canvas>();
            root = root?.rootCanvas;
            Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;

            Vector3[] corners = new Vector3[4];
            button.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corner);
                minX = Mathf.Min(minX, p.x);
                minY = Mathf.Min(minY, p.y);
                maxX = Mathf.Max(maxX, p.x);
                maxY = Mathf.Max(maxY, p.y);
            }
            return maxX > 0f && minX < Screen.width && maxY > 0f && minY < Screen.height;
        }
    }
}
