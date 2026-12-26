using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The scroll maths of the list (1.2.1, round 4). A card whose button shows something on the map goes to the top of the visible
    /// list, when the content below it allows it. Pure: heights in pixels, no Unity.
    /// </summary>
    public static class ListScroll
    {
        /// <summary>The farthest the content can move up (px): its height less the viewport's. 0 when it fits.</summary>
        public static float MaxOffset(float contentHeight, float viewportHeight)
        {
            return Math.Max(0f, contentHeight - viewportHeight);
        }

        /// <summary>
        /// The offset (px down from the top of the content, as the content's anchored y) that puts a row at the top of the viewport.
        /// Clamped: near the end of the list the row stays lower, as far up as the content below it allows.
        /// </summary>
        /// <param name="rowTop">Distance from the top of the content to the top of the row.</param>
        public static float OffsetForRow(float rowTop, float contentHeight, float viewportHeight)
        {
            return Math.Min(Math.Max(0f, rowTop), MaxOffset(contentHeight, viewportHeight));
        }

        /// <summary>
        /// The offset that keeps a row at its place on the screen when the rows above it changed (the legend of the map went away).
        /// At the two ends of the list the row moves as far as the list allows.
        /// </summary>
        /// <param name="offset">The offset before the change.</param>
        /// <param name="topBefore">Distance from the top of the content to the top of the row, before the change.</param>
        /// <param name="topAfter">The same distance after the change.</param>
        public static float OffsetToKeepRow(float offset, float topBefore, float topAfter, float contentHeight, float viewportHeight)
        {
            return OffsetForRow(offset + topAfter - topBefore, contentHeight, viewportHeight);
        }
    }

    /// <summary>The count on a red badge of a tab or the floating icon (1.2.1, round 4).</summary>
    public static class BadgeLabel
    {
        /// <summary>Above this the badge says "99+".</summary>
        public const int Cap = 99;

        public static string Of(int count, IFormatProvider culture)
        {
            return count > Cap ? Cap.ToString(culture) + "+" : count.ToString(culture);
        }

        /// <summary>The disc diameter (design units): 48 at the normal text size, growing and shrinking with it.</summary>
        public static float Diameter(float textScale)
        {
            float scale = textScale <= 0f ? 1f : textScale;
            return (float)Math.Round(48f * scale);
        }

        /// <summary>The diameter for a badge inside a button: it stops where the gap to the top and bottom edges would be lost.</summary>
        public static float DiameterInside(float textScale, float height, float gap)
        {
            return Math.Min(Diameter(textScale), height - (2f * gap));
        }
    }
}
