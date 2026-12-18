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

        /// <summary>The detail box of a selected building (and of a problem card in a short window).</summary>
        public const float BuildingDetailHeight = 280f;

        /// <summary>U-01: a problem card gets one text line more (the "If you do nothing" line), when the list keeps its minimum.</summary>
        public const float ProblemDetailMax = 318f;

        /// <summary>The list above the detail never gets less than this.</summary>
        public const float MinListHeight = 120f;

        /// <summary>Height of the detail box of a problem card: 318, less when the list would get under 120, never under 280.</summary>
        public static float ProblemDetailHeight(float footerTop, float listTop)
        {
            return Math.Max(BuildingDetailHeight, Math.Min(ProblemDetailMax, footerTop - 20f - MinListHeight - listTop));
        }

        /// <summary>min(1900, canvas height - 80), never below <see cref="MinWindowHeight"/>. The canvas height is in canvas units (2160 at 100 % UI scale).</summary>
        public static float WindowHeight(float canvasHeight)
        {
            float wanted = canvasHeight - ScreenMargin;
            return Math.Max(MinWindowHeight, Math.Min(MaxWindowHeight, wanted));
        }
    }
}
