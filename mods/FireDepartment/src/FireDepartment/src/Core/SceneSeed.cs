using System;

namespace FireDepartment.Core
{
    /// <summary>
    /// The seed of a fire scene and its random streams. The same facts always give the same seed, on every run and after a load,
    /// so a fire looks the same each time. This code does not use <see cref="System.Random"/>, which can differ between runtimes.
    /// </summary>
    public static class SceneSeed
    {
        /// <summary>Stream for the character of the fire.</summary>
        public const uint CharacterStream = 1;

        /// <summary>Stream for the places, sizes, speed and corner of the fire.</summary>
        public const uint PlacesStream = 2;

        /// <summary>Stream for the explosions of the fire.</summary>
        public const uint ExplosionStream = 3;

        // Time limits above this count as this value (seconds).
        private const double MaxLimit = 100000.0;

        // FNV-1a offset basis and prime (32 bit).
        private const uint FnvOffset = 2166136261u;
        private const uint FnvPrime = 16777619u;

        /// <summary>
        /// Seed of a fire from the lot, the year the building was made (month count) and the time limit. The limit is taken in tenths of
        /// a second, so 0.1 s of change gives another seed. A limit that is NaN, infinite or negative counts as 0.
        /// </summary>
        /// <param name="lotIndex">Index of the lot.</param>
        /// <param name="builtMonth">Month the building was made, as a number.</param>
        /// <param name="limit">Time limit of the fire in seconds.</param>
        public static uint Of(int lotIndex, int builtMonth, double limit)
        {
            double seconds = double.IsNaN(limit) || double.IsInfinity(limit) || limit < 0.0 ? 0.0 : Math.Min(limit, MaxLimit);
            int tenths = (int)Math.Round(seconds * 10.0, MidpointRounding.AwayFromZero);

            unchecked
            {
                uint hash = FnvOffset;
                hash = (hash ^ (uint)lotIndex) * FnvPrime;
                hash = (hash ^ (uint)builtMonth) * FnvPrime;
                hash = (hash ^ (uint)tenths) * FnvPrime;
                return hash;
            }
        }
    }

    /// <summary>
    /// Random numbers for one stream of a scene. Each value is in [0, 1). The same seed and stream give the same sequence on every
    /// runtime. Two streams of one seed give different sequences.
    /// </summary>
    public sealed class SceneDice : IDice
    {
        // Golden ratio step (32 bit), also used to separate the streams.
        private const uint Step = 0x9E3779B9u;

        private uint _state;

        /// <summary>Create the sequence for a seed and a stream.</summary>
        public SceneDice(uint seed, uint stream)
        {
            unchecked
            {
                _state = seed ^ (stream * Step);
            }
        }

        /// <summary>Next value in [0, 1).</summary>
        public double Next()
        {
            unchecked
            {
                _state += Step;
                uint z = _state;
                z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
                z = (z ^ (z >> 13)) * 0xC2B2AE35u;
                z ^= z >> 16;
                return z / 4294967296.0;
            }
        }
    }
}
