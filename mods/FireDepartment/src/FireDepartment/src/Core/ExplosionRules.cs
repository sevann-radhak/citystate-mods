using System;

namespace FireDepartment.Core
{
    /// <summary>The light and the sound of an explosion. Times are game seconds for the light and metres or seconds for the sound.</summary>
    public static class ExplosionRules
    {
        // The light: three times as strong at the start, then evenly back to normal.
        private const double FlashPeak = 3.0;
        private const double FlashPeakSeconds = 0.3;
        private const double FlashEndSeconds = 0.7;

        // Sound travels about 340 m in one second; the sound is at most 2 s late.
        private const double SoundSpeed = 340.0;
        private const double MaxSoundDelay = 2.0;

        /// <summary>Factor of the light of a fire, seconds after the explosion started. 1 before 0, after 0.7 s and for NaN.</summary>
        /// <param name="seconds">Game seconds since the explosion started.</param>
        public static double Flash(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0.0 || seconds >= FlashEndSeconds) return 1.0;
            if (seconds < FlashPeakSeconds) return FlashPeak;
            return FlashPeak - (FlashPeak - 1.0) * (seconds - FlashPeakSeconds) / (FlashEndSeconds - FlashPeakSeconds);
        }

        /// <summary>Seconds the sound is late, for a distance in metres: at most 2 s. A bad distance (NaN, infinite or negative) gives 0.</summary>
        /// <param name="metres">Distance from the listener to the explosion.</param>
        public static double SoundDelay(double metres)
        {
            if (double.IsNaN(metres) || double.IsInfinity(metres) || metres < 0.0) return 0.0;
            return Math.Min(MaxSoundDelay, metres / SoundSpeed);
        }

        /// <summary>Volume of the sound of an explosion, 0 to 1 (before the volume of the siren).</summary>
        /// <param name="size">Size of the explosion.</param>
        public static double SoundVolume(ExplosionSize size)
        {
            switch (size)
            {
                case ExplosionSize.Large: return 0.9;
                case ExplosionSize.Medium: return 0.7;
                default: return 0.5;
            }
        }
    }
}
