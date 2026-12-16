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
    public sealed class GameReader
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

        public CityState ReadCity()
        {
            MainInterface ui = MainInterface._;
            TrafficManager traffic = TrafficManager._;
            List<NatureLot> nature = new();
            List<HomeHealthInput> homes = new();
            ReadHomes(nature, homes, out float? securityEducation);
            return new CityState
            {
                IsBankrupt = Budget._ != null && Budget._.IsBankrupt(),
                HasFireBuildings = HasBuiltFireStation(),
                Population = World._ != null ? World._.population : (int?)null,
                MonthlyCashFlow = Budget._ != null ? (float)Budget._.monthlyCashFlow : (float?)null,
                PowerLoad = ui != null ? ui.powerLoad : 0f,
                WaterLoad = ui != null ? ui.waterLoad : 0f,
                WasteLoad = ui != null ? ui.wasteLoad : 0f,
                LinesBusesNeeded = traffic != null ? traffic.linesBusesNeeded : 0,
                DepotBuses = traffic != null ? traffic.depotBuses : 0,
                Nature = NatureSummary.Of(nature),
                Homes = homes,
                GameAlerts = ui != null && ui.alertCounts != null ? (int[])ui.alertCounts.Clone() : new int[0],
                NetworkUse = ReadNetworkUse(),
                ResidentialLots = CountResidentialLots(),
                SecurityAlertEducation = securityEducation,
                Overview = CityOverviewReader.Read(),
            };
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

        /// <summary>Residential lots of the city (zoned, built or not), for the "networks first" card.</summary>
        private static int CountResidentialLots()
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return 0;
            }

            int count = 0;
            foreach (LotUnit lu in lots)
            {
                if (lu != null && lu.data != null && lu.rci == RCI.R)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// The nature value of every home with residents (realtime.parksNature, 0 to 100). The game has no park
        /// buildings: props near the lot raise the value (LotUtils). And the health values of the same homes
        /// (LotUtils.UpdateResidentialServiceStats): healthTarget, its hospital's serviceQuality, commuteHospital,
        /// airQuality and quietness. serviceSubTo[Hospital] is -1 without hospital (the game's own test).
        /// </summary>
        private static void ReadHomes(List<NatureLot> result, List<HomeHealthInput> homes, out float? securityEducation)
        {
            securityEducation = null;
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return;
            }

            // Homes under the game's security alert: the average education of their residents (low education raises crime).
            double educationSum = 0.0;
            double educationResidents = 0.0;

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu == null || lu.data == null || lu.rci != RCI.R || lu.data.residents <= 0)
                {
                    continue;
                }

                if (lu.data.state is not LotState.Built and not LotState.Upgrading)
                {
                    continue;
                }

                if (lu.realtime.security < Core.Rules.Thresholds.SecurityAlert)
                {
                    educationSum += (double)lu.data.education * lu.data.residents;
                    educationResidents += lu.data.residents;
                }

                result.Add(new NatureLot(i, lu.data.residents, lu.realtime.parksNature, lu.data.center.x, lu.data.center.y, lu.data.center.z));

                int[] subs = lu.data.serviceSubTo;
                const int hospitalIndex = 6;   // LotUtils.UpdateResidentialServiceStats reads serviceSubTo[6]
                int hospital = subs != null && hospitalIndex < subs.Length ? subs[hospitalIndex] : -1;
                LotUnit hospitalLot = hospital >= 0 && hospital < lots.Length ? lots[hospital] : null;
                homes.Add(new HomeHealthInput
                {
                    LotIndex = i,
                    Residents = lu.data.residents,
                    X = lu.data.center.x,
                    Y = lu.data.center.y,
                    Z = lu.data.center.z,
                    HealthTarget = lu.realtime.healthTarget,
                    HasHospital = hospital != -1,
                    HospitalQuality = hospitalLot != null ? hospitalLot.realtime.serviceQuality : 0f,
                    CommuteHospital = lu.realtime.commuteHospital,
                    ParksNature = lu.realtime.parksNature,
                    AirQuality = lu.realtime.airQuality,
                    Quietness = lu.realtime.quietness,
                });
            }

            securityEducation = educationResidents > 0.0 ? (float?)(educationSum / educationResidents) : null;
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

        /// <summary>Copies every service lot. Uses the same filter as the game's own building inspector.</summary>
        public IReadOnlyList<BuildingSnapshot> ReadBuildings()
        {
            List<BuildingSnapshot> result = new();
            peoplePerUnit.Clear();
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return result;
            }

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu == null || lu.data == null || lu.rci != RCI.S || lu.data.state == LotState.Provisional)
                {
                    continue;
                }

                Category? category = CategoryOf(lu);
                if (!category.HasValue)
                {
                    continue;
                }

                result.Add(Snapshot(i, lu, category.Value));
            }
            return result;
        }

        /// <summary>
        /// Copies the service needs of every residential and business lot that is built or upgrading.
        /// Lots without any need are skipped. Read once per scan, together with the buildings.
        /// </summary>
        public IReadOnlyList<LotNeedSnapshot> ReadLotNeeds()
        {
            List<LotNeedSnapshot> result = new();
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return result;
            }

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu == null || lu.data == null || lu.rci == RCI.S)
                {
                    continue;
                }

                if (lu.data.state is not LotState.Built and not LotState.Upgrading)
                {
                    continue;
                }

                bool residential = lu.rci == RCI.R;
                bool business = lu.rci is RCI.C or RCI.I or RCI.O;
                if (!residential && !business)
                {
                    continue;
                }

                List<ServiceNeed> needs = new();
                foreach (ServiceType type in residential ? ResidentialNeeds : BusinessNeeds)
                {
                    ServiceNeed need = NeedOf(lots, lu, type);
                    if (need != null)
                    {
                        needs.Add(need);
                    }
                }

                if (needs.Count > 0)
                {
                    result.Add(new LotNeedSnapshot(i, residential, lu.data.center.x, lu.data.center.y, lu.data.center.z, needs));
                }
            }
            return result;
        }

        /// <summary>The need of one lot for one service type. Null when the lot has no demand for it.</summary>
        private static ServiceNeed NeedOf(LotUnit[] lots, LotUnit lu, ServiceType type)
        {
            float users = LotManager.GetServiceUsage(lu.data, type);
            CoverageService? service = ServiceTypes.CoverageOf(type);
            if (users <= 0f || !service.HasValue)
            {
                return null;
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

        /// <summary>True when a fire station is built. Fire is not in Early Access, so the city may have none.</summary>
        private static bool HasBuiltFireStation()
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return false;
            }

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu != null && lu.data != null && lu.serviceType == ServiceType.Fire && lu.data.state == LotState.Built)
                {
                    return true;
                }
            }
            return false;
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
        private static (bool? CanExpand, float Capacity, float Price, bool CanAfford, int Level, int MaxLevel) ReadExpansion(LotUnit lu)
        {
            try
            {
                int next = EstateUtils.NextFloors(lu.estate, lu.data.floorsReal);
                int max = EstateUtils.ServiceMaxFloors(lu.data.service);
                bool can = lu.data.state == LotState.Built && next <= max;
                double price = lu.ConstructionPrice(next) - lu.ConstructionPrice(lu.data.floorsReal);
                float newCapacity = EstateUtils.Occupants(lu.estate, next, lu.data.service,
                        LotBuilding.CountInhabitedBlocks(lu, lu.estate, next))
                    * EstateUtils.ServiceCapacityPerWorker(lu.data.service) * lu.realtime.layoutYield;
                int level = EstateUtils.FloorsToStep(lu.estate, lu.data.floorsReal) + 1;
                int maxLevel = EstateUtils.FloorsToStep(lu.estate, max) + 1;
                bool afford = Budget._ == null || Budget._.CanAfford(price);
                return (can, newCapacity, (float)price, afford, level, maxLevel);
            }
            catch (System.Exception)
            {
                return (null, 0f, 0f, true, 0, 0);
            }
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
            if (built && !fleet)
            {
                (gameCanExpand, expandCapacity, expandPrice, canAffordExpand, level, maxLevel) = ReadExpansion(lu);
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
                Users = noPlaces ? 0f : lu.data.residents,
                Capacity = noPlaces ? 0f : (float)lu.GetServiceCapacity(),
                ExpectedCapacity = noPlaces ? 0f : lu.GetServiceExpectedCapacity(),
                Workers = fleet ? 0f : lu.data.workers,
                Jobs = fleet ? 0f : lu.data.jobs,
                IsFleet = fleet,
                FleetInUse = fleet ? lu.busesInUse : 0,
                FleetSize = fleet ? FleetOf(lu) : 0,
                FundingPercent = Budget._ != null ? Budget._.GetGlobalFunding(lu.estate) : 100f,
                DesignYield = lu.realtime.layoutYield,
                MonthlyCost = MonthlyCostOf(lu, utility),
                Floors = lu.data.floorsReal,
                MaxFloors = EstateUtils.ServiceMaxFloors(lu.data.service),
                RoadlessPasses = lu.roadlessPasses,
                FloodChecks = lu.floodChecks,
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
        private static string TypeNameOf(LotUnit lu)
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
        /// Parks (ServiceType.Park, EstateType.LEI) are a placeholder of the game: no code places one, so they are no category.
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
                _ => lu.estate switch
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
            };
        }
    }
}
