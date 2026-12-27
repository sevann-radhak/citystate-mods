using System;

namespace CityChallenges.Logic
{
    /// <summary>
    /// How dark the evening is, from 0 (day) to 1 (night), for the light of the flames. No Unity types.
    /// The hour of the day is in hours from 0 to 24; the night begins at <paramref name="nightBegins"/> hours (the game's maxHour).
    /// The fold at noon makes 7:00 and 17:00 the same.
    /// </summary>
    public static class WonderDusk
    {
        /// <summary>The hour from which the evening starts to count.</summary>
        public const float EveningStart = 16f;

        /// <summary>
        /// The darkness of the hour. When the night begins before the evening starts (a bad value), the result is 1 from the
        /// evening on and 0 before it: never an error.
        /// </summary>
        public static float Of(float hour, float nightBegins)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour) || float.IsNaN(nightBegins) || float.IsInfinity(nightBegins)) return 0f;

            float folded = 12f + Math.Abs(hour - 12f);
            if (nightBegins <= EveningStart) return folded >= EveningStart ? 1f : 0f;

            float value = (folded - EveningStart) / (nightBegins - EveningStart);
            return Math.Max(0f, Math.Min(1f, value));
        }
    }
}
