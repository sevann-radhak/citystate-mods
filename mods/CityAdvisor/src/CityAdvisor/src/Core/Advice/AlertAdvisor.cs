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
            Add(cards, Growth(city, counts));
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
                PlaceKinds = spots.Select(s => s.Alert == GameAlert.DeadEnd ? PlaceKind.Street : s.Kind).ToList(),
                PlaceLevels = spots.Select(s => GameAlerts.SeverityOf(s.Alert)).ToList(),
            };
        }

        private static IEnumerable<AlertLot> LotsOf(CitySnapshot city, params GameAlert[] alerts)
        {
            HashSet<int> lots = new((city.State.AlertSpots ?? Array.Empty<AlertSpot>()).Where(s => alerts.Contains(s.Alert) && s.LotIndex >= 0).Select(s => s.LotIndex));
            return (city.State.AlertLots ?? Array.Empty<AlertLot>()).Where(l => lots.Contains(l.LotIndex));
        }

        // ---------- Unemployment ----------

        /// <summary>Below this many residents the game softens the unemployment it shows (Economy.UpdateUnemploymentRate).</summary>
        private const int SmallCity = 8000;

        /// <summary>Below this many residents the city always grows a little: no growth card (1.3.0, C5).</summary>
        private const int MinGrowthPopulation = 2000;

        /// <summary>The shown unemployment, in percent, from which the growth slows: a watch card (1.3.0, C5).</summary>
        private const float GrowthWatchRate = 8f;

        /// <summary>The shown unemployment, in percent, from which no new residents come: a warning card (1.3.0, C5).</summary>
        private const float GrowthStopRate = 12f;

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
            JobsFix fix = JobsFixOf(city, jobs, jobless, free);
            return WithZone(city, fix, Base("alert|jobs", AlertKeys.JobsTitle, count, Impact.Social, counts, city, GameAlert.Unemployed, GameAlert.UnemployedWarning) with
            {
                CauseKey = AlertKeys.JobsCause,
                ConsequenceKey = TextKeys.ConsequenceAlertJobs,
                FixKey = fix.Key,
                NoteKey = SmallCityNote(city, jobs) ? AlertKeys.JobsNoteSmall : null,
                Args = JobsArgs(count, jobs, jobless, free, fix),
            });
        }

        /// <summary>
        /// The card of the game's growth (1.3.0, C5) when the game shows no unemployment alert: from 8 % of the shown unemployment
        /// (watch), from 12 % (warning). Below 2 000 residents the city always grows: no card. The first argument is the shown rate.
        /// </summary>
        private static Advice Growth(CitySnapshot city, IReadOnlyList<int> counts)
        {
            JobsSnapshot jobs = city.State.Jobs;
            if (jobs == null || !jobs.ShownRateKnown || Count(counts, GameAlert.Unemployed, GameAlert.UnemployedWarning) > 0
                || (city.State.Population ?? 0) < MinGrowthPopulation || jobs.ShownRate < GrowthWatchRate)
            {
                return null;
            }

            bool stop = jobs.ShownRate >= GrowthStopRate;
            JobsFix fix = JobsFixOf(city, jobs, jobs.Jobless, jobs.FreeBusinessJobs);
            return WithZone(city, fix, new Advice
            {
                Id = "jobs|growth",
                Domain = AdviceDomain.Services,
                Severity = stop ? Severity.Warning : Severity.Watch,
                TitleKey = stop ? AlertKeys.JobsStopTitle : AlertKeys.JobsGrowthTitle,
                CauseKey = AlertKeys.JobsCause,
                ConsequenceKey = TextKeys.ConsequenceAlertJobs,
                FixKey = fix.Key == AlertKeys.JobsFixZone ? AlertKeys.JobsGrowthFixZone : fix.Key == AlertKeys.JobsFixRoute ? AlertKeys.JobsGrowthFixRoute : fix.Key,
                NoteKey = SmallCityNote(city, jobs) ? AlertKeys.JobsNoteSmall : null,
                AnyCategory = true,
                Impact = Impact.Social,
                // 1.3.2: the title and the cause show the same rate, the one the game shows ("10%" and "11%" on one card read as an error).
                Args = JobsArgs((int)Math.Floor(jobs.ShownRate), jobs, jobs.Jobless, jobs.FreeBusinessJobs, fix, (int)Math.Floor(jobs.ShownRate)),
            });
        }

        /// <summary>1.6.0 §4.3: a card that asks for a zone also says which empty lots exist and where the land fits ("Ver dónde").</summary>
        private static Advice WithZone(CitySnapshot city, JobsFix fix, Advice card)
        {
            return fix.Key == AlertKeys.JobsFixZone && city.Zone != null ? city.Zone.ApplyTo(card) : card;
        }

        /// <summary>
        /// The arguments of the unemployment cards. {0} first (count, or the shown rate), {1} the real rate, {2} jobless, {3} free jobs,
        /// {4} the jobs needed, {5} to {8} the fix, {9} the free jobs per 100 jobless, {10} the shown rate and {11} the real rate
        /// (the note of a small city).
        /// </summary>
        private static object[] JobsArgs(int first, JobsSnapshot jobs, int jobless, int free, JobsFix fix, int? causeRate = null)
        {
            int per100 = jobless > 0 ? Rounding.Whole(100f * free / jobless) : 0;
            return new object[]
            {
                first, causeRate ?? Rounding.Whole(jobs?.Rate ?? 0f), jobless, free, AlertMath.JobsNeeded(jobless, free), fix.ZoneOrTax,
                Rounding.Whole(fix.TaxRate), fix.PerPoint, new MoneyArg((float)fix.TaxPerPoint), per100,
                Rounding.Whole(jobs?.ShownRate ?? 0f), Rounding.Whole(jobs?.Rate ?? 0f),
            };
        }

        /// <summary>The game softens the shown unemployment below 8 000 residents: the note says so when the two numbers differ by 2 points or more.</summary>
        private static bool SmallCityNote(CitySnapshot city, JobsSnapshot jobs)
        {
            return jobs != null && city.State.Population is int population && population < SmallCity
                && Math.Abs(jobs.ShownRate - jobs.Rate) >= 2f;
        }

        /// <summary>The fix of the unemployment cards: zone the sectors that ask for land, else lower the dearest tax, else check the routes.</summary>
        private sealed record JobsFix(string Key, object ZoneOrTax, float TaxRate, int PerPoint, double TaxPerPoint);

        private static JobsFix JobsFixOf(CitySnapshot city, JobsSnapshot jobs, int jobless, int free)
        {
            string fix = AlertKeys.JobsFixRoute;
            object sectors = string.Empty;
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
                    fix = FinanceMath.InvestmentMatches(dearest.GameInvestment, dearest.RateWithLand ?? dearest.TaxRate) == false ? AlertKeys.JobsFixTaxOnly : AlertKeys.JobsFixTax;
                    taxSector = new TextRef(AlertKeys.Sector(dearest.Sector));
                    taxRate = dearest.TaxRate;
                    perPoint = Rounding.Whole(AlertMath.JobsPerTaxPoint(dearest.Sector, dearest.RateWithLand ?? dearest.TaxRate, jobs.LC, jobs.MC, jobs.UC, dearest.GameInvestment));
                    // What one point less costs in taxes each month.
                    taxPerPoint = FinanceMath.TaxPerPoint(city.State.Overview?.Finance, ClassOfSector(dearest.Sector));
                }
            }

            object zoneOrTax = fix == AlertKeys.JobsFixZone ? sectors : taxSector;
            return new JobsFix(fix, zoneOrTax, taxRate, perPoint, taxPerPoint);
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

        /// <summary>1.4.0 R9: a building younger than this (months) is still hiring (LotUtils: the game waits 3 months to develop a lot).</summary>
        public const int NewBuildingMonths = 3;

        private static Advice Workers(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.NoWorkforce, GameAlert.NoWorkforceWarning);
            if (count <= 0)
            {
                return null;
            }

            List<AlertLot> lots = LotsOf(city, GameAlert.NoWorkforce, GameAlert.NoWorkforceWarning).ToList();
            int missing = lots.Sum(l => Math.Max(0, l.Jobs - l.Workers));
            int jobless = city.State.Jobs?.Jobless ?? 0;
            Advice advice = Base("alert|workers", AlertKeys.WorkersTitle, count, Impact.Economy, counts, city, GameAlert.NoWorkforce, GameAlert.NoWorkforceWarning);

            // 1.3.2 F5: nothing is missing (the game's alert is late): wait, Watch level, no note. Only when the lots were read.
            if (lots.Count > 0 && missing == 0)
            {
                return advice with
                {
                    Severity = Severity.Watch,
                    CauseKey = AlertKeys.WorkersCauseHired,
                    FixKey = AlertKeys.WorkersFixWait,
                    NoteKey = null,
                    ConsequenceKey = TextKeys.ConsequenceAlertWorkers,
                    Args = new object[] { count, missing, city.State.Jobs?.ResidentialDemand ?? 0, jobless },
                };
            }

            // 1.4.0 R9: every marked building is new: it still hires (the game develops a lot only from 3 months too). Watch, wait.
            if (missing > 0 && lots.Count > 0 && lots.All(l => l.AgeMonths is int age && age >= 0 && age < NewBuildingMonths))
            {
                return advice with
                {
                    Severity = Severity.Watch,
                    CauseKey = AlertKeys.WorkersCause,
                    FixKey = AlertKeys.WorkersFixNew,
                    NoteKey = null,
                    ConsequenceKey = TextKeys.ConsequenceAlertWorkers,
                    Args = new object[] { count, missing, city.State.Jobs?.ResidentialDemand ?? 0, jobless },
                };
            }

            // 1.3.2 F5: the jobless cover the missing jobs: the fix is the route, not more homes. The text gives the number.
            if (missing > 0 && jobless >= missing)
            {
                return advice with
                {
                    CauseKey = AlertKeys.WorkersCause,
                    FixKey = AlertKeys.WorkersFixRoute,
                    NoteKey = null,
                    ConsequenceKey = TextKeys.ConsequenceAlertWorkers,
                    Args = new object[] { count, missing, city.State.Jobs?.ResidentialDemand ?? 0, jobless },
                };
            }

            return advice with
            {
                CauseKey = AlertKeys.WorkersCause,
                FixKey = AlertKeys.WorkersFix,
                NoteKey = jobless > 0 ? AlertKeys.WorkersJobless : null,
                ConsequenceKey = TextKeys.ConsequenceAlertWorkers,
                Args = new object[] { count, missing, city.State.Jobs?.ResidentialDemand ?? 0, jobless },
            };
        }

        // ---------- Land value ----------

        private static Advice Land(CitySnapshot city, IReadOnlyList<int> counts)
        {
            int count = Count(counts, GameAlert.LandValue);
            if (count <= 0 || city.Report.Overview?.Settling == true)   // Just after a load the land value is not real yet
            {
                return null;
            }

            AlertLot worst = LotsOf(city, GameAlert.LandValue).OrderByDescending(l => l.Needed - l.LandValue).FirstOrDefault();
            LandPart part = worst == null ? LandPart.Security : AlertMath.WeakestPart(worst.Security, worst.Air, worst.Road);
            float value = part == LandPart.Security ? worst?.Security ?? 0f : part == LandPart.Air ? worst?.Air ?? 0f : worst?.Road ?? 0f;
            string partKey = part == LandPart.Security ? AlertKeys.PartSecurity : part == LandPart.Air ? AlertKeys.PartAir : AlertKeys.PartRoad;
            string fix = part == LandPart.Security ? AlertKeys.LandFixSecurity : part == LandPart.Air ? AlertKeys.LandFixAir : AlertKeys.LandFixRoad;
            // 1.7.2: another mod that lowers the land value (UpdateRealtimeStats) is named in a note. No name known: no note.
            IReadOnlyList<string> otherMods = CityAdvisor.src.Core.Robustness.PatchReport.NamesOn(city.State?.Contract?.Patches,
                "LotUtils.UpdateRealtimeStats");
            var args = new List<object> { count, Rounding.Whole(worst?.LandValue ?? 0f), Rounding.Whole(worst?.Needed ?? 0f), new TextRef(partKey), Rounding.Whole(value) };
            if (otherMods.Count > 0)
            {
                args.Add(string.Join(", ", otherMods));   // {5}
            }
            return Base("alert|land", AlertKeys.LandTitle, count, Impact.Economy, counts, city, GameAlert.LandValue) with
            {
                CauseKey = AlertKeys.LandCause,
                FixKey = fix,
                ConsequenceKey = AlertKeys.LandNote,
                NoteKey = otherMods.Count > 0 ? AlertKeys.LandOtherMod : null,
                Args = args.ToArray(),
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
            // 2.7.0 H: the lots where a parking can be drawn. Their advice names the game's two buttons, read from the game.
            bool draw = lots.Any(l => l.CanDraw);
            return Base("alert|parking", AlertKeys.ParkingTitle, count, Impact.Comfort, counts, city, GameAlert.Parking) with
            {
                CauseKey = AlertKeys.ParkingCause,
                ConsequenceKey = TextKeys.ConsequenceAlertParking,
                FixKey = draw ? AlertKeys.ParkingFixDraw : AlertKeys.ParkingFix,
                Args = new object[]
                {
                    count, lots.Count > 0 ? Rounding.Whole(lots.Min(l => l.Parking)) : 0, lots.Count > 0 ? Rounding.Whole(lots.Average(l => l.CarShare)) : 0,
                    new GameTextRef("lotedit"), new GameTextRef("draisle"), new GameTextRef("drspace"),
                },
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
                ConsequenceKey = TextKeys.ConsequenceAlertAccess,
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
                ConsequenceKey = TextKeys.ConsequenceAlertFlood,
                FixKey = AlertKeys.FloodFix,
                Args = new object[] { count },
            };
        }
    }
}
