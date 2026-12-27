using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// On a map icon: the mouse wheel zooms the camera, as on the free map. The click stays with the icon (2.2.1).
    /// The zoom is the game's own function, called once with the game's interface flag off, so its speed and limits apply.
    /// </summary>
    public sealed class WheelThrough : MonoBehaviour, IScrollHandler
    {
        private static MethodInfo zoom;
        private static bool looked, failed;

        public void OnScroll(PointerEventData eventData)
        {
            // Not over the interface for the game: it zooms by itself, and a second zoom would double the step.
            if (failed || !Raycaster.overUI || Metropolis_Camera._ == null || GrandStateAuto.active || SGInput._.Typing())
            {
                return;
            }
            if (!looked)
            {
                looked = true;
                zoom = typeof(Metropolis_Camera).GetMethod("HandleScrollWheelZoom", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            }
            if (zoom == null)
            {
                failed = true;
                Debug.LogWarning("City Advisor: the game's wheel zoom was not found; the wheel does nothing over the map icons.");
                return;
            }
            try
            {
                Raycaster.overUI = false;
                _ = zoom.Invoke(Metropolis_Camera._, null);
            }
            catch (Exception e)
            {
                failed = true;
                Debug.LogWarning("City Advisor: wheel zoom over an icon failed: " + e.Message);
            }
            finally
            {
                Raycaster.overUI = true;   // It was true on entry
            }
        }
    }
}
