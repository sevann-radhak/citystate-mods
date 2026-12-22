using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Layout
{
    /// <summary>A rectangle: left, bottom, right and top, in any one coordinate system.</summary>
    public readonly struct Box
    {
        public Box(float x0, float y0, float x1, float y1)
        {
            X0 = x0;
            Y0 = y0;
            X1 = x1;
            Y1 = y1;
        }

        public float X0 { get; }

        public float Y0 { get; }

        public float X1 { get; }

        public float Y1 { get; }

        /// <summary>The area two boxes share (0 when they do not touch).</summary>
        public float OverlapWith(Box other)
        {
            float w = Math.Min(X1, other.X1) - Math.Max(X0, other.X0);
            float h = Math.Min(Y1, other.Y1) - Math.Max(Y0, other.Y0);
            return w > 0f && h > 0f ? w * h : 0f;
        }
    }

    /// <summary>
    /// 1.7.0 A6: where the home card goes beside the game's panel. The first candidate (in order of preference) that does not
    /// cover the panel; when all cover it, the one that covers the least. Pure logic.
    /// </summary>
    public static class CardSlot
    {
        /// <summary>The index of the chosen candidate, or -1 when there is none.</summary>
        public static int Choose(IReadOnlyList<Box> candidates, Box? obstacle)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }
            if (obstacle == null)
            {
                return 0;
            }

            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float overlap = candidates[i].OverlapWith(obstacle.Value);
                if (overlap <= 0f)
                {
                    return i;
                }
                if (overlap < least)
                {
                    least = overlap;
                    best = i;
                }
            }
            return best;
        }
    }
}
