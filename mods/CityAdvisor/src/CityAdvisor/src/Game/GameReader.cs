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
                return day >= 0 && day < w.populationByDay.Length ? w.population - w.populationByDay[day] : (int?)null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        public CityState ReadCity()
        {
            MainInterface ui = MainInterface._;
            TrafficManager traffic = TrafficManager._;
            List<NatureLot> nature = new();
            List<HomeHealthInput> homes = new();
            ReadHomes(nature, homes);
            return new CityState
            {
                IsBankrupt = Budget._ != null && Budget._.IsBankrupt(),
                HasFireBuildings = HasBuiltFireStation(),
                Population = World._ != null ? World._.population : (int?)null,
                PopulationChange30 = PopulationChange(),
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
                Crime = ReadCrime(),
                CrimeClasses = crimeClasses,
                AlertSpots = alertSpots = ReadAlertSpots(),
                Jobs = ReadJobs(),
                AlertLots = ReadAlertLots(),
                Overview = CityOverviewReader.Read(),
                Parks = ReadParks(),
            };
        }

        /// <summary>
        /// The park lots (ServiceType.Park, estate LEI): position, built, jobs, workers and monthly cost. Parks are LEI lots
        /// (EstateUtils.cs:31). The game creates none itself; other mods can. They have no users or coverage
        /// (LotManager.cs:112-126), so they are not a category. Empty on any error.
        /// </summary>
        private static IReadOnlyList<ParkSnapshot> ReadParks()
        {
            List<ParkSnapshot> result = new();
            try
            {
                LotUnit[] lots = LotManager.lots;
                if (lots == null)
                {
                    return result;
                }

                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (lu == null || lu.data == null || lu.rci != RCI.S || lu.data.state == LotState.Provisional
                        || (lu.serviceType != ServiceType.Park && lu.estate != EstateType.LEI))
                    {
                        continue;
                    }

                    result.Add(new ParkSnapshot(i, lu.data.center.x, lu.data.center.y, lu.data.center.z, lu.data.state == LotState.Built,
                        (int)lu.data.jobs, (int)lu.data.workers, MonthlyCostOf(lu, false)));
                }
            }
            catch (System.Exception)
            {
                result.Clear();
            }
            return result;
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
        /// The nature value of every home with residents (realtime.parksNature, 0 to 100). It is a sample of the Environment map:
        /// vegetation, water and the props and fences placed near the lot raise it (LotUtils, Overlays). And the health values of the same homes
        /// (LotUtils.UpdateResidentialServiceStats): healthTarget, its hospital's serviceQuality, commuteHospital,
        /// airQuality and quietness. serviceSubTo[Hospital] is -1 without hospital (the game's own test).
        /// </summary>
        private static void ReadHomes(List<NatureLot> result, List<HomeHealthInput> homes)
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return;
            }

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

        /// <summary>Set when the last <see cref="ReadCrime"/> stopped on an error: the message, for one diagnostics line. Null otherwise.</summary>
        public string CrimeReadError { get; private set; }

        /// <summary>Largest gap, in points, between the mod's school quality (<see cref="CrimeMath.SchoolQuality"/>) and the game's, in the last crime read. -1 when no school was compared.</summary>
        public float SchoolQualityGap { get; private set; } = -1f;

        private CrimeClasses crimeClasses;

        /// <summary>Lots of the crime read: the lots with low security and every lot within this distance of one of them.</summary>
        private const float CrimeNeighbourhood = 400f;

        /// <summary>
        /// The values the crime formula needs (LotUtils.ComputeAreaEffect) for the lots with low security and the lots near them.
        /// Two passes over the lots: the first finds the at-risk lots (a city without any reads nothing more), the second copies the
        /// lots in the cells around them. Reads only. On an error it returns what it has and keeps the message in <see cref="CrimeReadError"/>.
        /// </summary>
        private IReadOnlyList<CrimeInput> ReadCrime()
        {
            List<CrimeInput> result = new();
            CrimeReadError = null;
            SchoolQualityGap = -1f;
            crimeClasses = null;
            try
            {
                LotUnit[] lots = LotManager.lots;
                if (lots == null || LotManager._ == null || LotManager._.estateData == null)
                {
                    return result;
                }

                HashSet<(int, int)> riskCells = new();
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (IsCrimeLot(lu) && lu.realtime.security < CrimeMath.WatchSecurity)
                    {
                        _ = riskCells.Add(CrimeCell(lu.data.center.x, lu.data.center.z));
                    }
                }
                if (riskCells.Count == 0)
                {
                    return result;
                }

                Dictionary<int, float> resilience = new();
                EstateData[] estates = LotManager._.estateData;
                int low = (int)EstateType.LC;
                int middle = (int)EstateType.MC;
                foreach (int e in new[] { low, middle })
                {
                    resilience[e] = estates[e].securityResilience;
                }
                float population = World._ != null ? World._.population : 0f;
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (!IsCrimeLot(lu) || !NearRisk(riskCells, lu.data.center.x, lu.data.center.z))
                    {
                        continue;
                    }

                    int estate = (int)lu.estate;
                    if (!resilience.TryGetValue(estate, out float resilient))
                    {
                        resilient = LotManager._.estateData[estate].securityResilience;
                        resilience[estate] = resilient;
                    }

                    bool home = lu.rci == RCI.R;
                    int[] subs = lu.data.serviceSubTo;
                    int police = SubOf(subs, ServiceType.Police);
                    LotUnit policeLot = ServiceLotOf(lots, police, ServiceType.Police);
                    result.Add(new CrimeInput
                    {
                        LotIndex = i,
                        X = lu.data.center.x,
                        Y = lu.data.center.y,
                        Z = lu.data.center.z,
                        Radius = BuildingData.LotRadius(lu.data.xSize, lu.data.zSize),
                        Occupants = lu.data.residents + lu.data.jobs,
                        IsHome = home,
                        Estate = estate,
                        Resilience = resilient,
                        Education = lu.data.education,
                        EducationTarget = lu.realtime.educationTarget,
                        PoliceLot = policeLot != null ? police : -1,
                        PoliceQuality = policeLot != null ? policeLot.realtime.serviceQuality : 0f,
                        PoliceUsage = UsageOf(policeLot),
                        PoliceUtilization = policeLot != null ? policeLot.GetServiceUtilization() : 100f,
                        PoliceBudget = policeLot != null ? policeLot.data.budget : 100f,
                        PoliceFunding = policeLot != null ? FundingOf(policeLot) : 100f,
                        Security = lu.realtime.security,
                        Elementary = home ? SchoolOf(lots, subs, ServiceType.Elementary, lu.realtime.commuteElementary, population) : new SchoolLink(-1, 0f, 0f, 0f),
                        HighSchool = home ? SchoolOf(lots, subs, ServiceType.HighSchool, lu.realtime.commuteHighSchool, population) : new SchoolLink(-1, 0f, 0f, 0f),
                        University = home ? SchoolOf(lots, subs, ServiceType.University, 0f, population) : new SchoolLink(-1, 0f, 0f, 0f),
                    });
                }
                crimeClasses = new CrimeClasses(resilience, low, middle);
            }
            catch (System.Exception e)
            {
                CrimeReadError = e.GetType().Name + ": " + e.Message;
            }
            return result;
        }

        /// <summary>
        /// The icons of the game's alerts (MainInterface.alerts is private: read with reflection, the field is cached) with the built lot
        /// each one sits on, found in a grid of 64 m cells within 30 m. Empty on any error, with the message in <see cref="AlertReadError"/>.
        /// </summary>
        private IReadOnlyList<AlertSpot> ReadAlertSpots()
        {
            List<AlertSpot> result = new();
            AlertReadError = null;
            try
            {
                MainInterface ui = MainInterface._;
                LotUnit[] lots = LotManager.lots;
                if (ui == null || lots == null)
                {
                    return result;
                }

                alertsField ??= typeof(MainInterface).GetField("alerts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (alertsField == null)
                {
                    AlertReadError = "alerts: field not found";
                    return result;
                }

                if (alertsField.GetValue(ui) is not List<(UnityEngine.Vector3, Alert)> list || list.Count == 0)
                {
                    return result;
                }

                Dictionary<(int, int), List<int>> grid = new();
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (lu == null || lu.data == null || lu.data.state != LotState.Built)
                    {
                        continue;
                    }

                    (int, int) key = AlertKey(lu.data.center.x, lu.data.center.z);
                    if (!grid.TryGetValue(key, out List<int> cell))
                    {
                        grid[key] = cell = new List<int>();
                    }
                    cell.Add(i);
                }

                int count = System.Math.Min(list.Count, MaxAlertSpots);
                for (int n = 0; n < count; n++)
                {
                    (UnityEngine.Vector3 position, Alert alert) = list[n];
                    int best = -1;
                    float bestDistance = AlertLotRadius * AlertLotRadius;
                    (int cx, int cz) = AlertKey(position.x, position.z);
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (!grid.TryGetValue((cx + dx, cz + dz), out List<int> cell))
                            {
                                continue;
                            }
                            foreach (int i in cell)
                            {
                                float ex = lots[i].data.center.x - position.x;
                                float ez = lots[i].data.center.z - position.z;
                                float d = (ex * ex) + (ez * ez);
                                if (d < bestDistance)
                                {
                                    bestDistance = d;
                                    best = i;
                                }
                            }
                        }
                    }
                    result.Add(new AlertSpot((GameAlert)(int)alert, best, position.x, position.y, position.z));
                }
            }
            catch (System.Exception e)
            {
                AlertReadError = "alerts: " + e.GetType().Name + ": " + e.Message;
                result.Clear();
            }
            return result;
        }

        private static (int, int) AlertKey(float x, float z) => ((int)System.Math.Floor(x / AlertCell), (int)System.Math.Floor(z / AlertCell));

        /// <summary>
        /// The labour market: the unemployed, the free jobs of businesses (jobs less workers of the built commercial, industrial and
        /// office lots), the demand and tax of the six business sectors, and the people of the three home classes. Null on any error.
        /// </summary>
        private JobsSnapshot ReadJobs()
        {
            try
            {
                LotUnit[] lots = LotManager.lots;
                World world = World._;
                if (lots == null || world == null || world.estateManager == null)
                {
                    return null;
                }

                EstateType[] sectors = { EstateType.BR, EstateType.BO, EstateType.BI, EstateType.AR, EstateType.AO, EstateType.AI };
                int[] jobs = new int[sectors.Length];
                int free = 0;
                int lc = 0, mc = 0, uc = 0;
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (lu == null || lu.data == null || lu.data.state != LotState.Built)
                    {
                        continue;
                    }

                    if (lu.rci == RCI.R)
                    {
                        if (lu.estate == EstateType.LC) lc += lu.data.residents;
                        else if (lu.estate == EstateType.MC) mc += lu.data.residents;
                        else if (lu.estate == EstateType.UC) uc += lu.data.residents;
                    }
                    else if (lu.rci is RCI.C or RCI.I or RCI.O)
                    {
                        free += System.Math.Max(0, lu.data.jobs - lu.data.workers);
                        int s = System.Array.IndexOf(sectors, lu.estate);
                        if (s >= 0)
                        {
                            jobs[s] += lu.data.jobs;
                        }
                    }
                }

                EstateManager estates = world.estateManager;
                List<SectorJobs> list = new();
                for (int s = 0; s < sectors.Length; s++)
                {
                    Estate data = estates.Get(sectors[s]);
                    list.Add(new SectorJobs(s, data.demand, data.taxRate, jobs[s]));
                }

                int workforce = (int)world.activeWorkforce;
                int jobless = (int)world.unemployedWorkforce;
                float demand = estates.Get(EstateType.LC).demand + estates.Get(EstateType.MC).demand + estates.Get(EstateType.UC).demand;
                return new JobsSnapshot
                {
                    Workforce = workforce,
                    Jobless = jobless,
                    Rate = workforce > 0 ? 100f * jobless / workforce : 0f,
                    FreeBusinessJobs = free,
                    Sectors = list,
                    ResidentialDemand = (int)demand,
                    LC = lc,
                    MC = mc,
                    UC = uc,
                };
            }
            catch (System.Exception e)
            {
                AlertReadError = "jobs: " + e.GetType().Name + ": " + e.Message;
                return null;
            }
        }

        /// <summary>
        /// The numbers of the lots with a land value, parking or workers alert (the lots found by <see cref="ReadAlertSpots"/>). Reads only.
        /// Empty on any error.
        /// </summary>
        private IReadOnlyList<AlertLot> ReadAlertLots()
        {
            List<AlertLot> result = new();
            try
            {
                LotUnit[] lots = LotManager.lots;
                HashSet<int> done = new();
                foreach (AlertSpot spot in alertSpots)
                {
                    if (spot.LotIndex < 0 || !done.Add(spot.LotIndex)
                        || spot.Alert is not (GameAlert.LandValue or GameAlert.Parking or GameAlert.NoWorkforce or GameAlert.NoWorkforceWarning))
                    {
                        continue;
                    }

                    LotUnit lu = lots[spot.LotIndex];
                    result.Add(new AlertLot
                    {
                        LotIndex = spot.LotIndex,
                        LandValue = lu.realtime.landValue,
                        Needed = Economy.LandValueNeeded((EstateType)lu.data.estate, lu.data.floorsReal),
                        Security = lu.realtime.security,
                        Air = lu.realtime.airQuality,
                        Road = LotUtils.GetLotRoadValueScore(lu.data),
                        Parking = lu.realtime.parking,
                        CarShare = lu.realtime.carShare <= 1.5f ? lu.realtime.carShare * 100f : lu.realtime.carShare,
                        Jobs = lu.data.jobs,
                        Workers = lu.data.workers,
                    });
                }
            }
            catch (System.Exception e)
            {
                AlertReadError = "lots of alerts: " + e.GetType().Name + ": " + e.Message;
                result.Clear();
            }
            return result;
        }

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
                return new SchoolLink(-1, 0f, 0f, 0f);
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
        private static (bool? CanExpand, float Capacity, float Price, bool CanAfford, int Level, int MaxLevel, bool WithLoan) ReadExpansion(LotUnit lu)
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
                bool withLoan = Budget._ != null && afford && price > Budget._.balance;   // The cash is short: the game takes an automatic loan
                return (can, newCapacity, (float)price, afford, level, maxLevel, withLoan);
            }
            catch (System.Exception)
            {
                return (null, 0f, 0f, true, 0, 0, false);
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
            bool expandWithLoan = false;
            if (built && !fleet)
            {
                (gameCanExpand, expandCapacity, expandPrice, canAffordExpand, level, maxLevel, expandWithLoan) = ReadExpansion(lu);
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
