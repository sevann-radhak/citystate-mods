using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>What lowers the health of a home, in the order of the game formula.</summary>
    public enum HealthCause
    {
        NoHospital,
        WeakHospital,
        LongTrip,
        LowNature,
        Pollution,
    }

    /// <summary>The health values of one home with residents, copied from the game (no game types).</summary>
    public sealed record HomeHealthInput
    {
        public int LotIndex { get; init; }
        public int Residents { get; init; }
        public float X { get; init; }
        public float Y { get; init; }
        public float Z { get; init; }

        /// <summary>The game's realtime.healthTarget (0 to 100): the value the alert compares.</summary>
        public float HealthTarget { get; init; }

        /// <summary>False when serviceSubTo[Hospital] is -1: the hospital term is 0.</summary>
        public bool HasHospital { get; init; }

        /// <summary>realtime.serviceQuality of the hospital of the home (0 to 100).</summary>
        public float HospitalQuality { get; init; }

        /// <summary>realtime.commuteHospital of the home (0 to 100, higher is a shorter trip).</summary>
        public float CommuteHospital { get; init; }

        public float ParksNature { get; init; }
        public float AirQuality { get; init; }
        public float Quietness { get; init; }
    }

    /// <summary>The points each cause takes away from a home's health (0 or more).</summary>
    public readonly struct HealthLosses
    {
        public HealthLosses(float noHospital, float weakHospital, float longTrip, float lowNature, float pollution)
        {
            NoHospital = noHospital;
            WeakHospital = weakHospital;
            LongTrip = longTrip;
            LowNature = lowNature;
            Pollution = pollution;
        }

        public float NoHospital { get; }
        public float WeakHospital { get; }
        public float LongTrip { get; }
        public float LowNature { get; }
        public float Pollution { get; }

        public float Of(HealthCause cause)
        {
            return cause switch
            {
                HealthCause.NoHospital => NoHospital,
                HealthCause.WeakHospital => WeakHospital,
                HealthCause.LongTrip => LongTrip,
                HealthCause.LowNature => LowNature,
                _ => Pollution,
            };
        }

        /// <summary>The cause that takes the most points away.</summary>
        public HealthCause Main
        {
            get
            {
                HealthLosses self = this;
                return ((HealthCause[])Enum.GetValues(typeof(HealthCause))).OrderByDescending(c => self.Of(c)).First();
            }
        }
    }

    /// <summary>One home at risk and its level.</summary>
    public sealed record HomeAtRisk(HomeHealthInput Home, Severity Level, HealthLosses Losses);

    /// <summary>A cause and the mean points it takes from the homes of the worst level.</summary>
    public sealed record CausePoints(HealthCause Cause, int Points);

    /// <summary>The result of <see cref="HomeHealth.Evaluate"/>.</summary>
    public sealed class HealthOutlook
    {
        public static HealthOutlook Empty { get; } = new();

        /// <summary>The game's limit now. Null below 15 000 residents (no alert).</summary>
        public float? Limit { get; init; }

        /// <summary>The homes at risk, worst first.</summary>
        public IReadOnlyList<HomeAtRisk> Homes
        {
            get => homes;
            init
            {
                // The level and the worst homes are worked out here, once: reading them later from two threads would race.
                homes = value ?? Array.Empty<HomeAtRisk>();
                Severity top = Severity.Ok;
                for (int i = 0; i < homes.Count; i++)
                {
                    if (homes[i].Level > top)
                    {
                        top = homes[i].Level;
                    }
                }

                List<HomeAtRisk> worstHomes = new();
                if (homes.Count > 0)
                {
                    for (int i = 0; i < homes.Count; i++)
                    {
                        if (homes[i].Level == top)
                        {
                            worstHomes.Add(homes[i]);
                        }
                    }
                }
                Level = homes.Count == 0 ? Severity.Ok : top;
                Worst = worstHomes;
            }
        }

        private readonly IReadOnlyList<HomeAtRisk> homes = Array.Empty<HomeAtRisk>();

        /// <summary>The worst level of the homes. Ok when none is at risk.</summary>
        public Severity Level { get; private set; } = Severity.Ok;

        /// <summary>The homes of the worst level.</summary>
        public IReadOnlyList<HomeAtRisk> Worst { get; private set; } = Array.Empty<HomeAtRisk>();

        /// <summary>The causes of the worst homes, most points first, without the causes that take nothing.</summary>
        public IReadOnlyList<CausePoints> Causes { get; init; } = Array.Empty<CausePoints>();

        /// <summary>Homes that get the alert at <see cref="HomeHealth.FullPopulation"/> residents (limit 50). Null from that size.</summary>
        public int? AtFullPopulation { get; init; }
    }

    /// <summary>
    /// The game's "poor healthcare" alert is per home, not per hospital (MainInterface.FindLotAlert): a built home
    /// gets it when World.population is 15 000 or more and realtime.healthTarget is below
    /// Mathf.Lerp(5, 50, Mathf.InverseLerp(15000, 30000, population)).
    /// healthTarget (LotUtils.UpdateResidentialServiceStats) =
    /// clamp(hospital + (parksNature - 50) * 0.2 - pollution * 50, 0, 100), with
    /// hospital = quality * 0.8 + commuteHospital * 0.2 (0 without hospital) and
    /// pollution = max(0, 90 - (airQuality + quietness) / 2) / 90.
    /// Levels (SPEC v8.3): critical below the limit (the game's alert), warning less than 5 points above it,
    /// watch below the limit the city will have with 3 000 more residents.
    /// </summary>
    public static class HomeHealth
    {
        public const int StartPopulation = 15000;
        public const int FullPopulation = 30000;
        public const float MinLimit = 5f;
        public const float MaxLimit = 50f;
        public const float NearMargin = 5f;
        public const int GrowthResidents = 3000;

        /// <summary>The game's limit at a population. Null below 15 000 residents.</summary>
        public static float? Limit(int population)
        {
            if (population < StartPopulation)
            {
                return null;
            }

            float t = Math.Min(1f, (population - StartPopulation) / (float)(FullPopulation - StartPopulation));
            return MinLimit + ((MaxLimit - MinLimit) * t);
        }

        /// <summary>healthTarget from its parts, as the game computes it.</summary>
        public static float Target(HomeHealthInput h)
        {
            float hospital = h.HasHospital ? (h.HospitalQuality * 0.8f) + (h.CommuteHospital * 0.2f) : 0f;
            float pollution = Math.Max(0f, 90f - ((h.AirQuality + h.Quietness) / 2f)) / 90f;
            return Math.Max(0f, Math.Min(100f, hospital + ((h.ParksNature - 50f) * 0.2f) - (pollution * 50f)));
        }

        /// <summary>The points each cause takes away from a perfect home (hospital 100 %, trip 100, nature 50+, clean air).</summary>
        public static HealthLosses Losses(HomeHealthInput h)
        {
            float pollution = Math.Max(0f, 90f - ((h.AirQuality + h.Quietness) / 2f)) / 90f * 50f;
            float nature = Math.Max(0f, 50f - h.ParksNature) * 0.2f;
            return h.HasHospital
                ? new HealthLosses(0f, Math.Max(0f, 100f - h.HospitalQuality) * 0.8f, Math.Max(0f, 100f - h.CommuteHospital) * 0.2f, nature, pollution)
                : new HealthLosses(100f, 0f, 0f, nature, pollution);
        }

        /// <summary>The level of one home. Ok when it is safe now and with 3 000 more residents.</summary>
        public static Severity LevelOf(float healthTarget, int population)
        {
            float? now = Limit(population);
            if (now.HasValue && healthTarget < now.Value)
            {
                return Severity.Critical;
            }
            if (now.HasValue && healthTarget < now.Value + NearMargin)
            {
                return Severity.Warning;
            }
            float? later = Limit(population + GrowthResidents);
            return later.HasValue && healthTarget < later.Value ? Severity.Watch : Severity.Ok;
        }

        public static HealthOutlook Evaluate(IEnumerable<HomeHealthInput> homes, int? population)
        {
            if (homes == null || !population.HasValue)
            {
                return HealthOutlook.Empty;
            }

            List<HomeHealthInput> all = homes.Where(h => h.Residents > 0).ToList();
            List<HomeAtRisk> atRisk = all
                .Select(h => new HomeAtRisk(h, LevelOf(h.HealthTarget, population.Value), Losses(h)))
                .Where(h => h.Level != Severity.Ok)
                .OrderByDescending(h => h.Level)
                .ThenBy(h => h.Home.HealthTarget)
                .ToList();

            Severity worst = atRisk.Count == 0 ? Severity.Ok : atRisk[0].Level;
            List<HomeAtRisk> top = atRisk.Where(h => h.Level == worst).ToList();
            List<CausePoints> causes = top.Count == 0
                ? new List<CausePoints>()
                : ((HealthCause[])Enum.GetValues(typeof(HealthCause)))
                    .Select(c => new CausePoints(c, Rounding.Whole(top.Average(h => h.Losses.Of(c)))))
                    .Where(c => c.Points > 0)
                    .OrderByDescending(c => c.Points)
                    .ToList();

            return new HealthOutlook
            {
                Limit = Limit(population.Value),
                Homes = atRisk,
                Causes = causes,
                AtFullPopulation = population.Value < FullPopulation ? all.Count(h => h.HealthTarget < MaxLimit) : null,
            };
        }
    }
}
