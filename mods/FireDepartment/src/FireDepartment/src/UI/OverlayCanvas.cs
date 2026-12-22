using UnityEngine;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>
    /// A canvas of the mod on the layer of the alert icons of the game: below every window, above the city. Its raycaster
    /// makes a click on a mod icon a click on the icon and not on the city.
    /// </summary>
    internal sealed class OverlayCanvas
    {
        private readonly Canvas canvas;
        private readonly CanvasScaler scaler;

        internal OverlayCanvas(string name)
        {
            var host = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Root = (RectTransform)host.transform;

            canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas alerts = MainInterface._.alertCanvas;
            canvas.sortingLayerID = alerts.sortingLayerID;
            canvas.sortingOrder = alerts.sortingOrder;

            CanvasScaler game = Raycaster._.canvasScaler;
            scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = game.uiScaleMode;
            scaler.screenMatchMode = game.screenMatchMode;
            Follow();
        }

        internal RectTransform Root { get; }

        /// <summary>The player can hide the screen parts of the game and change their scale. Cheap: call it each frame.</summary>
        internal void Follow()
        {
            bool visible = MainInterface._.uiCanvas.enabled;
            if (canvas.enabled != visible) canvas.enabled = visible;
            CanvasScaler game = Raycaster._.canvasScaler;
            if (scaler.referenceResolution != game.referenceResolution) scaler.referenceResolution = game.referenceResolution;
            if (!Mathf.Approximately(scaler.matchWidthOrHeight, game.matchWidthOrHeight)) scaler.matchWidthOrHeight = game.matchWidthOrHeight;
        }
    }
}
