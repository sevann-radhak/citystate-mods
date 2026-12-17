using System;

namespace CityAdvisor.src.Core.City
{
    /// <summary>Where the parts of line 1 of the City header go: x positions, and whether the "N of 5" label fits.</summary>
    public sealed record HeaderPlaces(float ResidentsWidth, float ChangeX, float StarsX, float CountX, bool ShowCount);

    /// <summary>
    /// Line 1 of the City header: residents, the change of the last 30 days, the stars and "N of 5", from left to right.
    /// Each part is measured and placed after the one before it. When the line is too short, "N of 5" goes first (it
    /// becomes the tooltip of the stars), then the residents text shrinks. Pure logic.
    /// </summary>
    public static class HeaderLayout
    {
        private const float StarsToCount = 14f;

        /// <param name="residents">Width of the residents text.</param>
        /// <param name="change">Width of the change (arrow and number). Zero when there is none: it takes no gap.</param>
        /// <param name="stars">Width of the five stars.</param>
        /// <param name="count">Width of the "N of 5" label.</param>
        /// <param name="line">Width of the line.</param>
        public static HeaderPlaces Place(float residents, float change, float stars, float count, float line, float gap = 16f)
        {
            float afterChange = change > 0f ? change + gap : 0f;
            float total = residents + gap + afterChange + stars + StarsToCount + count;
            bool showCount = total <= line;
            if (!showCount)
            {
                total -= StarsToCount + count;
            }

            float residentsWidth = residents;
            if (total > line)
            {
                residentsWidth = Math.Max(0f, line - (gap + afterChange + stars));
            }

            float changeX = residentsWidth + gap;
            float starsX = changeX + afterChange;
            return new HeaderPlaces(residentsWidth, changeX, starsX, starsX + stars + StarsToCount, showCount);
        }
    }
}
