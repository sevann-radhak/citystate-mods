using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Drawing
{
    /// <summary>Ground heights on a 20 m grid, read once and kept: many service areas share the same ground.</summary>
    public sealed class GroundGrid
    {
        public const float Cell = 20f;
        private readonly Func<float, float, float> sample;
        private readonly Dictionary<(int, int), float> heights = new();

        public GroundGrid(Func<float, float, float> sample) => this.sample = sample;

        /// <summary>Changes at each Clear: a mesh made with old heights must be built again.</summary>
        public int Version { get; private set; }

        public void Clear()
        {
            heights.Clear();
            Version++;
        }

        /// <summary>The ground height at (x, z), bilinear between the four grid points around it.</summary>
        public float HeightAt(float x, float z)
        {
            double gx = x / Cell, gz = z / Cell;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = (float)(gx - ix), fz = (float)(gz - iz);
            float low = Mix(At(ix, iz), At(ix + 1, iz), fx);
            float high = Mix(At(ix, iz + 1), At(ix + 1, iz + 1), fx);
            return Mix(low, high, fz);
        }

        private float At(int ix, int iz)
        {
            if (!heights.TryGetValue((ix, iz), out float h))
            {
                h = sample(ix * Cell, iz * Cell);
                heights[(ix, iz)] = h;
            }
            return h;
        }

        private static float Mix(float a, float b, float t) => a + ((b - a) * t);
    }
}
