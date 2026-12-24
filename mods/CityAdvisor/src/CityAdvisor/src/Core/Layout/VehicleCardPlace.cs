using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Layout
{
    /// <summary>
    /// 1.8.1: where the vehicle card goes: beside its vehicle, above the game's bottom bar, and clear of the open windows.
    /// Canvas units, y up. The result is the centre of the card. Pure logic.
    /// </summary>
    public static class VehicleCardPlace
    {
        /// <summary>Height of the game's bottom bar with its round buttons, in canvas units (measured on screenshots: 120 to 127).</summary>
        public const float BottomBar = 130f;

        /// <summary>Free space between the card and the edge of the screen, the bar or a window.</summary>
        public const float Margin = 20f;

        /// <summary>
        /// Beside the vehicle: on its right, or on its left when the right side has no room; else beside an open window. The first
        /// place that covers no window; when all cover one, the place that covers least.
        /// </summary>
        public static (float X, float Y) Beside(Box screen, IReadOnlyList<Box> windows, float vehicleX, float vehicleY,
            float width, float height, float gap)
        {
            float half = width / 2f;
            float right = vehicleX + gap + half;
            float left = vehicleX - gap - half;
            bool rightFits = right + half <= screen.X1 - Margin;
            var xs = new List<float> { rightFits ? right : left, rightFits ? left : right };
            if (windows != null)
            {
                foreach (Box w in windows)
                {
                    xs.Add(w.X0 - Margin - half);
                    xs.Add(w.X1 + Margin + half);
                }
            }

            (float X, float Y) best = default;
            float least = float.MaxValue;
            foreach (float x in xs)
            {
                (float X, float Y) at = Inside(screen, x, vehicleY, width, height);
                float covered = 0f;
                if (windows != null)
                {
                    var card = new Box(at.X - half, at.Y - (height / 2f), at.X + half, at.Y + (height / 2f));
                    foreach (Box w in windows)
                    {
                        covered += card.OverlapWith(w);
                    }
                }
                if (covered < least)
                {
                    least = covered;
                    best = at;
                }
                if (covered <= 0f)
                {
                    break;
                }
            }
            return best;
        }

        /// <summary>The centre of a card moved inside the screen, above the bottom bar. A card that is too high keeps its title bar on the screen.</summary>
        public static (float X, float Y) Inside(Box screen, float x, float y, float width, float height)
        {
            var area = new Box(screen.X0, screen.Y0 + BottomBar, screen.X1, screen.Y1);
            (float fitX, float top) = CardSlot.FitInside(x, y + (height / 2f), width / 2f, height, area, Margin);
            return (fitX, top - (height / 2f));
        }
    }
}
