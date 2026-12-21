using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>A label's rectangle on the screen (canvas units): the left, bottom, width and height.</summary>
    public readonly struct LabelBox
    {
        public LabelBox(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }

        public float Y { get; }

        public float Width { get; }

        public float Height { get; }

        /// <summary>True when the two rectangles share an area. Rectangles that only touch do not overlap.</summary>
        public bool Overlaps(LabelBox other) =>
            X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
    }

    /// <summary>
    /// 1.5.0 P4: which map labels show. Pure. The labels go by priority: a critical problem, then a warning, a watch and the
    /// rest (rank 0 to 3); inside one rank the nearest to the camera first. A label whose rectangle overlaps one already shown
    /// is hidden. Hidden labels take no room. The icons are not part of this: they always stay.
    /// </summary>
    public static class LabelLayout
    {
        /// <summary>The rank of a building's label: 0 critical, 1 warning, 2 watch, 3 the rest (information and ok).</summary>
        public static int Rank(Severity severity) => severity switch
        {
            Severity.Critical => 0,
            Severity.Warning => 1,
            Severity.Watch => 2,
            _ => 3,
        };

        /// <summary>
        /// The labels shown, by the index of each item. Each item: its rank, its depth (the distance to the camera, smaller is nearer)
        /// and its rectangle.
        /// </summary>
        public static bool[] Place(IReadOnlyList<(int Rank, float Depth, LabelBox Box)> items)
        {
            bool[] shown = new bool[items.Count];
            List<int> order = new(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                order.Add(i);
            }
            order.Sort((a, b) =>
            {
                int byRank = items[a].Rank.CompareTo(items[b].Rank);
                if (byRank != 0)
                {
                    return byRank;
                }

                int byDepth = items[a].Depth.CompareTo(items[b].Depth);
                return byDepth != 0 ? byDepth : a.CompareTo(b);
            });


            List<LabelBox> placed = new(items.Count);
            foreach (int i in order)
            {
                LabelBox box = items[i].Box;
                bool clear = true;
                foreach (LabelBox other in placed)
                {
                    if (box.Overlaps(other))
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                {
                    placed.Add(box);
                    shown[i] = true;
                }
            }
            return shown;
        }
    }
}
