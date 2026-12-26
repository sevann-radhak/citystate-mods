using System;

namespace CityAdvisor.src.Core.Drawing
{
    /// <summary>The shapes of the gauges, pure (2.0.0): coverage from 0 to 1 of a point (px, y up, centre 0) with an edge of one pixel.</summary>
    public static class Shapes
    {
        public const int Cell = 128;          // One cell of the atlas, px
        public const int Columns = 8;         // 8 x 8 cells
        public const int ArcSteps = 50;       // One arc each 2 %
        public const int DiscCell = 0;
        public const int TrackCell = 1;
        public const int FullRingCell = 2;    // A whole ring: discs without a gauge
        public const int FirstArcCell = 3;    // 3 = 0 %, 53 = 100 %
        public const int MarkerCell = 54;     // The dark disc with the empty line in it: the only cell with its own colours

        public const float StartDegrees = 225f;   // Bottom left
        public const float SweepDegrees = 270f;
        private const double DiscRadius = 60.0;
        public const double ArcRadius = 56.0;      // Middle of the line
        public const double ArcHalfWidth = 5.6;

        public static double Disc(double x, double y, double radius = DiscRadius)
        {
            return Cover(Math.Sqrt((x * x) + (y * y)) - radius);
        }

        public static double Ring(double x, double y, double outer, double inner)
        {
            double r = Math.Sqrt((x * x) + (y * y));
            return Cover(Math.Max(r - outer, inner - r));
        }

        /// <summary>An arc with round ends, clockwise from the bottom left. share: 0 to 1 of the 270 degrees.</summary>
        public static double Arc(double x, double y, double share)
        {
            double sweep = SweepDegrees * Math.Max(0.0, Math.Min(1.0, share));
            double clockwise = StartDegrees - (Math.Atan2(y, x) * 180.0 / Math.PI);
            clockwise = ((clockwise % 360.0) + 360.0) % 360.0;
            double d;
            if (clockwise <= sweep)
            {
                d = Math.Abs(Math.Sqrt((x * x) + (y * y)) - ArcRadius);
            }
            else
            {
                d = Math.Min(ToEnd(x, y, 0.0), ToEnd(x, y, sweep));
            }
            return Cover(d - ArcHalfWidth);
        }

        /// <summary>The centre of the round end after a clockwise turn from the start, in px.</summary>
        public static (double X, double Y) End(double clockwise)
        {
            double a = (StartDegrees - clockwise) * Math.PI / 180.0;
            return (ArcRadius * Math.Cos(a), ArcRadius * Math.Sin(a));
        }

        /// <summary>The cell of a use. Only 0 has the arc of 0 %, and only 100 % or more has the full arc.</summary>
        public static int ArcCell(float share)
        {
            if (!(share > 0f))
            {
                return FirstArcCell;   // Also for "not a number"
            }
            if (share >= 1f)
            {
                return FirstArcCell + ArcSteps;
            }
            int step = (int)Math.Round(share * ArcSteps);
            return FirstArcCell + Math.Max(1, Math.Min(ArcSteps - 1, step));
        }

        public static double RoundedBox(double x, double y, double halfW, double halfH, double radius)
        {
            double dx = Math.Abs(x) - (halfW - radius), dy = Math.Abs(y) - (halfH - radius);
            double ox = Math.Max(dx, 0.0), oy = Math.Max(dy, 0.0);
            return Cover(Math.Sqrt((ox * ox) + (oy * oy)) + Math.Min(Math.Max(dx, dy), 0.0) - radius);
        }

        /// <summary>Alpha of one pixel of the atlas; row 0 is the bottom.</summary>
        public static double Atlas(int px, int py)
        {
            (int cell, double x, double y) = InCell(px, py);
            switch (cell)
            {
                case DiscCell: return Disc(x, y);
                case TrackCell: return Arc(x, y, 1.0);
                case FullRingCell: return Ring(x, y, 61.0, 49.0);
                case MarkerCell: return Over(Arc(x, y, 1.0), Disc(x, y));
                default:
                    int step = cell - FirstArcCell;
                    return step <= ArcSteps ? Arc(x, y, step / (double)ArcSteps) : 0.0;
            }
        }

        /// <summary>The share of the empty line, not the disc, in the colour of one pixel of the marker cell. Below 0: another cell (white).</summary>
        public static double MarkerTrackShare(int px, int py)
        {
            (int cell, double x, double y) = InCell(px, py);
            if (cell != MarkerCell)
            {
                return -1.0;
            }
            double arc = Arc(x, y, 1.0), all = Over(arc, Disc(x, y));
            return all > 0.0 ? arc / all : 1.0;   // Clear pixels have the colour of the line too: no light edge when the picture is made smaller
        }

        private static (int Cell, double X, double Y) InCell(int px, int py)
        {
            return (((py / Cell) * Columns) + (px / Cell), (px % Cell) + 0.5 - (Cell / 2.0), (py % Cell) + 0.5 - (Cell / 2.0));
        }

        /// <summary>Alpha of one shape drawn over another.</summary>
        private static double Over(double top, double bottom)
        {
            return top + (bottom * (1.0 - top));
        }

        /// <summary>The border motif of the game, one tile of 56 x 26 px that repeats: two half-offset sets of rings.</summary>
        public static double Frieze(int px, int py)
        {
            double best = 0.0;
            for (int i = -1; i <= 3; i++)
            {
                double cx = i * 28.0, cy = (i & 1) == 0 ? 20.0 : 8.0;
                double r = Math.Sqrt(Math.Pow(px + 0.5 - cx, 2) + Math.Pow(py + 0.5 - cy, 2));
                foreach (double ring in new[] { 18.0, 12.0, 6.0 })
                {
                    best = Math.Max(best, Cover(Math.Abs(r - ring) - 0.9));
                }
            }
            return best;
        }

        private static double ToEnd(double x, double y, double clockwise)
        {
            (double ex, double ey) = End(clockwise);
            return Math.Sqrt(((x - ex) * (x - ex)) + ((y - ey) * (y - ey)));
        }

        private static double Cover(double distance)
        {
            return Math.Max(0.0, Math.Min(1.0, 0.5 - distance));
        }
    }
}
