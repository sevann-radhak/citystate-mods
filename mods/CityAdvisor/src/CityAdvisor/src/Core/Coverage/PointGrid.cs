using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Coverage
{
    /// <summary>
    /// Points in a square grid. <see cref="Collect"/> gives the points in the 3 x 3 cells around a place: with a cell as
    /// large as the radius that matters, every point within that radius is among them (1.2.1 E2, E4). Not thread safe:
    /// <see cref="Found"/> is reused by every call.
    /// </summary>
    public sealed class PointGrid
    {
        private readonly Dictionary<long, int> head = new();
        private readonly int[] next;
        private readonly float cell;

        public PointGrid(IReadOnlyList<float> x, IReadOnlyList<float> z, float cell)
        {
            this.cell = cell;
            next = new int[x.Count];
            Found = new int[x.Count];
            for (int i = x.Count - 1; i >= 0; i--)
            {
                long key = Key(x[i], z[i], 0, 0);
                next[i] = head.TryGetValue(key, out int first) ? first : -1;
                head[key] = i;
            }
        }

        /// <summary>Indices of the points found by the last <see cref="Collect"/>.</summary>
        public int[] Found { get; }

        /// <summary>Finds the points of the cells around a place. Sorted: ascending index, so a sum goes in the order of the list.</summary>
        public int Collect(float x, float z, bool sorted)
        {
            int count = 0;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (head.TryGetValue(Key(x, z, dx, dz), out int i))
                    {
                        for (; i >= 0; i = next[i])
                        {
                            Found[count++] = i;
                        }
                    }
                }
            }
            if (sorted)
            {
                Array.Sort(Found, 0, count);
            }
            return count;
        }

        private long Key(float x, float z, int dx, int dz)
        {
            long cx = (long)Math.Floor(x / cell) + dx;
            long cz = (long)Math.Floor(z / cell) + dz;
            return (cx << 32) ^ (cz & 0xFFFFFFFFL);
        }
    }
}
