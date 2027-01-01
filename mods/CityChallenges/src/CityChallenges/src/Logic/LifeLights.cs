using System;
using System.Collections.Generic;

namespace CityChallenges.Logic
{
    /// <summary>
    /// Which lights of the life sets are real: only those of the works nearest to the point that the camera looks at,
    /// with a fixed maximum for the whole city. The others keep their glow and flames. No Unity types.
    /// </summary>
    public static class LifeLights
    {
        public const int MaxLights = 24;
        public const int MaxWorks = 3;
        public const float Range = 600f;

        /// <summary>
        /// For each work, how many of its lights are on. distances: from the point the camera looks at, along the ground, in metres. wanted: the lights of its set.
        /// The nearest work takes its lights first.
        /// </summary>
        public static int[] Share(IList<float> distances, IList<int> wanted, int maxLights = MaxLights, int maxWorks = MaxWorks, float range = Range)
        {
            var given = new int[distances.Count];
            var order = new List<int>();
            for (int i = 0; i < distances.Count; i++)
            {
                if (distances[i] <= range && wanted[i] > 0) order.Add(i);
            }
            order.Sort((a, b) => distances[a] != distances[b] ? distances[a].CompareTo(distances[b]) : a.CompareTo(b));
            int left = maxLights;
            for (int i = 0; i < order.Count && i < maxWorks && left > 0; i++)
            {
                given[order[i]] = Math.Min(left, wanted[order[i]]);
                left -= given[order[i]];
            }
            return given;
        }
    }
}
