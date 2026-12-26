using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using System.Collections.Generic;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// The only class that reads game objects (lots, budget, network loads).
    /// It copies them into plain snapshots, so the rest of the mod never touches game types.
    /// </summary>
    public sealed partial class GameReader
    {
        // Service types each kind of lot needs. Residential lots need six, businesses only police and fire.
        private static readonly ServiceType[] ResidentialNeeds =
        {
            ServiceType.Elementary,
            ServiceType.HighSchool,
            ServiceType.University,
            ServiceType.Hospital,
            ServiceType.Police,
            ServiceType.Fire,
        };

        private static readonly ServiceType[] BusinessNeeds = { ServiceType.Police, ServiceType.Fire };

        /// <summary>Residents now minus residents 30 days ago: the game writes populationByDay[30] each day. Null when it cannot be read.</summary>
        private static int? PopulationChange()
        {
            try
            {
                World w = World._;
                if (w == null || w.populationByDay == null)
                {
                    return null;
                }

                int day = w.day;
                return day >= 0 && day < w.populationByDay.Length
                    ? CityAdvisor.src.Core.Planning.CityStage.ChangeFrom(w.population, w.populationByDay[day])
                    : (int?)null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }


        /// <summary>Consumption and capacity of the three networks (PowerWaterWaste statics). Empty on a read error.</summary>
        private static Dictionary<Category, (float Consumption, float Capacity)> ReadNetworkUse()
        {
            Dictionary<Category, (float Consumption, float Capacity)> result = new();
            try
            {
                result[Category.Energy] = (PowerWaterWaste.power_Consumption, PowerWaterWaste.power_Capacity);
                result[Category.Water] = (PowerWaterWaste.water_Consumption, PowerWaterWaste.water_Capacity);
                result[Category.Waste] = (PowerWaterWaste.waste_Consumption, PowerWaterWaste.waste_Capacity);
            }
            catch (System.Exception)
            {
                result.Clear();
            }
            return result;
        }

        /// <summary>The message of the last alert read that failed (the list of alerts, the jobs or the lots of the alerts). Null when all went well.</summary>
        public string AlertReadError { get; private set; }

        /// <summary>The spots of the last read, for the diagnostics line.</summary>
        public int AlertSpotCount => alertSpots?.Count ?? 0;

        private IReadOnlyList<AlertSpot> alertSpots = new List<AlertSpot>();
        private static System.Reflection.FieldInfo alertsField;

        private const int MaxAlertSpots = 2000;
        private const float AlertLotRadius = 30f;
        private const float AlertCell = 64f;

        /// <summary>Set when the last crime read stopped on an error: the message, for one diagnostics line. Null otherwise.</summary>
        public string CrimeReadError { get; private set; }

        /// <summary>The error of the last read of the wealth values (CityState.WealthHomes is then null). Null when all went well.</summary>
        public string WealthReadError { get; private set; }

        /// <summary>1.6.0 §4.9.8: why "Ver dónde" was not read in the last scan. Null when it was.</summary>
        public string ZoneReadError { get; private set; }

        /// <summary>The error of the last read of the abandon counters (P3: they are then 0). Null when all went well.</summary>
        public string AbandonReadError { get; private set; }

        /// <summary>Largest gap, in points, between the mod's school quality (<see cref="CrimeMath.SchoolQuality"/>) and the game's, in the last crime read. -1 when no school was compared.</summary>
        public float SchoolQualityGap { get; private set; } = -1f;


        /// <summary>Lots of the crime read: the lots with low security and every lot within this distance of one of them.</summary>
        private const float CrimeNeighbourhood = 400f;

        private static (int, int) AlertKey(float x, float z) => ((int)System.Math.Floor(x / AlertCell), (int)System.Math.Floor(z / AlertCell));

        /// <summary>A built home or business with people: the lots that make crime.</summary>
        private static bool IsCrimeLot(LotUnit lu)
        {
            return lu != null && lu.data != null && lu.data.state == LotState.Built && lu.rci is RCI.R or RCI.C or RCI.I or RCI.O
                && lu.data.residents + lu.data.jobs > 0;
        }

        private static (int, int) CrimeCell(float x, float z)
        {
            return ((int)System.Math.Floor(x / CrimeNeighbourhood), (int)System.Math.Floor(z / CrimeNeighbourhood));
        }

        private static bool NearRisk(HashSet<(int, int)> riskCells, float x, float z)
        {
            (int cx, int cz) = CrimeCell(x, z);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (riskCells.Contains((cx + dx, cz + dz)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static int SubOf(int[] subs, ServiceType type)
        {
            int index = (int)type;
            return subs != null && index >= 0 && index < subs.Length ? subs[index] : -1;
        }

        /// <summary>The building of a service type at a lot index. Null when none, out of range, or of another type.</summary>
        private static LotUnit ServiceLotOf(LotUnit[] lots, int index, ServiceType type)
        {
            if (index < 0 || index >= lots.Length)
            {
                return null;
            }

            LotUnit building = lots[index];
            return building != null && building.data != null && building.serviceType == type ? building : null;
        }

        /// <summary>The private school that gives a home this service (game build of 2026-12-24). Null when it is not one.</summary>
        private static LotUnit PrivateSchoolOf(LotUnit[] lots, int index, ServiceType type)
        {
            if (index < 0 || index >= lots.Length)
            {
                return null;
            }

            LotUnit building = lots[index];
            return building != null && building.data != null
                && CityAdvisor.src.Core.Domain.ServiceRules.IsPrivateSchoolFor((int)building.serviceType, (int)type) ? building : null;
        }

        private static float UsageOf(LotUnit service)
        {
            if (service == null)
            {
                return 0f;
            }

            float capacity = (float)service.GetServiceCapacity();
            return capacity > 0f ? service.data.residents / capacity : 0f;
        }

        /// <summary>The funding of a lot's class (percent): the game's global funding of its estate. 100 when it cannot be read.</summary>
        private static float FundingOf(LotUnit lot)
        {
            try
            {
                return Budget._ != null ? Budget._.GetGlobalFunding((EstateType)lot.data.estate) : 100f;
            }
            catch (System.Exception)
            {
                return 100f;
            }
        }

        /// <summary>The game's base of a school's quality: 35 + 0.45 livability + 0.45 social mix, less the penalty of a big city that falls with the mix.</summary>
        private static float SchoolBase(LotUnit school, float population)
        {
            float mix = school.realtime.socioEconomic;
            float t = UnityEngine.Mathf.Clamp01(population / 250000f);
            float smooth = t * t * (3f - (2f * t));
            float lack = UnityEngine.Mathf.Max(0f, 75f - mix) / 75f;
            return 35f + (0.45f * school.realtime.livability) + (0.45f * mix) - (smooth * 50f * lack * lack);
        }

        private SchoolLink SchoolOf(LotUnit[] lots, int[] subs, ServiceType type, float commute, float population)
        {
            int index = SubOf(subs, type);
            LotUnit school = ServiceLotOf(lots, index, type);
            if (school == null)
            {
                // A private school teaches the home as a public one does, but the city has no budget or places to give it: base 0, no plan.
                LotUnit other = PrivateSchoolOf(lots, index, type);
                return other != null ? new SchoolLink(index, other.realtime.serviceQuality, UsageOf(other), commute) : new SchoolLink(-1, 0f, 0f, 0f);
            }

            float quality = school.realtime.serviceQuality;
            float utilization = school.GetServiceUtilization();
            float budget = school.data.budget;
            float funding = FundingOf(school);
            float baseScore = SchoolBase(school, population);
            float gap = UnityEngine.Mathf.Abs(CrimeMath.SchoolQuality(baseScore, utilization, budget, funding) - quality);
            if (gap > SchoolQualityGap)
            {
                SchoolQualityGap = gap;
            }
            return new SchoolLink(index, quality, UsageOf(school), commute, baseScore, utilization, budget, funding);
        }

        /// <summary>
        /// The nature sources of the game (LotManager.propAreaData): trees, flowers, decorations (4 m) and fences (6 m),
        /// with their weight (values.x). Empty when not loaded.
        /// </summary>
        public IReadOnlyList<NatureSource> ReadNatureSources()
        {
            List<NatureSource> result = new();
            List<BuildingData> props = LotManager.propAreaData;
            if (props == null)
            {
                return result;
            }

            foreach (BuildingData d in props)
            {
                if (d.values.x > 0f)
                {
                    result.Add(new NatureSource(d.position.x, d.position.y, d.position.z, d.values.x));
                }
            }
            return result;
        }

        /// <summary>
        /// Residents and jobs of the built lots within the game's walking reach of a point: the lots whose centre is at a
        /// Manhattan distance |dx| + |dz| of at most TrafficManager.busStopWalkingReach (as GetStopsInWalkingReach).
        /// Null on any error. Reads only; the hover card of a stop calls it once per new stop between two scans.
        /// </summary>
        public (int Residents, int Jobs, float Reach)? WalkingReach(float x, float z)
        {
            try
            {
                float reach = TrafficManager._ != null ? TrafficManager._.busStopWalkingReach : 400f;
                if (reach <= 0f)
                {
                    reach = 400f;
                }

                LotUnit[] lots = LotManager.lots;
                if (lots == null)
                {
                    return null;
                }

                int residents = 0, jobs = 0;
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (lu == null || lu.data == null || lu.data.state is not LotState.Built and not LotState.Upgrading)
                    {
                        continue;
                    }

                    if (System.Math.Abs(lu.data.center.x - x) + System.Math.Abs(lu.data.center.z - z) > reach)
                    {
                        continue;
                    }

                    if (lu.rci == RCI.R)
                    {
                        residents += lu.data.residents;
                    }
                    else
                    {
                        jobs += lu.data.jobs;
                    }
                }
                return (residents, jobs, reach);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>True for a bus depot (EstateType.TRA). The game never assigns it workers (World.cs).</summary>
        private static bool IsDepot(LotUnit lu)
        {
            return lu.estate == EstateType.TRA || lu.serviceType == ServiceType.Depot;
        }

        /// <summary>Buses of a depot: its households with an agent (Census.BusesInUse).</summary>
        private static int FleetOf(LotUnit lu)
        {
            LotHousehold[] households = lu.data.households;
            if (households == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < households.Length; i++)
            {
                if (households[i].allAgentsIndex >= 0)
                {
                    count++;
                }
            }
            return count;
        }


        /// <summary>The need of one lot for one public service type. Null when the lot has no demand for it, or a private school serves it.</summary>
        private static ServiceNeed NeedOf(LotUnit[] lots, LotUnit lu, ServiceType type)
        {
            float users = LotManager.GetServiceUsage(lu.data, type);
            CoverageService? service = ServiceTypes.CoverageOf(type);
            if (users <= 0f || !service.HasValue)
            {
                return null;
            }

            if (PrivateSchoolOf(lots, SubOf(lu.data.serviceSubTo, type), type) != null)
            {
                return null;   // Its pupils are not in the public schools, and it is not a home without a school
            }

            int assigned = AssignedLot(lots, lu, type);
            float distance = -1f;
            if (assigned >= 0)
            {
                float dx = lu.data.center.x - lots[assigned].data.center.x;
                float dz = lu.data.center.z - lots[assigned].data.center.z;
                distance = (float)System.Math.Sqrt((dx * dx) + (dz * dz));
            }
            return new ServiceNeed(service.Value, users, assigned, distance);
        }

        /// <summary>
        /// Lot index of the building that serves the lot for this type. -1 when there is none, the index is
        /// out of range, the lot is empty, or the lot is not a building of this type.
        /// </summary>
        private static int AssignedLot(LotUnit[] lots, LotUnit lu, ServiceType type)
        {
            int[] subscriptions = lu.data.serviceSubTo;
            int index = (int)type;
            if (subscriptions == null || index < 0 || index >= subscriptions.Length)
            {
                return -1;
            }

            int candidate = subscriptions[index];
            if (candidate < 0 || candidate >= lots.Length)
            {
                return -1;
            }

            LotUnit building = lots[candidate];
            return building != null && building.data != null && building.serviceType == type ? candidate : -1;
        }

        // PowerWaterWaste.PeoplePerUnit by estate type, for one ReadBuildings() call.
        private readonly Dictionary<EstateType, float> peoplePerUnit = new();

        private float PeoplePerUnitOf(LotUnit lu)
        {
            if (peoplePerUnit.TryGetValue(lu.estate, out float cached))
            {
                return cached;
            }

            float value = 1f;
            try
            {
                value = PowerWaterWaste.PeoplePerUnit(lu.estate);
                if (value <= 0f)
                {
                    value = 1f;
                }
            }
            catch (System.Exception)
            {
                value = 1f;
            }
            peoplePerUnit[lu.estate] = value;
            return value;
        }

        /// <summary>The numbers of the game's EXPAND button (Census.GetExpansion). Leaves the defaults on a read error.</summary>
        private static (bool? CanExpand, float Capacity, float Price, bool CanAfford, int Level, int MaxLevel, bool WithLoan,
            float MonthlyAfter, float Factor, float CopyPrice) ReadExpansion(LotUnit lu)
        {
            try
            {
                int next = EstateUtils.NextFloors(lu.estate, lu.data.floorsReal);
                int max = EstateUtils.ServiceMaxFloors(lu.data.service);
                bool can = lu.data.state == LotState.Built && next <= max;
                double price = lu.ConstructionPrice(next) - lu.ConstructionPrice(lu.data.floorsReal);
                var newOccupants = EstateUtils.Occupants(lu.estate, next, lu.data.service,
                    LotBuilding.CountInhabitedBlocks(lu, lu.estate, next));
                float newCapacity = newOccupants * EstateUtils.ServiceCapacityPerWorker(lu.data.service) * lu.realtime.layoutYield;
                int level = EstateUtils.FloorsToStep(lu.estate, lu.data.floorsReal) + 1;
                int maxLevel = EstateUtils.FloorsToStep(lu.estate, max) + 1;
                bool afford = Budget._ == null || Budget._.CanAfford(price);
                bool withLoan = Budget._ != null && afford && price > Budget._.balance;   // The cash is short: the game takes an automatic loan

                // 1.3.2 F2: the numbers that compare "expand" with "build new": the monthly cost after EXPAND, the growth of the
                // capacity and the price of a new building with the same floors.
                float monthlyAfter = 0f;
                float factor = 0f;
                float copyPrice = 0f;
                try
                {
                    // Utilities: the game ignores the staff it gets and counts the jobs of now, so the added jobs go on top.
                    monthlyAfter = PowerWaterWaste.IsUtility(lu.estate)
                        ? CityAdvisor.src.Core.Planning.NetworkChoice.MonthlyAfterExpand(lu.data.GetServiceCost(lu.data.jobs), lu.data.jobs, newOccupants,
                            EstateUtils.ServiceCostPerWorker(lu.data.service), Budget._.WageIndex())
                        : lu.data.GetServiceCost(newOccupants);
                    factor = lu.data.jobs > 0 ? (float)newOccupants / lu.data.jobs : 0f;
                    copyPrice = (float)lu.ConstructionPrice(lu.data.floorsReal);
                }
                catch (System.Exception)
                {
                    monthlyAfter = 0f;
                    factor = 0f;
                    copyPrice = 0f;
                }
                return (can, newCapacity, (float)price, afford, level, maxLevel, withLoan, monthlyAfter, factor, copyPrice);
            }
            catch (System.Exception)
            {
                return (null, 0f, 0f, true, 0, 0, false, 0f, 0f, 0f);
            }
        }

        /// <summary>2.1.0: true when the home chooses a private school. False when the game does not say (read only, never written).</summary>
        private static bool ChoosesPrivateOf(LotUnit lu)
        {
            try
            {
                return LotManager.ChoosesPrivateSchool(lu);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 2.1.0: a private school of the base game (elementary or high school). Null when a value cannot be read or the mode is not one
        /// of the three: the row does not show. Monthly: taxed = private school tax + land tax; tax-exempt = 0; vouchers = the cost of the workers.
        /// </summary>
        private static CityAdvisor.src.Core.Domain.PrivateSchool PrivateSchoolOfLot(int index, LotUnit lu)
        {
            try
            {
                int modeValue = (int)lu.data.privateSchoolMode;
                if (modeValue < 0 || modeValue > 2)
                {
                    return null;
                }

                var mode = (CityAdvisor.src.Core.Domain.PrivateSchoolMode)modeValue;
                bool built = lu.data.state is LotState.Built or LotState.Upgrading;   // In construction: "not built yet"
                float monthly = mode switch
                {
                    CityAdvisor.src.Core.Domain.PrivateSchoolMode.Taxed => (float)LotUtils.PrivateSchoolTax(lu) + (float)LotUtils.GetLandTax(lu),
                    CityAdvisor.src.Core.Domain.PrivateSchoolMode.TaxExempt => 0f,
                    _ => -(float)lu.data.GetServiceCost(lu.data.workers),
                };

                // Not built yet: how many pupils the game still needs nearby (the same rule the game uses to grow the school).
                int missing = 0;
                if (lu.data.IsEmpty())
                {
                    World._.economy.PrivateSchoolGrows(lu, out _, out float waiting, out float seats);
                    missing = System.Math.Max(0, (int)System.Math.Ceiling(seats - 30f - waiting));
                }

                // The game names the school by its estate; empty when there is no name.
                string key = EstateUtils.GetEstateLocKey(lu);
                string name = CityAdvisor.src.Core.Robustness.PatchReport.CleanName(string.IsNullOrEmpty(key) ? null : GameServices.GameText(key));
                var kind = (int)lu.serviceType == 4 ? ServiceKind.Elementary : ServiceKind.HighSchool;

                return new CityAdvisor.src.Core.Domain.PrivateSchool(index, kind, name, built, lu.data.residents, (float)lu.GetServiceCapacity(),
                    mode, lu.realtime.serviceQuality, monthly, missing, lu.data.center.x, lu.data.center.y, lu.data.center.z);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Design 2.4: a service building of another mod. The game gives its name, workers and monthly cost; the cost is null when the call fails.
        /// </summary>
        private static OtherModBuilding OtherBuildingOf(int index, LotUnit lu)
        {
            float? monthly;
            try
            {
                // The game pays the jobs of a utility and the workers of the other services (LotData.GetServiceCost).
                monthly = lu.data.GetServiceCost(PowerWaterWaste.IsUtility(lu.estate) ? lu.data.jobs : lu.data.workers);
            }
            catch (System.Exception)
            {
                monthly = null;
            }

            string name = null;
            try
            {
                string key = EstateUtils.GetEstateLocKey(lu);   // Empty when the other mod gives its service no name
                name = CityAdvisor.src.Core.Robustness.PatchReport.CleanName(string.IsNullOrEmpty(key) ? null : GameServices.GameText(key));
            }
            catch (System.Exception)
            {
                // No name: the row says "Building"
            }

            return new OtherModBuilding(index, name, lu.data.workers, monthly);
        }

        private BuildingSnapshot Snapshot(int index, LotUnit lu, Category category)
        {
            bool utility = category.IsUtility();
            bool built = lu.data.state == LotState.Built;
            bool fleet = IsDepot(lu);
            bool noPlaces = utility || fleet;   // Depots have buses, not places and not workers
            bool? gameCanExpand = built ? (bool?)null : false;
            float expandCapacity = 0f;
            float expandPrice = 0f;
            bool canAffordExpand = true;
            int level = 0;
            int maxLevel = 0;
            bool expandWithLoan = false;
            float expandMonthly = 0f;
            float expandFactor = 0f;
            float copyPrice = 0f;
            if (built && !fleet)
            {
                (gameCanExpand, expandCapacity, expandPrice, canAffordExpand, level, maxLevel, expandWithLoan, expandMonthly, expandFactor, copyPrice) = ReadExpansion(lu);
            }

            float blockCapacity = 0f;
            try
            {
                blockCapacity = EstateUtils.ServiceWorkersPerBlock(lu.data.service) * EstateUtils.ServiceCapacityPerWorker(lu.data.service);
            }
            catch (System.Exception)
            {
                blockCapacity = 0f;
            }

            bool hasSubscribers = false;
            try
            {
                hasSubscribers = lu.subscribersLotIndices != null && lu.subscribersLotIndices.Count > 0;
            }
            catch (System.Exception)
            {
                hasSubscribers = false;
            }

            return new BuildingSnapshot
            {
                GameCanExpand = gameCanExpand,
                ExpandCapacity = expandCapacity,
                ExpandPrice = expandPrice,
                CanAffordExpand = canAffordExpand,
                ExpandWithLoan = expandWithLoan,
                ExpandMonthlyCost = expandMonthly,
                ExpandFactor = expandFactor,
                CopyPrice = copyPrice,
                Level = level,
                MaxLevel = maxLevel,
                PeoplePerUnit = noPlaces ? 1f : PeoplePerUnitOf(lu),
                BlockCapacity = blockCapacity,
                HasSubscribers = hasSubscribers,
                LotIndex = index,
                Category = category,
                TypeName = TypeNameOf(lu),
                Service = ServiceTypes.CoverageOf(lu.serviceType),
                Kind = ServiceTypes.KindOf(lu.serviceType),
                NativeType = string.IsNullOrEmpty(TypeNameOf(lu)) ? -1 : (int)lu.serviceType,
                IsBuilt = built,
                IsOpen = built && lu.data.booleans != null && lu.data.booleans.Length > 6 && lu.data.booleans[6],
                IsConstructing = lu.data.state == LotState.Constructing,
                IsUpgrading = lu.data.state == LotState.Upgrading,
                IsVacant = lu.data.state == LotState.Vacant,
                Status = (LotStatus)(byte)lu.data.state,   // Same names and values as the game's LotState (the contract test checks them)
                Users = noPlaces ? 0f : lu.data.residents,
                Capacity = noPlaces ? 0f : (float)lu.GetServiceCapacity(),
                ExpectedCapacity = noPlaces ? 0f : lu.GetServiceExpectedCapacity(),
                Workers = fleet ? 0f : lu.data.workers,
                Jobs = fleet ? 0f : lu.data.jobs,
                IsFleet = fleet,
                FleetInUse = fleet ? lu.busesInUse : 0,
                FleetSize = fleet ? FleetOf(lu) : 0,
                FundingPercent = Budget._ != null ? Budget._.GetGlobalFunding(lu.estate) : 100f,
                BuildingBudget = lu.data.budget,   // 0 to 100, set in the inspector (LotData.GetServiceCost multiplies by it)
                DesignYield = lu.realtime.layoutYield,
                MonthlyCost = MonthlyCostOf(lu, utility),
                Floors = lu.data.floorsReal,
                MaxFloors = EstateUtils.ServiceMaxFloors(lu.data.service),
                RoadlessPasses = lu.roadlessPasses,
                LostRoadAccess = lu.lostRoadAccess,
                FloodChecks = lu.floodChecks,
                FailedPathfinds = lu.data.failedPathfinds,
                X = lu.data.center.x,
                Y = lu.data.center.y,
                Z = lu.data.center.z,
            };
        }

        /// <summary>The game's monthly cost of the service: wages and funding. Utilities count jobs. Zero when unknown.</summary>
        private static float MonthlyCostOf(LotUnit lu, bool utility)
        {
            try
            {
                return lu.data.GetServiceCost(utility ? lu.data.jobs : lu.data.workers);
            }
            catch (System.Exception)
            {
                return 0f;
            }
        }

        /// <summary>The game's own name for the building. Empty when the game has none (the UI names parks).</summary>
        internal static string TypeNameOf(LotUnit lu)
        {
            string key = EstateUtils.GetEstateLocKey(lu);
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            return GameServices.GameText(key) ?? lu.serviceType.ToString();
        }

        /// <summary>
        /// Maps a game lot to a category. Unknown service types fall back to their estate type.
        /// Parks (ServiceType.Park, EstateType.LEI) are no category: they have no users or coverage. They are read apart (ReadParks).
        /// </summary>
        private static Category? CategoryOf(LotUnit lu)
        {
            return lu.serviceType switch
            {
                ServiceType.Elementary or ServiceType.HighSchool or ServiceType.University => (Category?)Category.Education,
                ServiceType.Hospital => (Category?)Category.Health,
                ServiceType.Police or ServiceType.Prison or ServiceType.Fire => (Category?)Category.Security,
                ServiceType.Gas => (Category?)Category.Energy,
                ServiceType.Pump => (Category?)Category.Water,
                ServiceType.Landfill or ServiceType.Recycling => (Category?)Category.Waste,
                ServiceType.Depot => (Category?)Category.Transport,
                // Design 2.4 rule 3: only a base-game lot with no service type (None) falls back to its class.
                // Park and the holes of the enum (other mods' services) have no category: see ServiceRules.
                ServiceType.None => lu.estate switch
                {
                    EstateType.EDU => (Category?)Category.Education,
                    EstateType.HOS => (Category?)Category.Health,
                    EstateType.POL or EstateType.FIR => (Category?)Category.Security,
                    EstateType.POW => (Category?)Category.Energy,
                    EstateType.WAT => (Category?)Category.Water,
                    EstateType.WAS => (Category?)Category.Waste,
                    EstateType.TRA => (Category?)Category.Transport,
                    _ => null,
                },
                _ => null,
            };
        }
    }
}
