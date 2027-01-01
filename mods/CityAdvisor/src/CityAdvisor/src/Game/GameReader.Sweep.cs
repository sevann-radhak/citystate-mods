using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Transit;
using System.Collections.Generic;

namespace CityAdvisor.src.Game
{
    /// <summary>The parts of a sweep over the lots. A sweep reads only the parts asked for.</summary>
    [System.Flags]
    public enum SweepParts
    {
        None = 0,

        /// <summary>Homes (nature, health), parks, jobs, the counts of residential lots and fire, the crime candidates and the alert grid.</summary>
        City = 1,

        /// <summary>The service buildings.</summary>
        Buildings = 2,

        /// <summary>The service needs of homes and businesses.</summary>
        Needs = 4,

        /// <summary>Residents and jobs per lot, for the bus coverage advice.</summary>
        Points = 8,

        All = City | Buildings | Needs | Points,
    }

    /// <summary>
    /// What one sweep over the lots collects (design 1.5). The scratch parts (candidates, grid, counters) are cleared and reused by
    /// the next sweep; the lists that leave with the result (buildings, needs, homes, nature, parks, points, crime) are new each time, because
    /// the analysis keeps them on a worker thread and indexes the list of needs once (NeedIndex caches per list instance).
    /// </summary>
    public sealed class LotSweep
    {
        internal LotUnit[] Lots;
        internal System.Func<int, bool> HeldLots;   // 1.8.0: lots another mod keeps empty (not free land)
        internal int Count;
        internal int Cursor;
        internal SweepParts Parts;

        // Handed to the result.
        public List<NatureLot> Nature;
        public List<HomeHealthInput> Homes;
        public List<ParkSnapshot> Parks;
        public List<BuildingSnapshot> Buildings;
        public List<OtherModBuilding> OtherBuildings;   // Design 2.4: service buildings of other mods (no level, no advice)
        public List<CityAdvisor.src.Core.Domain.PrivateSchool> PrivateSchools;   // 2.1.0: private schools (listed, never scored)
        public List<LotNeedSnapshot> Needs;
        public List<LotPoint> Points;

        /// <summary>1.4.2 B6: the trips to work of the households (home, job, workers, by bus).</summary>
        public List<CommuteFlow> Flows;
        internal bool FlowsFailed;
        public List<CrimeInput> Crime;

        /// <summary>The wealth values of the homes with residents (P1, P2, P9).</summary>
        public List<HomeWealthInput> WealthHomes;
        public int ResidentialLots;
        public bool HasFire;

        /// <summary>1.6.0 §4.9.8: "Ver dónde". The sector (index in Sectors) with the most demand when the sweep began; -1: not read.</summary>
        internal int ZoneSector = -1;
        internal List<CityAdvisor.src.Core.Zoning.ZoneLot> ZoneLots;
        internal List<CityAdvisor.src.Core.Zoning.ZoneCause> ZoneCauses;
        internal int ZoneEmpty;
        internal string ZoneError;

        // Jobs.
        internal readonly int[] SectorJobs = new int[6];
        internal int FreeJobs, Low, Middle, Upper;
        internal string JobsError;

        // Parks.
        internal string ParksError;

        // Wealth.
        internal string WealthError;

        /// <summary>The first error of the abandon values (P3). The wealth values stay.</summary>
        internal string AbandonError;

        /// <summary>The game's abandon list, copied once per sweep. Null when not read.</summary>
        internal HashSet<LotUnit> ToAbandon;

        // Crime.
        internal readonly List<int> CrimeCandidates = new();
        internal readonly HashSet<(int, int)> RiskCells = new();
        internal string CrimeError;
        internal bool CrimeStarted, CrimeDone;
        internal int CrimeCursor;
        internal Dictionary<int, float> Resilience;
        internal float Population;
        internal CrimeClasses CrimeClasses;

        // Alerts.
        internal readonly List<(UnityEngine.Vector3, Alert)> AlertCopy = new();
        internal bool BuildGrid;
        internal readonly Dictionary<(int, int), List<int>> Grid = new();
        internal readonly Stack<List<int>> GridPool = new();
        internal string AlertListError;
        internal IReadOnlyList<AlertSpot> Spots = new List<AlertSpot>();
        internal IReadOnlyList<AlertLot> AlertLots = new List<AlertLot>();
        internal JobsSnapshot Jobs;

        internal readonly ServiceNeed[] NeedScratch = new ServiceNeed[8];

        public bool Done => Cursor >= Count;

        /// <summary>The lots this sweep walks (the array captured at its start).</summary>
        public LotUnit[] CapturedLots => Lots;

        internal void Reset(SweepParts parts, LotUnit[] lots)
        {
            Parts = parts;
            Lots = lots ?? new LotUnit[0];
            Count = Lots.Length;
            Cursor = 0;
            Nature = new List<NatureLot>();
            Homes = new List<HomeHealthInput>();
            Parks = new List<ParkSnapshot>();
            Buildings = new List<BuildingSnapshot>();
            OtherBuildings = new List<OtherModBuilding>();
            PrivateSchools = new List<CityAdvisor.src.Core.Domain.PrivateSchool>();
            Needs = new List<LotNeedSnapshot>();
            Points = new List<LotPoint>();
            Flows = new List<CommuteFlow>();
            FlowsFailed = false;
            Crime = new List<CrimeInput>();
            WealthHomes = new List<HomeWealthInput>();
            WealthError = null;
            AbandonError = null;
            ToAbandon = HomeWealthReader.AbandonSet();
            ResidentialLots = 0;
            HasFire = false;
            ZoneSector = -1;
            ZoneLots = new List<CityAdvisor.src.Core.Zoning.ZoneLot>();
            ZoneCauses = new List<CityAdvisor.src.Core.Zoning.ZoneCause>();
            ZoneEmpty = 0;
            ZoneError = null;
            System.Array.Clear(SectorJobs, 0, SectorJobs.Length);
            FreeJobs = Low = Middle = Upper = 0;
            JobsError = null;
            ParksError = null;
            CrimeCandidates.Clear();
            RiskCells.Clear();
            CrimeError = null;
            CrimeStarted = CrimeDone = false;
            CrimeCursor = 0;
            Resilience = null;
            CrimeClasses = null;
            AlertCopy.Clear();
            BuildGrid = false;
            foreach (List<int> cell in Grid.Values)
            {
                cell.Clear();
                GridPool.Push(cell);
            }
            Grid.Clear();
            AlertListError = null;
            Spots = new List<AlertSpot>();
            AlertLots = new List<AlertLot>();
            Jobs = null;
        }
    }

    public sealed partial class GameReader
    {
        private static readonly EstateType[] Sectors = { EstateType.BR, EstateType.BO, EstateType.BI, EstateType.AR, EstateType.AO, EstateType.AI };

        /// <summary>Index of a business estate in <see cref="Sectors"/>; -1 for any other.</summary>
        private static int SectorOf(EstateType estate)
        {
            switch (estate)
            {
                case EstateType.BR: return 0;
                case EstateType.BO: return 1;
                case EstateType.BI: return 2;
                case EstateType.AR: return 3;
                case EstateType.AO: return 4;
                case EstateType.AI: return 5;
                default: return -1;
            }
        }

        /// <summary>1.8.0: true for a lot another mod keeps empty after a fire. Null: nothing asked (no mod publishes it).</summary>
        public System.Func<int, bool> HeldLots { get; set; }

        /// <summary>
        /// Starts a sweep over the lots: captures the array (the sweep walks this one, also if the game replaces it), clears the
        /// counters and reads the alert list of the game once. <paramref name="reuse"/> gives back its scratch memory.
        /// </summary>
        public LotSweep BeginSweep(SweepParts parts, LotSweep reuse = null)
        {
            LotSweep s = reuse ?? new LotSweep();
            s.Reset(parts, LotManager.lots);
            s.HeldLots = HeldLots;
            if ((parts & SweepParts.City) != 0)
            {
                CrimeReadError = null;
                SchoolQualityGap = -1f;
                AlertReadError = null;
                alertSpots = s.Spots;
                ReadAlertList(s);
                s.Population = World._ != null ? World._.population : 0f;
                try
                {
                    s.ZoneSector = TopSector();
                }
                catch (System.Exception e)
                {
                    s.ZoneError = e.GetType().Name + ": " + e.Message;
                }
            }
            if ((parts & SweepParts.Buildings) != 0)
            {
                peoplePerUnit.Clear();
            }
            return s;
        }

        /// <summary>The sector with the most demand (1 or more, as DevelopLot asks). -1: none, or the game warms up (its values are not real yet).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int TopSector()
        {
            World world = World._;
            if (world == null || world.estateManager == null || world.economy == null || World.cityWarmingUp)
            {
                return -1;
            }
            int best = -1;
            float most = 1f;
            for (int k = 0; k < Sectors.Length; k++)
            {
                float demand = world.estateManager.Get(Sectors[k]).demand;
                if (demand >= most && (best < 0 || demand > most))
                {
                    best = k;
                    most = demand;
                }
            }
            return best;
        }

        /// <summary>
        /// 1.6.0 §4.9.8: one lot for "Ver dónde": whether its land fits the sector, and, when it is vacant and allows the sector, what keeps
        /// it empty (the first 20). Runs inside the sweep, with its time budget.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void AddZoneLot(LotSweep s, LotUnit lu, LotData data, int lot)
        {
            EstateType sector = Sectors[s.ZoneSector];
            s.ZoneLots.Add(new CityAdvisor.src.Core.Zoning.ZoneLot
            {
                At = new CityAdvisor.src.Core.Zoning.ZonePoint(data.center.x, data.center.z),
                Fits = LotCheckReader.LandFits(lu, sector),
            });
            if (data.state != LotState.Vacant || System.Array.IndexOf(EstateUtils.GetAllowedEstates(lu.rci, data.booleans), sector) < 0)
            {
                return;
            }
            // 1.8.0: a lot another mod keeps empty after a fire is not free land.
            if (s.HeldLots != null && s.HeldLots(lot))
            {
                return;
            }
            s.ZoneEmpty++;
            if (s.ZoneCauses.Count < CityAdvisor.src.Core.Zoning.ZoneFacts.MaxCauses)
            {
                s.ZoneCauses.Add(LotCheckReader.CauseOf(lu, sector));
            }
        }

        /// <summary>
        /// The icons of the game's alerts (MainInterface.alerts is private: read with reflection, the field is cached), copied into
        /// the sweep, so the matching a frame later does not see the game change the list. A grid of the built lots is made during the
        /// sweep only when there is any alert.
        /// </summary>
        private static void ReadAlertList(LotSweep s)
        {
            try
            {
                MainInterface ui = MainInterface._;
                if (ui == null || s.Count == 0)
                {
                    return;
                }

                alertsField ??= typeof(MainInterface).GetField("alerts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (alertsField == null)
                {
                    s.AlertListError = "alerts: field not found";
                    return;
                }

                if (alertsField.GetValue(ui) is not List<(UnityEngine.Vector3, Alert)> list || list.Count == 0)
                {
                    return;
                }

                int count = System.Math.Min(list.Count, MaxAlertSpots);
                for (int n = 0; n < count; n++)
                {
                    s.AlertCopy.Add(list[n]);
                }
                s.BuildGrid = true;
            }
            catch (System.Exception e)
            {
                s.AlertListError = "alerts: " + e.GetType().Name + ": " + e.Message;
                s.AlertCopy.Clear();
                s.BuildGrid = false;
            }
        }

        /// <summary>
        /// Reads lots from the cursor on until the sweep ends or the clock passes <paramref name="deadlineMs"/> (checked every 128 lots).
        /// Returns true when the sweep is over. A lot that is null or has no data is skipped.
        /// </summary>
        public bool Sweep(LotSweep s, System.Diagnostics.Stopwatch clock, double deadlineMs)
        {
            LotUnit[] lots = s.Lots;
            int count = s.Count;
            int sinceCheck = 0;
            while (s.Cursor < count)
            {
                int i = s.Cursor++;
                Visit(s, lots, i);
                if (++sinceCheck >= 128)
                {
                    sinceCheck = 0;
                    if (clock.Elapsed.TotalMilliseconds >= deadlineMs && s.Cursor < count)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private void Visit(LotSweep s, LotUnit[] lots, int i)
        {
            LotUnit lu = lots[i];
            if (lu == null)
            {
                return;
            }

            LotData data = lu.data;
            if (data == null)
            {
                return;
            }

            SweepParts parts = s.Parts;
            LotState state = data.state;
            RCI rci = lu.rci;
            bool built = state == LotState.Built;
            bool builtOrUpgrading = built || state == LotState.Upgrading;

            if ((parts & SweepParts.City) != 0)
            {
                VisitCity(s, lots, i, lu, data, state, rci, built, builtOrUpgrading);
            }

            if ((parts & SweepParts.Buildings) != 0 && rci == RCI.S && state != LotState.Provisional)
            {
                Category? category = CategoryOf(lu);
                if (category.HasValue)
                {
                    s.Buildings.Add(Snapshot(i, lu, category.Value));
                }
                else if (CityAdvisor.src.Core.Domain.ServiceRules.IsPrivateSchool((int)lu.serviceType))
                {
                    CityAdvisor.src.Core.Domain.PrivateSchool school = PrivateSchoolOfLot(i, lu);
                    if (school != null)
                    {
                        s.PrivateSchools.Add(school);
                    }
                }
                else if (CityAdvisor.src.Core.Domain.ServiceRules.IsOtherMod((int)lu.serviceType))
                {
                    s.OtherBuildings.Add(OtherBuildingOf(i, lu));
                }
            }

            if ((parts & SweepParts.Needs) != 0 && rci != RCI.S && builtOrUpgrading)
            {
                bool residential = rci == RCI.R;
                bool business = rci is RCI.C or RCI.I or RCI.O;
                if (residential || business)
                {
                    ServiceType[] types = residential ? ResidentialNeeds : BusinessNeeds;
                    int n = 0;
                    for (int k = 0; k < types.Length; k++)
                    {
                        ServiceNeed need = NeedOf(lots, lu, types[k]);
                        if (need != null)
                        {
                            s.NeedScratch[n++] = need;
                        }
                    }

                    if (n > 0)
                    {
                        ServiceNeed[] needs = new ServiceNeed[n];
                        System.Array.Copy(s.NeedScratch, needs, n);
                        s.Needs.Add(new LotNeedSnapshot(i, residential, data.center.x, data.center.y, data.center.z, needs)
                        {
                            ChoosesPrivate = residential && ChoosesPrivateOf(lu),
                        });
                    }
                }
            }

            if ((parts & SweepParts.Points) != 0 && builtOrUpgrading)
            {
                int residents = rci == RCI.R ? data.residents : 0;
                int jobs = rci == RCI.R ? 0 : data.jobs;
                if (residents > 0 || jobs > 0)
                {
                    s.Points.Add(new LotPoint(data.center.x, data.center.z, residents, jobs, data.center.y));
                }
                if (residents > 0 && !s.FlowsFailed)
                {
                    try
                    {
                        AddFlows(s, lots, data);
                    }
                    catch (System.Exception)
                    {
                        // A changed game type: no trips, the bus cards fall back to the old text.
                        s.FlowsFailed = true;
                        s.Flows = null;
                    }
                }
            }
        }

        /// <summary>
        /// 1.4.2 B6: one trip per household with a job, as TrafficManager.IsPathfindSuccessful sees it: only households of type 0 try
        /// the bus. Reads only.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void AddFlows(LotSweep s, LotUnit[] lots, LotData data)
        {
            LotHousehold[] hs = data.households;
            if (hs == null)
            {
                return;
            }
            for (int k = 0; k < hs.Length; k++)
            {
                if (hs[k].householdType != 0)
                {
                    continue;
                }
                int job = hs[k].workLotIndex;
                if (job < 0 || job >= lots.Length || lots[job] == null || lots[job].data == null)
                {
                    continue;
                }
                int workers = hs[k].GetWorkingMembers(hs[k].members);
                if (workers <= 0)
                {
                    continue;
                }
                var work = lots[job].data.center;
                s.Flows.Add(new CommuteFlow(data.center.x, data.center.z, work.x, work.z, workers, hs[k].transitUse == 1));
            }
        }

        private void VisitCity(LotSweep s, LotUnit[] lots, int i, LotUnit lu, LotData data, LotState state, RCI rci, bool built, bool builtOrUpgrading)
        {
            if (rci == RCI.R)
            {
                s.ResidentialLots++;
            }

            if (s.ZoneSector >= 0 && s.ZoneError == null && rci != RCI.S && state != LotState.Provisional)
            {
                try
                {
                    AddZoneLot(s, lu, data, i);
                }
                catch (System.Exception e)
                {
                    s.ZoneError = e.GetType().Name + ": " + e.Message;   // No "Ver dónde": the cards stay as before
                }
            }

            if (built && lu.serviceType == ServiceType.Fire)
            {
                s.HasFire = true;
            }

            // Homes with residents: nature and health values.
            if (rci == RCI.R && data.residents > 0 && builtOrUpgrading)
            {
                s.Nature.Add(new NatureLot(i, data.residents, lu.realtime.parksNature, data.center.x, data.center.y, data.center.z));

                int[] subs = data.serviceSubTo;
                const int hospitalIndex = 6;   // LotUtils.UpdateResidentialServiceStats reads serviceSubTo[6]
                int hospital = subs != null && hospitalIndex < subs.Length ? subs[hospitalIndex] : -1;
                LotUnit hospitalLot = hospital >= 0 && hospital < lots.Length ? lots[hospital] : null;
                s.Homes.Add(new HomeHealthInput
                {
                    LotIndex = i,
                    Residents = data.residents,
                    X = data.center.x,
                    Y = data.center.y,
                    Z = data.center.z,
                    HealthTarget = lu.realtime.healthTarget,
                    HasHospital = hospital != -1,
                    HospitalQuality = hospitalLot != null ? hospitalLot.realtime.serviceQuality : 0f,
                    CommuteHospital = lu.realtime.commuteHospital,
                    ParksNature = lu.realtime.parksNature,
                    AirQuality = lu.realtime.airQuality,
                    Quietness = lu.realtime.quietness,
                });

                // The wealth formula of the home: an error leaves the list out of the city.
                if (s.WealthError == null)
                {
                    try
                    {
                        HomeWealthInput w = HomeWealthReader.Read(lots, i, lu, s.ToAbandon, ref s.AbandonError);
                        if (w != null)
                        {
                            s.WealthHomes.Add(w);
                        }
                    }
                    catch (System.Exception e)
                    {
                        s.WealthError = e.GetType().Name + ": " + e.Message;
                        s.WealthHomes.Clear();
                    }
                }
            }

            // Parks (ServiceType.Park, estate LEI): an error leaves the list empty. The free service types have the class LEI in the
            // game's table: a building of another mod is not a park (design 2.4).
            if (s.ParksError == null && rci == RCI.S && state != LotState.Provisional && (lu.serviceType == ServiceType.Park || lu.estate == EstateType.LEI)
                && !CityAdvisor.src.Core.Domain.ServiceRules.IsOtherMod((int)lu.serviceType))
            {
                try
                {
                    // B13: the lot's radius from its corners (bezierPoints), so a home is measured to the edge of the building.
                    float radius = 0f;
                    BezierPoint[] corners = lu.data.bezierPoints;
                    if (corners != null)
                    {
                        foreach (BezierPoint bp in corners)
                        {
                            float dx = bp.position.x - data.center.x, dz = bp.position.z - data.center.z;
                            radius = System.Math.Max(radius, (float)System.Math.Sqrt(dx * dx + dz * dz));
                        }
                    }
                    s.Parks.Add(new ParkSnapshot(i, data.center.x, data.center.y, data.center.z, built, (int)data.jobs, (int)data.workers, MonthlyCostOf(lu, false), radius));
                }
                catch (System.Exception e)
                {
                    s.ParksError = e.GetType().Name + ": " + e.Message;
                    s.Parks.Clear();
                }
            }

            // The labour market: built homes by class, built businesses by sector.
            if (built && s.JobsError == null)
            {
                try
                {
                    if (rci == RCI.R)
                    {
                        if (lu.estate == EstateType.LC) s.Low += data.residents;
                        else if (lu.estate == EstateType.MC) s.Middle += data.residents;
                        else if (lu.estate == EstateType.UC) s.Upper += data.residents;
                    }
                    else if (rci is RCI.C or RCI.I or RCI.O)
                    {
                        s.FreeJobs += System.Math.Max(0, data.jobs - data.workers);
                        int sector = SectorOf(lu.estate);
                        if (sector >= 0)
                        {
                            s.SectorJobs[sector] += data.jobs;
                        }
                    }
                }
                catch (System.Exception e)
                {
                    s.JobsError = e.GetType().Name + ": " + e.Message;
                }
            }

            // Crime, first pass: the lots that make crime, and the cells of those with low security.
            if (s.CrimeError == null && IsCrimeLot(lu))
            {
                try
                {
                    s.CrimeCandidates.Add(i);
                    if (lu.realtime.security < CrimeMath.WatchSecurity)
                    {
                        _ = s.RiskCells.Add(CrimeCell(data.center.x, data.center.z));
                    }
                }
                catch (System.Exception e)
                {
                    s.CrimeError = e.GetType().Name + ": " + e.Message;
                }
            }

            // The built lots in a grid, to find the lot of each alert icon.
            if (s.BuildGrid && built)
            {
                (int, int) key = AlertKey(data.center.x, data.center.z);
                if (!s.Grid.TryGetValue(key, out List<int> cell))
                {
                    cell = s.GridPool.Count > 0 ? s.GridPool.Pop() : new List<int>();
                    s.Grid[key] = cell;
                }
                cell.Add(i);
            }
        }

        /// <summary>
        /// Crime, second pass, over the candidates of the sweep: the values the crime formula needs (LotUtils.ComputeAreaEffect) for the lots
        /// within one cell of a lot with low security. A city without any lot at risk reads nothing. Returns true when done. An error keeps what
        /// was read and its message in <see cref="CrimeReadError"/>.
        /// </summary>
        public bool CrimeStep(LotSweep s, System.Diagnostics.Stopwatch clock, double deadlineMs)
        {
            if (s.CrimeDone || (s.Parts & SweepParts.City) == 0)
            {
                return true;
            }

            try
            {
                if (!s.CrimeStarted)
                {
                    s.CrimeStarted = true;
                    if (s.CrimeError != null)
                    {
                        CrimeReadError = s.CrimeError;
                        s.CrimeDone = true;
                        return true;
                    }

                    if (s.Count == 0 || LotManager._ == null || LotManager._.estateData == null || s.RiskCells.Count == 0)
                    {
                        s.CrimeDone = true;
                        return true;
                    }

                    s.Resilience = new Dictionary<int, float>();
                    EstateData[] estates = LotManager._.estateData;
                    int low = (int)EstateType.LC;
                    int middle = (int)EstateType.MC;
                    s.Resilience[low] = estates[low].securityResilience;
                    s.Resilience[middle] = estates[middle].securityResilience;
                }

                LotUnit[] lots = s.Lots;
                int low2 = (int)EstateType.LC;
                int middle2 = (int)EstateType.MC;
                int sinceCheck = 0;
                while (s.CrimeCursor < s.CrimeCandidates.Count)
                {
                    int i = s.CrimeCandidates[s.CrimeCursor++];
                    LotUnit lu = lots[i];
                    if (IsCrimeLot(lu) && NearRisk(s.RiskCells, lu.data.center.x, lu.data.center.z))
                    {
                        s.Crime.Add(CrimeInputOf(s, lots, i, lu));
                    }

                    if (++sinceCheck >= 64)
                    {
                        sinceCheck = 0;
                        if (clock.Elapsed.TotalMilliseconds >= deadlineMs && s.CrimeCursor < s.CrimeCandidates.Count)
                        {
                            return false;
                        }
                    }
                }

                s.CrimeClasses = new CrimeClasses(s.Resilience, low2, middle2);
                s.CrimeDone = true;
                return true;
            }
            catch (System.Exception e)
            {
                CrimeReadError = e.GetType().Name + ": " + e.Message;
                s.CrimeDone = true;
                return true;
            }
        }

        private static PlaceKind KindOf(RCI rci)
        {
            return rci switch
            {
                RCI.R => PlaceKind.Home,
                RCI.C => PlaceKind.Shop,
                RCI.O => PlaceKind.Office,
                RCI.I => PlaceKind.Industry,
                _ => PlaceKind.Building,
            };
        }

        private CrimeInput CrimeInputOf(LotSweep s, LotUnit[] lots, int i, LotUnit lu)
        {
            int estate = (int)lu.estate;
            if (!s.Resilience.TryGetValue(estate, out float resilient))
            {
                resilient = LotManager._.estateData[estate].securityResilience;
                s.Resilience[estate] = resilient;
            }

            bool home = lu.rci == RCI.R;
            int[] subs = lu.data.serviceSubTo;
            int police = SubOf(subs, ServiceType.Police);
            LotUnit policeLot = ServiceLotOf(lots, police, ServiceType.Police);
            float population = s.Population;
            return new CrimeInput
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
            };
        }

        /// <summary>
        /// After the sweep: the lot of each alert icon (found in the grid, within 30 m), the labour market from the sweep's counters,
        /// and the numbers of the lots with a land value, parking or workers alert. Reads only. Each part has its own error message.
        /// </summary>
        public void FinishAlerts(LotSweep s)
        {
            if ((s.Parts & SweepParts.City) == 0)
            {
                return;
            }

            // Spots
            List<AlertSpot> spots = new();
            AlertReadError = s.AlertListError;
            try
            {
                LotUnit[] lots = s.Lots;
                for (int n = 0; n < s.AlertCopy.Count; n++)
                {
                    (UnityEngine.Vector3 position, Alert alert) = s.AlertCopy[n];
                    int best = -1;
                    float bestDistance = AlertLotRadius * AlertLotRadius;
                    (int cx, int cz) = AlertKey(position.x, position.z);
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (!s.Grid.TryGetValue((cx + dx, cz + dz), out List<int> cell))
                            {
                                continue;
                            }

                            for (int c = 0; c < cell.Count; c++)
                            {
                                int index = cell[c];
                                LotUnit candidate = lots[index];
                                if (candidate == null || candidate.data == null)
                                {
                                    continue;
                                }

                                float ex = candidate.data.center.x - position.x;
                                float ez = candidate.data.center.z - position.z;
                                float d = (ex * ex) + (ez * ez);
                                if (d < bestDistance)
                                {
                                    bestDistance = d;
                                    best = index;
                                }
                            }
                        }
                    }
                    spots.Add(new AlertSpot((GameAlert)(int)alert, best, position.x, position.y, position.z)
                    {
                        Kind = best >= 0 ? KindOf(lots[best].rci) : PlaceKind.Building,
                    });
                }
            }
            catch (System.Exception e)
            {
                AlertReadError = "alerts: " + e.GetType().Name + ": " + e.Message;
                spots.Clear();
            }
            s.Spots = spots;
            alertSpots = spots;

            // Jobs
            s.Jobs = BuildJobs(s);

            // Numbers of the lots with an alert about land value, parking or workers.
            List<AlertLot> alertLots = new();
            try
            {
                LotUnit[] lots = s.Lots;
                HashSet<int> done = new();
                foreach (AlertSpot spot in spots)
                {
                    if (spot.LotIndex < 0 || !done.Add(spot.LotIndex)
                        || spot.Alert is not (GameAlert.LandValue or GameAlert.Parking or GameAlert.NoWorkforce or GameAlert.NoWorkforceWarning))
                    {
                        continue;
                    }

                    LotUnit lu = lots[spot.LotIndex];
                    if (lu == null || lu.data == null)
                    {
                        continue;
                    }

                    alertLots.Add(new AlertLot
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
                        AgeMonths = World._ != null ? World._.totalMonths - lu.data.builtMonth : null,
                        CanDraw = CanDrawParking(lu),
                    });
                }
            }
            catch (System.Exception e)
            {
                AlertReadError = "lots of alerts: " + e.GetType().Name + ": " + e.Message;
                alertLots.Clear();
            }
            s.AlertLots = alertLots;
        }

        /// <summary>
        /// 2.7.0 H: a house (residential with fewer than 2 real floors) and a lot with an underground garage cannot take a drawn parking.
        /// A read that fails says false: the advice then names no buttons.
        /// </summary>
        private static bool CanDrawParking(LotUnit lu)
        {
            try
            {
                var estate = (EstateType)lu.data.estate;
                bool house = (estate == EstateType.LC || estate == EstateType.MC || estate == EstateType.UC) && lu.data.floorsReal < 2;
                return !house && !lu.RequireUndergroundParking();
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>The labour market: the unemployed, the free jobs of businesses, the demand and tax of the six sectors and the people of the three classes. Null on any error.</summary>
        private JobsSnapshot BuildJobs(LotSweep s)
        {
            try
            {
                World world = World._;
                if (s.Count == 0 || world == null || world.estateManager == null)
                {
                    return null;
                }

                if (s.JobsError != null)
                {
                    AlertReadError = "jobs: " + s.JobsError;
                    return null;
                }

                EstateManager estates = world.estateManager;
                List<SectorJobs> list = new();
                for (int k = 0; k < Sectors.Length; k++)
                {
                    Estate data = estates.Get(Sectors[k]);
                    list.Add(new SectorJobs(k, data.demand, data.taxRate, s.SectorJobs[k], CityOverviewReader.InvestmentOf(Sectors[k]), CityOverviewReader.RateWithLandOf(data)));
                }

                int workforce = (int)world.activeWorkforce;
                int jobless = (int)world.unemployedWorkforce;
                float demand = estates.Get(EstateType.LC).demand + estates.Get(EstateType.MC).demand + estates.Get(EstateType.UC).demand;
                return new JobsSnapshot
                {
                    Workforce = workforce,
                    Jobless = jobless,
                    Rate = workforce > 0 ? 100f * jobless / workforce : 0f,
                    ShownRate = world.economy != null ? world.economy.unemployment : 0f,
                    ShownRateKnown = CityAdvisor.src.Core.City.CityOverview.ValuesReady(World._ != null ? World.godLoopPasses : (int?)null, World.cityWarmingUp),   // B10
                    FreeBusinessJobs = s.FreeJobs,
                    Sectors = list,
                    ResidentialDemand = (int)demand,
                    LC = s.Low,
                    MC = s.Middle,
                    UC = s.Upper,
                };
            }
            catch (System.Exception e)
            {
                AlertReadError = "jobs: " + e.GetType().Name + ": " + e.Message;
                return null;
            }
        }

        /// <summary>2.6.0 D: the game's parks (ParkReader). Empty on a read error: the list then shows none, and nothing else changes.</summary>
        private static IReadOnlyList<CityAdvisor.src.Core.Nature.ParkFacts> ReadGameParks()
        {
            try
            {
                List<CityAdvisor.src.Core.Nature.ParkFacts> parks = ParkReader.Read(out string error);
                return error == null && parks != null ? parks : new List<CityAdvisor.src.Core.Nature.ParkFacts>();
            }
            catch (System.Exception)
            {
                return new List<CityAdvisor.src.Core.Nature.ParkFacts>();
            }
        }

        /// <summary>The city from the singletons of the game and the counters of a finished sweep that had <see cref="SweepParts.City"/>.</summary>
        public CityState BuildCity(LotSweep s, CityOverview overview)
        {
            MainInterface ui = MainInterface._;
            TrafficManager traffic = TrafficManager._;
            WealthReadError = s.WealthError;
            AbandonReadError = s.AbandonError;
            ZoneReadError = s.ZoneError;
            return new CityState
            {
                IsBankrupt = Budget._ != null && Budget._.IsBankrupt(),
                HasFireBuildings = s.HasFire,
                Population = CityAdvisor.src.Core.Planning.CityStage.PopulationOf(World._ != null ? World._.population : (int?)null, s.Homes),
                PopulationChange30 = PopulationChange(),
                MonthlyCashFlow = Budget._ != null ? (float)Budget._.monthlyCashFlow : (float?)null,
                PowerLoad = ui != null ? ui.powerLoad : 0f,
                WaterLoad = ui != null ? ui.waterLoad : 0f,
                WasteLoad = ui != null ? ui.wasteLoad : 0f,
                LinesBusesNeeded = traffic != null ? traffic.linesBusesNeeded : 0,
                DepotBuses = traffic != null ? traffic.depotBuses : 0,
                Nature = NatureSummary.Of(s.Nature),
                Homes = s.Homes,
                GameParks = ReadGameParks(),
                WealthHomes = s.WealthError == null ? s.WealthHomes : null,
                GameAlerts = ui != null && ui.alertCounts != null ? (int[])ui.alertCounts.Clone() : new int[0],
                NetworkUse = ReadNetworkUse(),
                ResidentialLots = s.ResidentialLots,
                Crime = s.Crime,
                CrimeClasses = s.CrimeClasses,
                AlertSpots = s.Spots,
                Jobs = s.Jobs,
                Zone = s.ZoneSector < 0 || s.ZoneError != null ? null : new CityAdvisor.src.Core.Zoning.ZoneFacts
                {
                    Sector = s.ZoneSector, Lots = s.ZoneLots, EmptyLots = s.ZoneEmpty, Causes = s.ZoneCauses,
                },
                AlertLots = s.AlertLots,
                Overview = overview,
                Parks = s.Parks,
            };
        }

        /// <summary>One whole sweep with no time limit, for the synchronous readers.</summary>
        private LotSweep SweepAll(SweepParts parts)
        {
            LotSweep s = BeginSweep(parts);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            while (!Sweep(s, clock, double.MaxValue))
            {
            }
            while (!CrimeStep(s, clock, double.MaxValue))
            {
            }
            FinishAlerts(s);
            return s;
        }

        /// <summary>The city and its lots, read at once (all the frames of a <see cref="ScanJob"/> in one call).</summary>
        public CityState ReadCity()
        {
            LotSweep s = SweepAll(SweepParts.City);
            return BuildCity(s, CityOverviewReader.Read());
        }

        /// <summary>Copies every service lot. Uses the same filter as the game's own building inspector.</summary>
        public IReadOnlyList<BuildingSnapshot> ReadBuildings()
        {
            return SweepAll(SweepParts.Buildings).Buildings;
        }

        /// <summary>
        /// Copies the service needs of every residential and business lot that is built or upgrading.
        /// Lots without any need are skipped. A new list each call.
        /// </summary>
        public IReadOnlyList<LotNeedSnapshot> ReadLotNeeds()
        {
            return SweepAll(SweepParts.Needs).Needs;
        }
    }
}
