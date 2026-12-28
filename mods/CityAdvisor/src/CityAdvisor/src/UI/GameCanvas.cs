using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The game's own UI canvas: its height in canvas units (U-03) and its scaler. The game sets the reference resolution of its
    /// scaler from the player's UI scale (PlayerSettings: 3840 x 2160 x 100 / uiScale), so the mod follows the same scaler.
    /// </summary>
    internal static class GameCanvas
    {
        private const float FallbackHeight = 2160f;
        private const float FallbackWidth = 3840f;

        /// <summary>The game's scaler. Null when the game's UI is not ready.</summary>
        public static CanvasScaler Scaler
        {
            get
            {
                Raycaster raycaster = Raycaster._;
                return raycaster != null && raycaster.canvasScaler != null ? raycaster.canvasScaler : null;
            }
        }

        /// <summary>Height of the game canvas in canvas units (at 100 % UI scale and 16:9, 2160). The fallback when the canvas is not ready.</summary>
        public static float Height
        {
            get
            {
                CanvasScaler scaler = Scaler;
                RectTransform rect = scaler != null ? scaler.transform as RectTransform : null;
                return rect != null && rect.rect.height > 100f ? rect.rect.height : FallbackHeight;
            }
        }

        /// <summary>Width of the game canvas in canvas units (at 100 % UI scale and 16:9, 3840). The fallback when the canvas is not ready.</summary>
        public static float Width
        {
            get
            {
                CanvasScaler scaler = Scaler;
                RectTransform rect = scaler != null ? scaler.transform as RectTransform : null;
                return rect != null && rect.rect.width > 100f ? rect.rect.width : FallbackWidth;
            }
        }

        /// <summary>Makes the scaler of a mod canvas follow the game's: same mode, reference resolution and match. Cheap; call it each frame.</summary>
        public static void Follow(CanvasScaler own)
        {
            CanvasScaler game = Scaler;
            if (own == null || game == null)
            {
                return;
            }

            if (own.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                own.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            }
            if (own.referenceResolution != game.referenceResolution)
            {
                own.referenceResolution = game.referenceResolution;
            }
            if (own.screenMatchMode != game.screenMatchMode)
            {
                own.screenMatchMode = game.screenMatchMode;
            }
            if (!Mathf.Approximately(own.matchWidthOrHeight, game.matchWidthOrHeight))
            {
                own.matchWidthOrHeight = game.matchWidthOrHeight;
            }
        }
    }
}
