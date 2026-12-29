using System;

namespace CityChallenges.Logic
{
    /// <summary>What the place of a monument with a large site says: the first answer that is true, in the order of <see cref="SiteRules.Judge"/>.</summary>
    public enum SiteAnswer { Free, Outside, Water, Blocked, TooSteep }

    /// <summary>One point of the site, in world metres.</summary>
    public struct SitePoint
    {
        public readonly double X;
        public readonly double Z;

        public SitePoint(double x, double z)
        {
            X = x;
            Z = z;
        }
    }

    /// <summary>The answer of the place, and for a too steep place the height difference in whole metres (rounded up).</summary>
    public struct SiteResult
    {
        public readonly SiteAnswer Answer;
        public readonly int Metres;

        public SiteResult(SiteAnswer answer, int metres)
        {
            Answer = answer;
            Metres = metres;
        }
    }

    /// <summary>
    /// The place check of a monument that needs a large site: the grid of points, the map edge and the answer. No Unity types.
    /// </summary>
    public static class SiteRules
    {
        /// <summary>Points per side of the grid: 9 x 9 = 81 points, the edge of the slab included.</summary>
        public const int Side = 9;

        /// <summary>
        /// The grid of points of the slab, from (MinX, MinZ) to (MaxX, MaxZ), around the pivot (x, z), turned by the angle as the game turns it.
        /// The turn is the inverse of the one used for the tree cells: worldX = x + localX * cos + localZ * sin,
        /// worldZ = z - localX * sin + localZ * cos. A turn of 90 sends local +Z to world +X.
        /// </summary>
        public static SitePoint[] Points(MonumentModel row, double x, double z, double turnDegrees)
        {
            if (row == null) throw new ArgumentNullException("row");
            double radians = turnDegrees * Math.PI / 180.0;
            double cos = Math.Cos(radians), sin = Math.Sin(radians);

            var points = new SitePoint[Side * Side];
            int index = 0;
            for (int a = 0; a < Side; a++)
            {
                double localX = row.MinX + (row.MaxX - row.MinX) * a / (Side - 1);
                for (int b = 0; b < Side; b++)
                {
                    double localZ = row.MinZ + (row.MaxZ - row.MinZ) * b / (Side - 1);
                    points[index++] = new SitePoint(x + localX * cos + localZ * sin, z - localX * sin + localZ * cos);
                }
            }
            return points;
        }

        /// <summary>True when one point is beyond the edge of the map: |X| or |Z| above the half world.</summary>
        public static bool IsOutside(SitePoint[] points, double halfWorld)
        {
            if (points == null) return false;
            foreach (SitePoint point in points)
            {
                if (Math.Abs(point.X) > halfWorld || Math.Abs(point.Z) > halfWorld) return true;
            }
            return false;
        }

        /// <summary>
        /// The answer of a place. The first true one wins: Outside, Water, Blocked, TooSteep, else Free.
        /// Too steep is a height difference above the limit (with a tolerance of 0.0005 m). Exactly the limit is free.
        /// </summary>
        public static SiteResult Judge(bool outside, bool water, bool blocked, double lowest, double highest, double limit)
        {
            if (outside) return new SiteResult(SiteAnswer.Outside, 0);
            if (water) return new SiteResult(SiteAnswer.Water, 0);
            if (blocked) return new SiteResult(SiteAnswer.Blocked, 0);
            double difference = highest - lowest;
            if (difference > limit + 0.0005)
            {
                return new SiteResult(SiteAnswer.TooSteep, (int)Math.Ceiling(difference - 0.0005));
            }
            return new SiteResult(SiteAnswer.Free, 0);
        }
    }

    /// <summary>
    /// Decides when the place check is read again while the ghost moves: the first time, then only when at least 0.1 s passed since
    /// the last read and the place moved 1 m or more, or the turn changed. Pure: the time is given by the caller.
    /// </summary>
    public sealed class SiteClock
    {
        /// <summary>The shortest time between two reads, in seconds.</summary>
        public const double MinSeconds = 0.1;

        /// <summary>The distance that makes a read due, in metres.</summary>
        public const double MinMoveMetres = 1.0;

        private bool has;
        private double lastSeconds, lastX, lastZ, lastTurn;

        /// <summary>True when a read is due now. A true answer is kept as the last read.</summary>
        public bool Due(double x, double z, double turn, double seconds)
        {
            if (!has)
            {
                Keep(x, z, turn, seconds);
                return true;
            }
            if (seconds - lastSeconds < MinSeconds) return false;

            double dx = x - lastX, dz = z - lastZ;
            bool moved = Math.Sqrt(dx * dx + dz * dz) >= MinMoveMetres;
            bool turned = turn != lastTurn;
            if (!moved && !turned) return false;

            Keep(x, z, turn, seconds);
            return true;
        }

        private void Keep(double x, double z, double turn, double seconds)
        {
            has = true;
            lastX = x;
            lastZ = z;
            lastTurn = turn;
            lastSeconds = seconds;
        }
    }
}
