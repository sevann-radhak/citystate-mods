using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>
    /// A grid of bounding boxes (2.6.0 B8). Each item is put in every cell its box touches. A query returns every item
    /// whose box touches the query box, each item once. Never misses an item: it only narrows the work of the free check.
    /// Item ids are the caller's (the list index of the lots or the streets).
    /// </summary>
    public sealed class ZoneIndex
    {
        /// <summary>The side of one grid cell, in metres. Larger than a cell of the free strip (24 m).</summary>
        public const float CellSize = 64f;

        private readonly Dictionary<long, List<int>> buckets = new(4096);
        private int[] marks = new int[0];
        private int generation;

        /// <summary>Puts an item in the grid. The box is the item's bounds (min and max of X and Z).</summary>
        public void Add(int id, double minX, double minZ, double maxX, double maxZ)
        {
            if (id < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }
            int x0 = Cell(minX), x1 = Cell(maxX), z0 = Cell(minZ), z1 = Cell(maxZ);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    long key = Key(x, z);
                    if (!buckets.TryGetValue(key, out List<int> list))
                    {
                        list = new List<int>(4);
                        buckets[key] = list;
                    }
                    list.Add(id);
                }
            }
        }

        /// <summary>Fills <paramref name="into"/> with the ids whose box may touch the query box, each id once.</summary>
        public void Query(double minX, double minZ, double maxX, double maxZ, List<int> into)
        {
            into.Clear();
            generation++;
            if (generation == int.MaxValue)
            {
                Array.Clear(marks, 0, marks.Length);
                generation = 1;
            }
            int x0 = Cell(minX), x1 = Cell(maxX), z0 = Cell(minZ), z1 = Cell(maxZ);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    if (!buckets.TryGetValue(Key(x, z), out List<int> list))
                    {
                        continue;
                    }
                    foreach (int id in list)
                    {
                        if (id >= marks.Length)
                        {
                            Array.Resize(ref marks, Math.Max(id + 1, marks.Length * 2));
                        }
                        if (marks[id] != generation)
                        {
                            marks[id] = generation;
                            into.Add(id);
                        }
                    }
                }
            }
        }

        /// <summary>Forgets every item. The marks keep their size.</summary>
        public void Clear()
        {
            buckets.Clear();
        }

        private static int Cell(double v) => (int)Math.Floor(v / CellSize);

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    }
}
