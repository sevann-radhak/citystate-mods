using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// One card for each topic of the game's alerts that has no category card: unemployment, businesses without workers, low land
    /// value, parking, access and flood. The level is the worst alert of the topic (<see cref="GameAlerts.SeverityOf"/>); the numbers
    /// come from the game's own rules (<see cref="AlertMath"/>). The homes of the alert are marked on the map.
    /// </summary>
    public sealed class AlertAdvisor : IAdvisor
    {
        /// <summary>Most places a card marks on the map.</summary>
        public const int MaxPlaces = 200;

        public IReadOnlyList<Advice> Evaluate(CitySnapshot city)
        {
            List<Advice> cards = new();
            IReadOnlyList<int> counts = city?.State?.GameAlerts ?? Array.Empty<int>();
            if (counts.Count == 0 || (city.State.Contract != null && !city.State.Contract.Alerts))
            {
                return cards;
            }

            Add(cards, Jobs(city, counts));
            Add(cards, Workers(city, counts));
            Add(cards, Land(city, counts));
            Add(cards, Parking(city, counts));
            Add(cards, Access(city, counts));
            Add(cards, Flood(city, counts));
            return cards;
        }

        private static void Add(List<Advice> cards, Advice card)
        {
            if (card != null)
            {
                cards.Add(card);
            }
        }

        private static int Count(IReadOnlyList<int> counts, params GameAlert[] alerts) => alerts.Sum(a => GameAlerts.Count(counts, a));

        private static Severity Worst(IReadOnlyList<int> counts, params GameAlert[] alerts)
        {
            return alerts.Where(a => GameAlerts.Count(counts, a) > 0).Select(GameAlerts.SeverityOf).DefaultIfEmpty(Severity.Warning).Max();
        }

        private static Advice Base(string id, string title, int count, Impact impact, IReadOnlyList<int> counts, CitySnapshot city, params GameAlert[] alerts)
        {
            List<AlertSpot> spots = (city.State.AlertSpots ?? Array.Empty<AlertSpot>()).Where(s => alerts.Contains(s.Alert)).Take(MaxPlaces).ToList();
            MapTarget target = null;
            if (spots.Count > 0)
            {
                float x = spots.Average(s => s.X);
                float z = spots.Average(s => s.Z);
                AlertSpot nearest = spots.OrderBy(s => ((s.X - x) * (s.X - x)) + ((s.Z - z) * (s.Z - z))).First();
                target = new MapTarget(nearest.X, nearest.Y, nearest.Z);
            }

            return new Advice
            {
                Id = id,
                Domain = AdviceDomain.Services,
                Severity = Worst(counts, alerts),
                TitleKey = HealthKeys.Counted(title, count),
                AnyCategory = true,
                Impact = impact,
                Homes = count,
                Target = target,
                Places = spots.Select(s => new MapTarget(s.X, s.Y, s.Z)).ToList(),
                PlaceLevels = spots.Select(s => GameAlerts.SeverityOf(s.Alert)).ToList(),
            };
        }

        private static IEnumerable<AlertLot> LotsOf(CitySnapshot city, params GameAlert[] alerts)
        {
            HashSet<int> lots = new((city.State.AlertSpots ?? Array.Empty<AlertSpot>()).Where(s => alerts.Contains(s.Alert) && s.LotIndex >= 0).Select(s => s.LotIndex));
            return (city.State.AlertLots ?? Array.Empty<AlertLot>()).Where(l => lots.Contains(l.LotIndex));
        }

        // ---------- Unemployment ----------

        private static Advice Jobs(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.Unemployed, GameAlert.UnemployedWarning);
            if (count <= 0)
            {
                return null;
            }

            JobsSnapshot jobs = city.State.Jobs;
            int jobless = jobs?.Jobless ?? 0;
            int free = jobs?.FreeBusinessJobs ?? 0;
            int needed = AlertMath.JobsNeeded(jobless, free);
            object sectors = string.Empty;
            string fix = AlertKeys.JobsFixRoute;
            object taxSector = string.Empty;
            float taxRate = 0f;
            double taxPerPoint = 0.0;
            int perPoint = 0;
            if (jobs != null && jobs.Sectors.Count > 0 && free < jobless)
            {
                List<SectorJobs> asking = jobs.Sectors.Where(s => s.Demand > 0f).OrderByDescending(s => s.Demand).ToList();
                if (asking.Sum(s => s.Demand) >= 10f)
                {
                    fix = AlertKeys.JobsFixZone;
                    sectors = asking.Select(s => new TextRef(AlertKeys.JobsSector, new TextRef(AlertKeys.Sector(s.Sector)), Rounding.Whole(s.Demand))).ToList();
                }
                else
                {
                    SectorJobs dearest = jobs.Sectors.OrderByDescending(s => s.TaxRate).First();
                    fix = AlertKeys.JobsFixTax;
                    taxSector = new TextRef(AlertKeys.Sector(dearest.Sector));
                    taxRate = dearest.TaxRate;
                    perPoint = Rounding.Whole(AlertMath.JobsPerTaxPoint(dearest.Sector, dearest.TaxRate, jobs.LC, jobs.MC, jobs.UC));
                    // What one point less costs in taxes each month.
                    taxPerPoint = FinanceMath.TaxPerPoint(city.State.Overview?.Finance, ClassOfSector(dearest.Sector));
                }
            }

            object zoneOrTax = fix == AlertKeys.JobsFixZone ? sectors : taxSector;
            return Base("alert|jobs", AlertKeys.JobsTitle, count, Impact.Social, counts, city, GameAlert.Unemployed, GameAlert.UnemployedWarning) with
            {
                CauseKey = AlertKeys.JobsCause,
                FixKey = fix,
                Args = new object[] { count, Rounding.Whole(jobs?.Rate ?? 0f), jobless, free, needed, zoneOrTax, Rounding.Whole(taxRate), perPoint, new MoneyArg((float)taxPerPoint) },
            };
        }

        /// <summary>The tax class of a business sector: 0 basic retail, 1 basic office, 2 basic industry, 3 to 5 the advanced ones.</summary>
        public static TaxClass ClassOfSector(int sector)
        {
            return sector switch
            {
                0 => TaxClass.BasicRetail,
                1 => TaxClass.BasicOffice,
                2 => TaxClass.BasicIndustry,
                3 => TaxClass.AdvancedRetail,
                4 => TaxClass.AdvancedOffice,
                _ => TaxClass.AdvancedIndustry,
            };
        }

        // ---------- Businesses without workers ----------

        private static Advice Workers(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.NoWorkforce, GameAlert.NoWorkforceWarning);
            if (count <= 0)
            {
                return null;
            }

            int missing = LotsOf(city, GameAlert.NoWorkforce, GameAlert.NoWorkforceWarning).Sum(l => Math.Max(0, l.Jobs - l.Workers));
            int jobless = city.State.Jobs?.Jobless ?? 0;
            return Base("alert|workers", AlertKeys.WorkersTitle, count, Impact.Economy, counts, city, GameAlert.NoWorkforce, GameAlert.NoWorkforceWarning) with
            {
                CauseKey = AlertKeys.WorkersCause,
                FixKey = AlertKeys.WorkersFix,
                NoteKey = jobless > 0 ? AlertKeys.WorkersJobless : null,
                Args = new object[] { count, missing, city.State.Jobs?.ResidentialDemand ?? 0, jobless },
            };
        }

        // ---------- Land value ----------

        private static Advice Land(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.LandValue);
            if (count <= 0)
            {
                return null;
            }

            AlertLot worst = LotsOf(city, GameAlert.LandValue).OrderByDescending(l => l.Needed - l.LandValue).FirstOrDefault();
            LandPart part = worst == null ? LandPart.Security : AlertMath.WeakestPart(worst.Security, worst.Air, worst.Road);
            float value = part == LandPart.Security ? worst?.Security ?? 0f : part == LandPart.Air ? worst?.Air ?? 0f : worst?.Road ?? 0f;
            string partKey = part == LandPart.Security ? AlertKeys.PartSecurity : part == LandPart.Air ? AlertKeys.PartAir : AlertKeys.PartRoad;
            string fix = part == LandPart.Security ? AlertKeys.LandFixSecurity : part == LandPart.Air ? AlertKeys.LandFixAir : AlertKeys.LandFixRoad;
            return Base("alert|land", AlertKeys.LandTitle, count, Impact.Economy, counts, city, GameAlert.LandValue) with
            {
                CauseKey = AlertKeys.LandCause,
                FixKey = fix,
                NoteKey = AlertKeys.LandNote,
                Args = new object[] { count, Rounding.Whole(worst?.LandValue ?? 0f), Rounding.Whole(worst?.Needed ?? 0f), new TextRef(partKey), Rounding.Whole(value) },
            };
        }

        // ---------- Parking ----------

        private static Advice Parking(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.Parking);
            if (count <= 0)
            {
                return null;
            }

            List<AlertLot> lots = LotsOf(city, GameAlert.Parking).ToList();
            return Base("alert|parking", AlertKeys.ParkingTitle, count, Impact.Comfort, counts, city, GameAlert.Parking) with
            {
                CauseKey = AlertKeys.ParkingCause,
                FixKey = AlertKeys.ParkingFix,
                Args = new object[] { count, lots.Count > 0 ? Rounding.Whole(lots.Min(l => l.Parking)) : 0, lots.Count > 0 ? Rounding.Whole(lots.Average(l => l.CarShare)) : 0 },
            };
        }

        // ---------- Access and route ----------

        private static Advice Access(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int noAccess = Count(counts, GameAlert.NoRoadAccess);
            int noRoute = Count(counts, GameAlert.NoRoute);
            int count = noAccess + noRoute + Count(counts, GameAlert.DeadEnd);
            if (count <= 0)
            {
                return null;
            }

            return Base("alert|access", AlertKeys.AccessTitle, count, Impact.Social, counts, city, GameAlert.NoRoadAccess, GameAlert.NoRoute, GameAlert.DeadEnd) with
            {
                CauseKey = AlertKeys.AccessCause,
                FixKey = AlertKeys.AccessFix,
                Args = new object[] { count, noAccess, noRoute },
            };
        }

        // ---------- Flood ----------

        private static Advice Flood(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.Flood);
            if (count <= 0)
            {
                return null;
            }

            return Base("alert|flood", AlertKeys.FloodTitle, count, Impact.Social, counts, city, GameAlert.Flood) with
            {
                CauseKey = AlertKeys.FloodCause,
                FixKey = AlertKeys.FloodFix,
                Args = new object[] { count },
            };
        }
    }
}
