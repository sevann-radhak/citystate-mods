using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>Where the parts of the Services mode go (y down, from the top of the content area).</summary>
    public sealed record PanelZones(bool Compact, float GaugeStep, float CellHeight, float GaugeSize, float GaugesEnd, float FilterTop, float ChipTop, float ListTop);

    /// <summary>The size rules of the panel window (U-03) and the places of its parts (2.0.0). Pure: the window reads them.</summary>
    public static class PanelLayout
    {
        public const float MaxWindowHeight = 1900f;

        /// <summary>The fixed parts (summary, gauges, filter, detail, footer) need this much; below it the list would have no room.</summary>
        public const float MinWindowHeight = 1300f;

        /// <summary>The game canvas space the window leaves free.</summary>
        public const float ScreenMargin = 80f;

        /// <summary>What the game's window takes from its height: the title at the top and the space at the bottom.</summary>
        public const float WindowFrame = 168f;

        /// <summary>Below this content height the gauges are smaller.</summary>
        public const float CompactBelow = 1400f;

        public const float SummaryHeight = 44f;
        public const float GaugesTop = 60f;
        public const float GaugeCellWidth = 316f;
        public const int GaugesPerRow = 4;

        /// <summary>The height of the filter line and of the chip row, and the distance from one to the other.</summary>
        public const float BarHeight = 52f, BarStep = 64f;

        public const float FooterHeight = 72f;

        /// <summary>The detail box of a selected building.</summary>
        public const float DetailHeight = 280f;

        /// <summary>The list above the detail never gets less than this.</summary>
        public const float MinListHeight = 120f;

        private const float ZoneGap = 16f, ListGap = 12f, DetailGap = 8f;

        /// <summary>min(1900, canvas height - 80), never below <see cref="MinWindowHeight"/>. The canvas height is in canvas units (2160 at 100 % UI scale).</summary>
        public static float WindowHeight(float canvasHeight)
        {
            float wanted = canvasHeight - ScreenMargin;
            return Math.Max(MinWindowHeight, Math.Min(MaxWindowHeight, wanted));
        }

        public static float ContentHeight(float windowHeight) => windowHeight - WindowFrame;

        /// <param name="filterLine">A service is chosen: its line is under the gauges.</param>
        /// <param name="chipRow">There is a row under the filter line: the sub-type chips, or the bus line of Transport.</param>
        public static PanelZones Zones(float contentHeight, bool filterLine, bool chipRow)
        {
            bool compact = contentHeight < CompactBelow;
            float step = compact ? 216f : 286f;
            float cell = compact ? 204f : 274f;
            float gaugesEnd = GaugesTop + step + cell;
            float filterTop = gaugesEnd + ZoneGap;
            float chipTop = filterTop + BarStep;
            float last = !filterLine ? gaugesEnd : (chipRow ? chipTop : filterTop) + BarHeight;
            return new PanelZones(compact, step, cell, compact ? 104f : 148f, gaugesEnd, filterTop, chipTop, last + ListGap);
        }

        public static float FooterTop(float contentHeight) => contentHeight - FooterHeight;

        /// <summary>The top of a detail box of this height: it stands on the footer.</summary>
        public static float DetailTop(float contentHeight, float detailHeight) => FooterTop(contentHeight) - DetailGap - detailHeight;

        /// <summary>The end of the list: above the detail, or above the footer when there is no detail (height 0).</summary>
        public static float ListBottom(float contentHeight, float detailHeight)
        {
            return (detailHeight > 0f ? DetailTop(contentHeight, detailHeight) : FooterTop(contentHeight)) - ListGap;
        }
    }
}
