using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// A synthetic city for the equality and performance tests: a square grid of lots 40 m apart, 6 services with k buildings each
    /// (one in three full), the east quarter without coverage, one lot in five with an unsafe crime input. Deterministic.
    /// </summary>
    internal sealed class SyntheticCity
    {
        private static readonly CoverageService[] Services =
        {
            CoverageService.Elementary, CoverageService.HighSchool, CoverageService.University,
            CoverageService.Hospital, CoverageService.Police, CoverageService.Fire,
        };

        public List<BuildingSnapshot> Buildings { get; private set; }
        public List<LotNeedSnapshot> Needs { get; private set; }
        public CityState City { get; private set; }
        public Dictionary<CoverageService, ServiceNumbers> Numbers { get; private set; }
        public int Lots { get; private set; }

        private static Category CategoryOf(CoverageService s)
        {
            return s <= CoverageService.University ? Category.Education : s == CoverageService.Hospital ? Category.Health : Category.Security;
        }

        public static int PerService(int lots) => Math.Max(12, lots / 170);

        /// <summary>Demand of one lot for each service that makes the buildings about 70 % used overall (the default is the benchmark value 5).</summary>
        public static float CalibratedDemand(int lots) => 0.7f * PerService(lots) * 100f / lots;

        public static SyntheticCity Build(int lots, float demand = 5f)
        {
            int perService = PerService(lots);
            int side = (int)Math.Sqrt(lots);
            var rnd = new Random(1);
            var buildings = new List<BuildingSnapshot>();
            int idx = 0;
            foreach (CoverageService s in Services)
            {
                for (int k = 0; k < perService; k++)
                {
                    float x = (float)rnd.NextDouble() * side * 20f;
                    float z = (float)rnd.NextDouble() * side * 40f;
                    bool full = k % 3 == 0;
                    buildings.Add(new BuildingSnapshot
                    {
                        LotIndex = 100000 + idx++,
                        Category = CategoryOf(s),
                        Service = s,
                        Kind = ServiceKinds.KindOf(s),
                        TypeName = s.ToString(),
                        IsBuilt = true,
                        IsOpen = true,
                        Users = s == CoverageService.HighSchool ? 112f : full ? 130f : 60f,
                        Capacity = 100f,
                        ExpectedCapacity = 100f,
                        Workers = 10f,
                        Jobs = 10f,
                        FundingPercent = 100f,
                        Floors = 3,
                        MaxFloors = 3,
                        GameCanExpand = false,
                        BlockCapacity = 100f,
                        X = x,
                        Z = z,
                    });
                }
            }

            // Nearest building of each service per lot, from a grid of the buildings (no O(lots x buildings) scan).
            var needs = new List<LotNeedSnapshot>(lots);
            var crime = new List<CrimeInput>();
            var homes = new List<HomeHealthInput>();
            var perServiceList = Services.Select(s => buildings.Where(b => b.Service == s).ToArray()).ToArray();
            for (int i = 0; i < lots; i++)
            {
                float x = (i % side) * 40f;
                float z = (i / side) * 40f;
                bool east = x > side * 30f;
                var list = new List<ServiceNeed>(Services.Length);
                for (int si = 0; si < Services.Length; si++)
                {
                    BuildingSnapshot own = null;
                    float bestD = float.MaxValue;
                    foreach (BuildingSnapshot b in perServiceList[si])
                    {
                        float d = ((b.X - x) * (b.X - x)) + ((b.Z - z) * (b.Z - z));
                        if (d < bestD)
                        {
                            bestD = d;
                            own = b;
                        }
                    }
                    list.Add(new ServiceNeed(Services[si], demand, east ? -1 : own.LotIndex, east ? -1f : (float)Math.Sqrt(bestD)));
                }
                needs.Add(new LotNeedSnapshot(i, i % 4 != 0, x, 0f, z, list));
                if (i % 5 == 0)
                {
                    crime.Add(new CrimeInput
                    {
                        LotIndex = i, X = x, Z = z, Radius = 32f, Occupants = 200, IsHome = true, Resilience = 0.3f, Estate = 1,
                        Education = 5f, EducationTarget = 60f, PoliceLot = -1, Security = 10f,
                        Elementary = new SchoolLink(-1, 0, 0, 0), HighSchool = new SchoolLink(-1, 0, 0, 0), University = new SchoolLink(-1, 0, 0, 0),
                    });
                }
                if (i % 40 == 0)
                {
                    homes.Add(new HomeHealthInput
                    {
                        LotIndex = i, Residents = 20, X = x, Z = z, HealthTarget = 8f + (i % 7), HasHospital = i % 3 != 0,
                        HospitalQuality = 30f, CommuteHospital = 40f, ParksNature = 20f, AirQuality = 50f, Quietness = 50f,
                    });
                }
            }

            var spots = new List<AlertSpot>();
            var alertLots = new List<AlertLot>();
            for (int i = 0; i < Math.Min(lots, 400); i += 4)
            {
                GameAlert a = (i / 4) % 3 == 0 ? GameAlert.LandValue : (i / 4) % 3 == 1 ? GameAlert.Parking : GameAlert.Unemployed;
                spots.Add(new AlertSpot(a, i, (i % side) * 40f, 0f, (i / side) * 40f));
                alertLots.Add(new AlertLot { LotIndex = i, LandValue = 10f, Needed = 30f, Security = 5f, Air = 40f, Road = 20f, Parking = 3f, CarShare = 70f, Jobs = 10, Workers = 4 });
            }

            var alerts = new int[Enum.GetValues(typeof(GameAlert)).Length];
            alerts[(int)GameAlert.LandValue] = 3;
            alerts[(int)GameAlert.Parking] = 2;
            alerts[(int)GameAlert.Unemployed] = 5;
            alerts[(int)GameAlert.Education] = 4;
            alerts[(int)GameAlert.Health] = 2;
            alerts[(int)GameAlert.Flood] = 1;

            var finance = new FinanceSnapshot { Balance = 5000, MonthlyCashFlow = -300, TaxRevenue = 2000, ServiceCosts = 2300, DebtTotal = 100, DebtLimit = 100000, AutoLoan = true, AutoLoanRoom = 50000, AutoLoanStep = 1000 };
            var city = new CityState
            {
                Population = lots * 20,
                Crime = crime,
                CrimeClasses = new CrimeClasses(new Dictionary<int, float> { [1] = 0.3f, [2] = 0.5f }, 1, 2),
                Homes = homes,
                GameAlerts = alerts,
                AlertSpots = spots,
                AlertLots = alertLots,
                ResidentialLots = lots * 3 / 4,
                MonthlyCashFlow = -300f,
                Jobs = new JobsSnapshot { Workforce = 1000, Jobless = 120, Rate = 12f, FreeBusinessJobs = 30, ResidentialDemand = 5 },
                Overview = new CityOverview { Finance = finance },
            };
            var num = new ServiceNumbers { CapacityPerWorker = 10f, WorkersPerBlock = 10f, CostPerWorker = 100f, CostPerLot = 500f, FundingPercent = 100f, WageIndex = 1f, MaxBlocks = 6 };
            return new SyntheticCity
            {
                Lots = lots,
                Buildings = buildings,
                Needs = needs,
                City = city,
                Numbers = Services.ToDictionary(s => s, s => num),
            };
        }
    }
}
