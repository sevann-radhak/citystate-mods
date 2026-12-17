using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Nature of one home lot: the game's realtime.parksNature, 0 to 100 (LotUtils). It samples the Environment map:
    /// vegetation, water, and the trees, flowers, decorations and fences near the lot raise it. Health target + (nature - 50) x 0.2.
    /// </summary>
    public sealed record NatureLot(int LotIndex, float Residents, float Nature, float X, float Y, float Z);

    /// <summary>Colour band of a nature value.</summary>
    public enum NatureBand
    {
        Low,
        Fair,
        Good,
    }

    /// <summary>Nature near the homes of the city: the Nature card and the low-nature advice. Pure logic.</summary>
    public sealed class NatureSummary
    {
        private NatureSummary(float residents, float average, float shareBelowGood, int homes, IReadOnlyList<NatureLot> lowLots, int lowCount,
            IReadOnlyList<(NatureLot Lot, NatureBand Band)> marked)
        {
            Marked = marked;
            Residents = residents;
            Average = average;
            ShareBelowGood = shareBelowGood;
            Homes = homes;
            LowLots = lowLots;
            LowCount = lowCount;
        }

        /// <summary>No homes with residents.</summary>
        public static NatureSummary Empty { get; } = new(0f, 0f, 0f, 0, Array.Empty<NatureLot>(), 0,
            Array.Empty<(NatureLot, NatureBand)>());

        /// <summary>Residents of the homes read.</summary>
        public float Residents { get; }

        /// <summary>Resident-weighted average nature, 0 to 100.</summary>
        public float Average { get; }

        /// <summary>Percent of the residents who live with nature below the good mark (50).</summary>
        public float ShareBelowGood { get; }

        /// <summary>Home lots with residents.</summary>
        public int Homes { get; }

        /// <summary>Home lots with low nature (below 35), lowest first, at most <see cref="Thresholds.MaxNatureMarkers"/>.</summary>
        public IReadOnlyList<NatureLot> LowLots { get; }

        /// <summary>All the home lots with low nature, also the ones not in <see cref="LowLots"/>.</summary>
        public int LowCount { get; }

        /// <summary>Homes marked on the map: red below 35, gold below 50, lowest first (see <see cref="NatureLayer"/>).</summary>
        public IReadOnlyList<(NatureLot Lot, NatureBand Band)> Marked { get; }

        public bool HasHomes => Residents > 0f;

        public NatureBand Band => BandOf(Average);

        /// <summary>Lots without residents are left out. Values are kept inside 0 .. 100.</summary>
        public static NatureSummary Of(IEnumerable<NatureLot> lots)
        {
            List<NatureLot> homes = (lots ?? Enumerable.Empty<NatureLot>()).Where(l => l != null && l.Residents > 0f).ToList();
            float residents = homes.Sum(l => l.Residents);
            if (residents <= 0f)
            {
                return Empty;
            }

            float weighted = homes.Sum(l => l.Residents * Clamp(l.Nature));
            float below = homes.Where(l => Clamp(l.Nature) < Thresholds.NatureGood).Sum(l => l.Residents);
            List<NatureLot> low = homes.Where(l => Clamp(l.Nature) < Thresholds.NatureLow).OrderBy(l => l.Nature).ToList();
            return new NatureSummary(residents, weighted / residents, below / residents * 100f, homes.Count,
                low.Take(Thresholds.MaxNatureMarkers).ToList(), low.Count, NatureLayer.Homes(homes));
        }

        /// <summary>Good from 50, fair from 35, low below 35.</summary>
        public static NatureBand BandOf(float nature)
        {
            return nature >= Thresholds.NatureGood ? NatureBand.Good : nature >= Thresholds.NatureLow ? NatureBand.Fair : NatureBand.Low;
        }

        /// <summary>The severity of the low-nature advice: warning below 35, information below 50, none from 50.</summary>
        public static Severity? SeverityOf(NatureSummary summary)
        {
            if (summary == null || !summary.HasHomes)
            {
                return null;
            }

            return summary.Band switch
            {
                NatureBand.Low => Severity.Warning,
                NatureBand.Fair => Severity.Info,
                _ => null,
            };
        }

        private static float Clamp(float value)
        {
            return float.IsNaN(value) || value < 0f ? 0f : value > 100f ? 100f : value;
        }
    }
}
