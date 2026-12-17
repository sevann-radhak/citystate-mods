using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>The size rules of the panel window (U-03). Pure: the window reads them.</summary>
    public static class PanelLayout
    {
        public const float MaxWindowHeight = 1900f;

        /// <summary>The fixed parts (header, cards, tabs, detail, footer) need this much; below it the list would have no room.</summary>
        public const float MinWindowHeight = 1300f;

        /// <summary>The game canvas space the window leaves free.</summary>
        public const float ScreenMargin = 80f;

        /// <summary>min(1900, canvas height - 80), never below <see cref="MinWindowHeight"/>. The canvas height is in canvas units (2160 at 100 % UI scale).</summary>
        public static float WindowHeight(float canvasHeight)
        {
            float wanted = canvasHeight - ScreenMargin;
            return Math.Max(MinWindowHeight, Math.Min(MaxWindowHeight, wanted));
        }
    }
}
