using System;

namespace FireDepartment.Core
{
    /// <summary>
    /// Rules of the sound of the fire: how loud each fire is, its pitch, which fire is heard, and how the volume moves. Times are
    /// real seconds. Nothing here knows the game.
    /// </summary>
    public static class FireSoundRules
    {
        // Volume of a fire: a base share, and the rest with the intensity of the fire.
        private const double BaseVolume = 0.4;
        private const double IntensityVolume = 0.6;

        // A smoulder is quieter than the other fires.
        private const double SmoulderShare = 0.5;

        // Walls and industry sound a little lower.
        private const double LowPitch = 0.85;

        // The heard fire stays while no other fire is nearer than this share of its distance.
        private const double KeepShare = 0.8;

        // The volume moves by at most this much (of 0 to 1) each second.
        private const double MaxStepPerSecond = 1.0;

        /// <summary>Volume of one fire, 0 to 1. NaN intensity counts as 0.</summary>
        /// <param name="character">Kind of fire picture.</param>
        /// <param name="intensity">Intensity of the fire, 0 to 1.</param>
        public static double Volume(FireCharacter character, double intensity)
        {
            double clamped = double.IsNaN(intensity) ? 0.0 : Math.Min(1.0, Math.Max(0.0, intensity));
            double volume = BaseVolume + IntensityVolume * clamped;
            return character == FireCharacter.Smoulder ? volume * SmoulderShare : volume;
        }

        /// <summary>Pitch of one fire: lower for a wall fire and an industrial fire, normal for the others.</summary>
        /// <param name="character">Kind of fire picture.</param>
        public static double Pitch(FireCharacter character)
        {
            return character == FireCharacter.Wall || character == FireCharacter.Industrial ? LowPitch : 1.0;
        }

        /// <summary>
        /// Index of the fire to hear, or -1 for none. The nearest fire within the range is heard. The current fire stays while it is
        /// in range and no other fire is nearer than <see cref="KeepShare"/> of its distance.
        /// </summary>
        /// <param name="distances">Distance of each fire in metres; NaN counts as out of range.</param>
        /// <param name="count">Number of fires in <paramref name="distances"/> to use.</param>
        /// <param name="current">Index of the fire heard now, or -1.</param>
        /// <param name="range">Reach in metres.</param>
        public static int Choose(double[] distances, int count, int current, double range)
        {
            if (distances == null) throw new ArgumentNullException(nameof(distances));
            count = Math.Min(count, distances.Length);
            if (count <= 0) return -1;

            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                double d = distances[i];
                if (!InRange(d, range)) continue;
                if (nearest < 0 || d < distances[nearest]) nearest = i;
            }
            if (nearest < 0) return -1;

            if (current >= 0 && current < count && InRange(distances[current], range))
            {
                double keep = KeepShare * distances[current];
                bool othersFar = true;
                for (int i = 0; i < count && othersFar; i++)
                {
                    if (i != current && distances[i] < keep) othersFar = false;
                }
                if (othersFar) return current;
            }
            return nearest;
        }

        /// <summary>One step of a volume towards its target: at most 1 for each second, never past the target.</summary>
        /// <param name="volume">Volume now, 0 to 1.</param>
        /// <param name="target">Volume wanted, 0 to 1.</param>
        /// <param name="seconds">Real seconds of the step. Zero or less, or NaN: no change.</param>
        public static double Step(double volume, double target, double seconds)
        {
            if (!(seconds > 0.0)) return volume;
            double most = MaxStepPerSecond * seconds;
            double change = target - volume;
            if (change > most) return volume + most;
            if (change < -most) return volume - most;
            return target;
        }

        private static bool InRange(double distance, double range) => !double.IsNaN(distance) && distance <= range;
    }
}
