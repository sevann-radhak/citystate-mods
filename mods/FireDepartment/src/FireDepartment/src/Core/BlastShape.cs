using System;

namespace FireDepartment.Core
{
    /// <summary>What is drawn together, from the back to the front. Smoke and dust take the light of the day; fire has its own light.</summary>
    public enum BlastLayer { Back = 0, Fire = 1, Front = 2 }

    /// <summary>One square of the picture of an explosion at one moment, turned to the camera. Metres, from the middle of the explosion at the ground.</summary>
    public struct BlastSquare
    {
        public float X, Y, Z;

        /// <summary>Half of the side of the square. What is seen in it fills about two thirds.</summary>
        public float Half;

        /// <summary>Turn in the plane of the picture, in radians.</summary>
        public float Turn;

        /// <summary>Drawn this much nearer to the camera, at the same place of the picture: the ground and the roof do not cut it.</summary>
        public float Pull;

        /// <summary>Cell of the picture Images/blast.png, 0 to 63, in rows of 8 from the top.</summary>
        public int Cell;

        /// <summary>It lies on the ground: a corner that would be below the ground is moved up to it, at the same place of the picture.</summary>
        public bool OnGround;

        /// <summary>Left and right change places.</summary>
        public bool Mirrored;

        public BlastLayer Layer;
    }

    /// <summary>The facts of one medium or large explosion.</summary>
    public struct BlastFacts
    {
        public ExplosionSize Size;
        public EffectsQuality Quality;

        /// <summary>Height of the middle of the explosion above the ground, in metres.</summary>
        public double Height;

        /// <summary>Half of the larger side of the building, in metres.</summary>
        public double HalfBuilding;

        /// <summary>The way of the wind in metres per second.</summary>
        public double WindX, WindZ;
    }

    /// <summary>
    /// The picture of a medium or large explosion as a function of the time since its start: seven bursts of fire one after the other, a
    /// column of smoke that opens at its top, and for a large one a low ring of dust and some debris. The number of squares is fixed, so
    /// the cost of a frame has a limit. Nothing here knows the game, and nothing allocates after the first call.
    /// </summary>
    public static class BlastShape
    {
        /// <summary>Game seconds after which nothing is left.</summary>
        public const double EndSeconds = 12.4;

        /// <summary>Beyond this distance from the camera (metres) only the smoke is drawn.</summary>
        public const double FarMetres = 600.0;

        public const int Bursts = 7;
        public const int LobesPerBurst = 9;
        public const int FireSquares = Bursts * LobesPerBurst + 1; // and the flash
        public const int CapSquares = 42;
        public const int StemSquares = 18;
        public const int SmokeSquares = CapSquares + StemSquares;
        public const int GlowSquares = 14; // the light of the fire under the smoke
        public const int DustSquares = 96;
        public const int DebrisSquares = 20;

        /// <summary>The most squares of one explosion. One explosion at a time: the limit of a frame.</summary>
        public const int MaxSquares = FireSquares + SmokeSquares + GlowSquares + DustSquares + DebrisSquares;

        /// <summary>The last fire is black after this time.</summary>
        public const double FireEnd = 2.26;

        /// <summary>The dust has settled after this time.</summary>
        public const double DustEnd = 6.5;

        // The picture: rows of 8 cells.
        private const int FireCells = 0, FireAges = 16, SmokeCells = 32, DustCells = 48, GlowCells = 56, FlashCell = 60, DebrisCell = 61, BurningCell = 62, Steps = 8;

        private const double FireBright = 1.4;
        private const double MediumScale = 0.55;
        private const double FrontDelay = 0.9; // the smoke on the side of the camera does not hide the fire too soon
        private const double GlowEnd = 1.9;
        private const double FlashEnd = 0.16;
        private const double FadeStart = 8.5;
        private const double Golden = 2.399963; // the golden angle: no two places on one line

        // The bursts: start (s), life (s), distance from the middle (m), height at the start (m), size (m), way up (m).
        private static readonly double[] Start = { 0.0, 0.06, 0.13, 0.22, 0.32, 0.45, 0.60 };
        private static readonly double[] Life = { 1.65, 1.60, 1.75, 1.60, 1.80, 1.65, 1.55 };
        private static readonly double[] Away = { 0.6, 5.6, 6.6, 7.0, 2.0, 5.4, 0.8 };
        private static readonly double[] From = { 2.5, 1.0, 2.5, 0.5, 7.0, 3.5, 11.0 };
        private static readonly double[] Big = { 7.6, 5.4, 6.2, 4.6, 5.8, 4.4, 4.0 };
        private static readonly double[] Way = { 5.0, 2.5, 4.5, 2.0, 8.0, 5.0, 9.0 };

        // For the order from far to near.
        private static readonly float[] Depth = new float[MaxSquares];

        /// <summary>True when the explosion is over: at the end, after it, or for a bad time.</summary>
        public static bool Over(double seconds) => double.IsNaN(seconds) || seconds < 0.0 || seconds >= EndSeconds;

        /// <summary>Factor on the colour of the fire: brighter than white only at the first moment, then even. The picture has the colours.</summary>
        public static double FireLight(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0.0) return FireBright;
            return FireBright + 0.8 * Math.Max(0.0, 1.0 - seconds / 0.2);
        }

        /// <summary>Opacity of the smoke and the dust: even, and gone at the end.</summary>
        public static double SmokeOpacity(double seconds)
        {
            if (Over(seconds)) return 0.0;
            return 1.0 - Smooth((seconds - FadeStart) / (EndSeconds - FadeStart));
        }

        /// <summary>
        /// Writes the squares of this moment, sorted: the layers in their order, and in each layer from far to near.
        /// </summary>
        /// <param name="squares">Room for <see cref="MaxSquares"/>.</param>
        /// <param name="facts">The explosion.</param>
        /// <param name="seconds">Game seconds since its start.</param>
        /// <param name="far">True beyond <see cref="FarMetres"/>.</param>
        /// <param name="eyeX">Direction from the explosion to the camera (length 1), x.</param>
        /// <param name="eyeY">The same, y.</param>
        /// <param name="eyeZ">The same, z.</param>
        /// <returns>How many squares there are.</returns>
        public static int Fill(BlastSquare[] squares, in BlastFacts facts, double seconds, bool far, double eyeX, double eyeY, double eyeZ)
        {
            if (squares == null) throw new ArgumentNullException(nameof(squares));
            if (squares.Length < MaxSquares) throw new ArgumentException("room for " + MaxSquares + " squares", nameof(squares));
            if (facts.Size == ExplosionSize.Small || Over(seconds)) return 0;

            bool low = facts.Quality == EffectsQuality.Low;
            double half = Usable(facts.HalfBuilding), height = Usable(facts.Height);
            // A larger building has a larger explosion, within limits.
            double scale = facts.Size == ExplosionSize.Large ? Math.Min(1.3, Math.Max(0.85, half / 18.0)) : MediumScale;
            int count = 0;
            if (facts.Size == ExplosionSize.Large && !low && !far) Dust(squares, ref count, seconds, half);
            Smoke(squares, ref count, facts, seconds, scale, height, low, far, eyeX, eyeZ);
            if (!far)
            {
                Fire(squares, ref count, seconds, scale, height, low);
                if (facts.Size == ExplosionSize.Large && !low) Debris(squares, ref count, seconds, scale, height);
            }
            Sort(squares, count, eyeX, eyeY, eyeZ);
            return count;
        }

        private static void Fire(BlastSquare[] squares, ref int count, double seconds, double scale, double height, bool low)
        {
            if (seconds < FlashEnd)
            {
                double share = seconds / FlashEnd;
                Add(squares, ref count, 0.0, height + 3.0 * scale, 0.0, (9.0 + 9.0 * share) * (1.0 - 0.6 * share * share) * scale, 0.0, 6.0 * scale, FlashCell, false, BlastLayer.Fire);
            }
            for (int b = 0; b < Bursts; b++)
            {
                double angle = Golden * b + 0.7, out0 = Away[b];
                for (int i = 0; i < LobesPerBurst; i++)
                {
                    if (low && i % 2 == 1) continue;
                    int seed = b * LobesPerBurst + i;
                    // The lobes of a burst go off within a tenth of a second, and each one has its own life.
                    double age = (seconds - Start[b] - 0.10 * Share(seed, 0)) / (Life[b] * (0.82 + 0.18 * Share(seed, 1)));
                    if (age < 0.0 || age >= 1.0) continue;
                    double open = 1.0 - Math.Exp(-7.0 * age); // fast at first
                    // The first lobe is the middle of the burst; the others sit around it, not below the roof.
                    double around = Golden * i + b, up = i == 0 ? 0.0 : -0.25 + 1.2 * ((i - 0.5) / (LobesPerBurst - 1));
                    double flat = i == 0 ? 0.0 : Math.Sqrt(Math.Max(0.0, 1.0 - up * up));
                    double reach = Big[b] * 0.82 * open;
                    double x = Math.Cos(angle) * out0 * (0.45 + 0.55 * open) + Math.Cos(around) * flat * reach;
                    double z = Math.Sin(angle) * out0 * (0.45 + 0.55 * open) + Math.Sin(around) * flat * reach;
                    double y = From[b] + Way[b] * age * (1.4 - 0.4 * age) + up * reach;
                    double size = Big[b] * (i == 0 ? 1.30 : 0.66 + 0.40 * Share(seed, 2)) * (0.30 + 0.70 * open) * (low ? 1.2 : 1.0);
                    int cell = FireCells + (seed % 2) * FireAges + Math.Min(FireAges - 1, (int)(age * FireAges));
                    Add(squares, ref count, x * scale, height + y * scale, z * scale, size * scale, 6.283 * Share(seed, 3), size * 0.6 * scale, cell, seed % 3 == 0, BlastLayer.Fire);
                }
            }
        }

        private static void Smoke(BlastSquare[] squares, ref int count, in BlastFacts facts, double seconds, double scale, double height, bool low, bool far, double eyeX, double eyeZ)
        {
            // The top of the column: it rises fast, then slower, and opens.
            double top = 5.0 + 9.0 * (1.0 - Math.Exp(-seconds / 0.5)) + 26.0 * (1.0 - Math.Exp(-seconds / 2.8));
            double wide = 3.4 + 12.0 * (1.0 - Math.Exp(-seconds / 2.2));
            double tall = wide * 0.62;
            int glow = 0;
            for (int i = 0; i < SmokeSquares; i++)
            {
                if (low && i % 2 == 1) continue;
                bool cap = i < CapSquares;
                double x, y, z, size, age, share;
                if (cap)
                {
                    double start = 0.22 + 0.75 * Share(i, 4);
                    age = seconds - start;
                    if (age <= 0.0) continue;
                    double grow = 1.0 - Math.Exp(-3.0 * age);
                    // Around a flat ball, more at the rim, open below. It turns outward: the lobes go down at the rim.
                    double up = 1.0 - 1.45 * ((i + 0.5) / CapSquares) - 0.10 * (1.0 - Math.Exp(-seconds / 5.0));
                    up = Math.Max(-0.6, up);
                    double flat = Math.Sqrt(1.0 - up * up) * (0.62 + 0.38 * Share(i, 5)), angle = Golden * i;
                    x = Math.Cos(angle) * flat * wide;
                    z = Math.Sin(angle) * flat * wide;
                    y = top + up * tall;
                    size = (3.6 + 5.0 * (1.0 - Math.Exp(-seconds / 3.0))) * (0.72 + 0.56 * Share(i, 6)) * (0.25 + 0.75 * grow);
                    share = (seconds - 3.2 - 1.6 * Share(i, 7)) / 7.6;
                }
                else
                {
                    int k = i - CapSquares;
                    double place = (k + 0.5) / StemSquares, start = 0.45 + 1.0 * Share(i, 4);
                    age = seconds - start;
                    if (age <= 0.0) continue;
                    bool front = Math.Cos(Golden * k) * eyeX + Math.Sin(Golden * k) * eyeZ > 0.0;
                    if (front) age -= FrontDelay;
                    if (age <= 0.0) continue;
                    double grow = 1.0 - Math.Exp(-2.5 * age);
                    double angle = Golden * k, narrow = 2.0 + 2.4 * Math.Abs(place - 0.35) + 0.25 * seconds;
                    // After a while no new smoke comes from the roof, and the foot of the column goes up.
                    double foot = 1.5 + 1.5 * Math.Max(0.0, seconds - 2.0);
                    x = Math.Cos(angle) * narrow;
                    z = Math.Sin(angle) * narrow;
                    y = foot + (top - tall * 0.4 - foot) * place;
                    size = (3.4 + 0.42 * seconds) * (0.75 + 0.5 * Share(i, 6)) * (0.25 + 0.75 * grow);
                    share = (seconds - 1.9 - 1.4 * Share(i, 7) - 1.6 * place) / 5.6;
                }
                if (share >= 1.0) continue;
                int step = share <= 0.0 ? 0 : (int)(share * Steps);
                // The wind takes the high smoke more than the low one.
                double carried = seconds * Math.Min(1.0, y / 25.0) * 0.8;
                double wx = x * scale + Usable(facts.WindX, true) * carried, wz = z * scale + Usable(facts.WindZ, true) * carried;
                double half = size * (1.0 + 0.45 * Math.Max(0.0, share)) * (low ? 1.3 : 1.0) * scale;
                int shape = i % 2;
                double turn = (Share(i, 8) - 0.5) * 0.7;
                bool mirrored = i % 4 >= 2;
                // Late smoke of the column on the side of the camera goes in front of the fire.
                BlastLayer layer = !cap && x * eyeX + z * eyeZ > 0.0 ? BlastLayer.Front : BlastLayer.Back;
                Add(squares, ref count, wx, height + y * scale, wz, half, turn, 0f, SmokeCells + shape * Steps + step, mirrored, layer);

                // The fire lights the smoke from below while it burns: the first shape has a second picture with only this light.
                if (far || seconds >= GlowEnd || shape != 0 || layer != BlastLayer.Back || glow >= GlowSquares) continue;
                if (cap && i < CapSquares / 3) continue; // the upper lobes do not see the fire
                glow++;
                Add(squares, ref count, wx, height + y * scale, wz, half, turn, 0.05, GlowCells + Math.Min(3, (int)(4.0 * seconds / GlowEnd)), mirrored, BlastLayer.Fire);
            }
        }

        private static void Dust(BlastSquare[] squares, ref int count, double seconds, double half)
        {
            if (seconds >= DustEnd) return;
            double push = 1.0 - Math.Exp(-seconds / 1.3);
            for (int i = 0; i < DustSquares; i++)
            {
                // Two rings, one behind the other, with uneven steps: one soft band and no row of balls.
                int row = i % 2;
                double angle = 2.0 * Math.PI * (i + 0.7 * Share(i, 9)) / DustSquares;
                double radius = half * 1.08 + 2.0 + (row == 0 ? 12.0 : 8.0) * push * (0.86 + 0.28 * Share(i, 10));
                double size = (3.0 + 3.6 * push) * (0.80 + 0.45 * Share(i, 11)) * Math.Min(1.0, 0.35 + 5.0 * seconds);
                double share = (seconds / DustEnd) * (0.90 + 0.2 * Share(i, 12));
                if (share >= 1.0) continue;
                Add(squares, ref count, Math.Cos(angle) * radius, size * 0.36, Math.Sin(angle) * radius, size, (Share(i, 13) - 0.5) * 0.5, 0.0,
                    DustCells + (int)(share * Steps), i % 4 >= 2, BlastLayer.Back);
                squares[count - 1].OnGround = true;
            }
        }

        private static void Debris(BlastSquare[] squares, ref int count, double seconds, double scale, double height)
        {
            for (int i = 0; i < DebrisSquares; i++)
            {
                double t = seconds - 0.04 - 0.25 * Share(i, 14);
                if (t <= 0.0) continue;
                double angle = Golden * i, speed = 6.0 + 12.0 * Share(i, 15), climb = 11.0 + 13.0 * Share(i, 16);
                double y = height + 1.0 + climb * t - 9.81 * t * t / 2.0;
                if (y <= 0.2) continue; // on the ground
                bool burning = t < 0.5 + 0.9 * Share(i, 17);
                Add(squares, ref count, Math.Cos(angle) * speed * t, y, Math.Sin(angle) * speed * t, (0.45 + 0.55 * Share(i, 18)) * scale,
                    6.283 * Share(i, 19) + (4.0 + 6.0 * Share(i, 20)) * t, 0.0, burning ? BurningCell : DebrisCell, false, burning ? BlastLayer.Fire : BlastLayer.Front); // dark pieces take the light of the day
            }
        }

        private static void Add(BlastSquare[] squares, ref int count, double x, double y, double z, double half, double turn, double pull, int cell, bool mirrored, BlastLayer layer)
        {
            squares[count++] = new BlastSquare
            {
                X = (float)x, Y = (float)y, Z = (float)z, Half = (float)half, Turn = (float)turn, Pull = (float)pull, Cell = cell, Mirrored = mirrored, Layer = layer,
            };
        }

        // By layer, then from far to near. An insertion sort: at most a few hundred squares, in nearly the same order each time.
        private static void Sort(BlastSquare[] squares, int count, double eyeX, double eyeY, double eyeZ)
        {
            const float LayerStep = 100000f;
            for (int i = 0; i < count; i++)
            {
                BlastSquare s = squares[i];
                float key = (float)(s.X * eyeX + s.Y * eyeY + s.Z * eyeZ) + (int)s.Layer * LayerStep;
                // The glow lies on the smoke behind the fire, and the flash in front of it.
                if (s.Cell >= GlowCells && s.Cell < FlashCell) key -= LayerStep / 4f;
                if (s.Cell == FlashCell) key += LayerStep / 4f;
                int j = i - 1;
                while (j >= 0 && Depth[j] > key)
                {
                    Depth[j + 1] = Depth[j];
                    squares[j + 1] = squares[j];
                    j--;
                }
                Depth[j + 1] = key;
                squares[j + 1] = s;
            }
        }

        // An even spread from 0 to 1: the same number for the same index, another one for each use.
        private static double Share(int index, int use)
        {
            double v = (index + 1) * 0.6180339887 + (use + 1) * 0.7548776662 + (index + 1) * (use + 1) * 0.5698402910;
            return v - Math.Floor(v);
        }

        private static double Smooth(double share)
        {
            double s = Math.Min(1.0, Math.Max(0.0, share));
            return s * s * (3.0 - 2.0 * s);
        }

        private static double Usable(double value, bool signed = false)
            => double.IsNaN(value) || double.IsInfinity(value) || (value < 0.0 && !signed) ? 0.0 : value;
    }
}
