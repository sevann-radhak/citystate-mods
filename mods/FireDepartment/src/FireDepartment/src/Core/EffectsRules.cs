using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>The option "Effects quality" of the player.</summary>
    public enum EffectsQuality { Low = 0, Normal = 1, High = 2 }

    /// <summary>
    /// What the option "Effects quality" changes: picture distances and counts only, never times, results or saves. Normal, and
    /// an unknown value, are the numbers of the mod without the option.
    /// </summary>
    public static class EffectsRules
    {
        /// <summary>Low thins the flame places of a fire that has more places than this.</summary>
        public const int LowFullPlaces = 8;

        /// <summary>Most fires with real lights. The limit of 8 lights of <see cref="LightBudget"/> stays.</summary>
        public static int MaxLitFires(EffectsQuality quality) => quality == EffectsQuality.Low ? 1 : LightBudget.MaxFires;

        /// <summary>No fire farther than this from the camera (metres) gets lights.</summary>
        public static double FireLightMetres(EffectsQuality quality)
        {
            switch (quality)
            {
                case EffectsQuality.Low: return 300.0;
                case EffectsQuality.High: return 900.0;
                default: return LightBudget.RangeMetres;
            }
        }

        /// <summary>A ladder farther than this from the camera (metres) is drawn stowed.</summary>
        public static double LadderFarMetres(EffectsQuality quality)
        {
            switch (quality)
            {
                case EffectsQuality.Low: return 200.0;
                case EffectsQuality.High: return 900.0;
                default: return LadderPose.FarMetres;
            }
        }

        /// <summary>
        /// Which places of a fire are used: one entry for each place of the plan. Low, with more than <see cref="LowFullPlaces"/>
        /// places: every second flame place, counted for the walls and for the roof apart, so that a burning roof keeps flames.
        /// Smoke places are all used.
        /// </summary>
        public static bool[] UsedPlaces(EffectsQuality quality, IReadOnlyList<FlamePlace> plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            var used = new bool[plan.Count];
            bool thin = quality == EffectsQuality.Low && plan.Count > LowFullPlaces;
            int wall = 0, roof = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                FlamePlace place = plan[i];
                used[i] = !thin || !place.Flames || (place.OnRoof ? roof++ : wall++) % 2 == 0;
            }
            return used;
        }
    }
}
