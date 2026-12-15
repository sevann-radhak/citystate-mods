using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>One nature source of the game: a tree, flower bed, decoration or fence (LotManager.propAreaData).</summary>
    public readonly struct NatureSource
    {
        public NatureSource(float x, float y, float z, float weight)
        {
            X = x;
            Y = y;
            Z = z;
            Weight = weight;
        }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public float Weight { get; }
    }

    /// <summary>The nature map layer: the sources (dots) and the homes with little nature. Pure logic.</summary>
    public static class NatureLayer
    {
        /// <summary>Most dots drawn. Above it, sources merge into grid cells.</summary>
        public const int MaxSources = 5000;

        /// <summary>Size of a merge cell, in metres.</summary>
        public const float CellMeters = 20f;

        /// <summary>Most home markers drawn.</summary>
        public const int MaxHomes = Rules.Thresholds.MaxNatureMarkers;

        /// <summary>
        /// Up to <paramref name="cap"/> sources: unchanged. Above it: one dot per 20 m cell, at the mean position of
        /// its sources, with their summed weight. If there are still too many cells, the heaviest are kept.
        /// </summary>
        public static IReadOnlyList<NatureSource> Merge(IReadOnlyList<NatureSource> sources, int cap = MaxSources, float cell = CellMeters)
        {
            if (sources == null || sources.Count == 0)
            {
                return Array.Empty<NatureSource>();
            }
            if (sources.Count <= cap)
            {
                return sources;
            }

            return sources
                .GroupBy(s => ((long)Math.Floor(s.X / cell) << 32) ^ (uint)(int)Math.Floor(s.Z / cell))
                .Select(g => new NatureSource(g.Average(s => s.X), g.Average(s => s.Y), g.Average(s => s.Z), g.Sum(s => s.Weight)))
                .OrderByDescending(s => s.Weight)
                .Take(cap)
                .ToList();
        }

        /// <summary>Diameter of a normal dot seen from near, in metres.</summary>
        public const float DotMeters = 5f;

        /// <summary>Biggest dot, in metres: heavy dots seen from far stop here.</summary>
        public const float MaxDotMeters = 30f;

        /// <summary>Camera height at which the dots start to grow.</summary>
        public const float GrowFromHeight = 250f;

        /// <summary>Most growth with the camera far away.</summary>
        public const float MaxZoomScale = 3f;

        /// <summary>
        /// How much the dots grow with the camera height: 1 near, up to <see cref="MaxZoomScale"/> far. In steps of
        /// 0.25, so the mesh is rebuilt only when the step changes.
        /// </summary>
        public static float ZoomScale(float cameraHeight)
        {
            float raw = Math.Max(1f, Math.Min(MaxZoomScale, cameraHeight / GrowFromHeight));
            return (float)Math.Round(raw * 4f) / 4f;
        }

        /// <summary>Diameter of a dot: bigger for heavy dots (up to 3 times) and with the zoom, never above the maximum.</summary>
        public static float DotSize(float weight, float zoomScale)
        {
            float byWeight = Math.Max(0.6f, Math.Min(3f, (float)Math.Sqrt(Math.Max(weight, 0.01f))));
            return Math.Min(MaxDotMeters, DotMeters * byWeight * Math.Max(1f, zoomScale));
        }

        /// <summary>Diameter of the mark of a home with little nature, in metres (SPEC v8.8.1).</summary>
        public const float HomeMeters = 14f;

        /// <summary>Largest diameter of the mark of a home, far from the ground.</summary>
        public const float MaxHomeMeters = 40f;

        /// <summary>
        /// Diameter of the mark of a home: <see cref="HomeMeters"/> near, growing with the zoom like the nature dots, so
        /// the homes stay easy to see from far.
        /// </summary>
        public static float HomeSize(float zoomScale)
        {
            return Math.Min(MaxHomeMeters, HomeMeters * Math.Max(1f, zoomScale));
        }

        /// <summary>
        /// The mark of a home: red (Low) below 35, gold (Fair) below 50, none from 50. Only homes with residents.
        /// </summary>
        public static NatureBand? MarkOf(NatureLot lot)
        {
            if (lot == null || lot.Residents <= 0f)
            {
                return null;
            }

            NatureBand band = NatureSummary.BandOf(lot.Nature);
            return band == NatureBand.Good ? null : band;
        }

        /// <summary>The homes to mark, lowest nature first, at most <paramref name="cap"/>.</summary>
        public static IReadOnlyList<(NatureLot Lot, NatureBand Band)> Homes(IEnumerable<NatureLot> lots, int cap = MaxHomes)
        {
            return (lots ?? Enumerable.Empty<NatureLot>())
                .Select(l => (Lot: l, Band: MarkOf(l)))
                .Where(m => m.Band.HasValue)
                .OrderBy(m => m.Lot.Nature)
                .Take(cap)
                .Select(m => (m.Lot, m.Band.Value))
                .ToList();
        }
    }
}
