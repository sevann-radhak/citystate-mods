using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Game.Transit;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace CityAdvisor.src.Game
{
    /// <summary>What one <see cref="ScanJob"/> read from the game. All of it is plain data, ready for the worker thread.</summary>
    public sealed class ScanResult
    {
        public CityState City { get; init; }

        public List<BuildingSnapshot> Buildings { get; init; }

        /// <summary>Design 2.4: the service buildings of other mods. Listed, never scored.</summary>
        public List<OtherModBuilding> OtherBuildings { get; init; }

        /// <summary>2.1.0: the private schools of the base game. Listed, never scored.</summary>
        public List<CityAdvisor.src.Core.Domain.PrivateSchool> PrivateSchools { get; init; }

        /// <summary>A new list for each scan, never changed after the hand-off (the planners index it once).</summary>
        public List<LotNeedSnapshot> LotNeeds { get; init; }

        /// <summary>Residents and jobs of the lots, for the bus coverage advice.</summary>
        public List<LotPoint> Points { get; init; }

        /// <summary>1.4.2 B6: the trips to work of the households.</summary>
        public List<CommuteFlow> Flows { get; init; }

        public IReadOnlyDictionary<CoverageService, ServiceNumbers> Services { get; init; }

        public IReadOnlyList<TransitLine> TransitLines { get; init; }

        /// <summary>1.7.0 A2: a line's read failed: its lines are the kept ones of the last analysis. The host must not read them as new.</summary>
        public bool TransitUnread { get; init; }

        /// <summary>1.5.0 P5: the game's lane graph (a copy, see LaneGraphReader). Null when not read.</summary>
        public LaneGraph Lanes { get; init; }

        public IReadOnlyList<RoadSnapshot> Roads { get; init; }

        public int CongestionPasses { get; init; }

        public float ReachMeters { get; init; }

        public float MaxWalkingMeters { get; init; }

        public float WageIndex { get; init; }

        /// <summary>The nature sources, when they were asked for. Null otherwise.</summary>
        public IReadOnlyList<NatureSource> NatureSources { get; init; }

        /// <summary>A lot was built or removed while the job ran: the host scans again.</summary>
        public bool LotsChanged { get; init; }

        /// <summary>Frames the read took, the time of all of them and of the longest one.</summary>
        public int Frames { get; init; }

        public double TotalMs { get; init; }

        public double MaxFrameMs { get; init; }

        public string RoadError { get; init; }
    }

    /// <summary>
    /// Reads the game for one scan over several frames (design 1.5). Each call to <see cref="Step"/> works until its time budget
    /// is used and returns; the next frame goes on. Everything happens on the main thread: lots are Unity objects. The stages: Begin
    /// (the singletons, one step each), Sweep (one visit per lot, resumable by a cursor), Crime (the second pass over the saved
    /// candidates), Finish (alerts, nature sources and the result). The job walks the array of lots it captured at its start; when the
    /// game builds or removes a lot meanwhile, the lots removed are dropped from the lists and the result says <see cref="ScanResult.LotsChanged"/>.
    /// </summary>
    public sealed class ScanJob
    {
        private enum Stage
        {
            Idle,
            Begin,
            Sweep,
            Crime,
            Finish,
            Done,
        }

        private const int BeginSteps = 5;

        private readonly GameReader reader;
        private readonly Func<IReadOnlyList<TransitLine>> readTransit;
        private readonly Func<IReadOnlyList<TransitLine>, LaneGraph> readLanes;   // 1.5.0 P5: null when the graph is not read
        private LaneGraph lanes;
        private readonly Func<IReadOnlyList<RoadSnapshot>> readRoads;
        private readonly Func<bool> transitUnread;   // 1.7.0 A2: true when the last transit read had a failed line
        private readonly Stopwatch clock = new();
        private readonly HashSet<int> removed = new();

        private LotSweep sweep;       // Reused between scans: its scratch memory is kept
        private Stage stage = Stage.Idle;
        private int step;
        private bool readNature;
        private LotUnit[] capturedLots;
        private int epoch;
        private int startEpoch;

        private Core.City.CityOverview overview;
        private IReadOnlyDictionary<CoverageService, ServiceNumbers> services;
        private IReadOnlyList<TransitLine> lines;
        private IReadOnlyList<RoadSnapshot> roads;
        private int passes;
        private float reach, maxWalking, wage;
        private string roadError;

        private int frames;
        private double totalMs, maxFrameMs;

        private ScanResult result;

        public ScanJob(GameReader reader, Func<IReadOnlyList<TransitLine>> readTransit, Func<IReadOnlyList<RoadSnapshot>> readRoads,
            Func<IReadOnlyList<TransitLine>, LaneGraph> readLanes = null, Func<bool> transitUnread = null)
        {
            this.reader = reader;
            this.readTransit = readTransit;
            this.transitUnread = transitUnread;
            this.readLanes = readLanes;
            this.readRoads = readRoads;
        }

        public bool IsRunning => stage != Stage.Idle && stage != Stage.Done;

        /// <summary>The finished result. It is handed over once.</summary>
        public ScanResult TakeResult()
        {
            ScanResult r = result;
            result = null;
            if (stage == Stage.Done)
            {
                stage = Stage.Idle;
            }
            return r;
        }

        /// <summary>The game built a lot (SGModAPI.LotBuilt). Only the count matters: the result tells the host to read again.</summary>
        public void NoteLotBuilt()
        {
            epoch++;
        }

        /// <summary>The game is about to remove a lot (SGModAPI.LotRemoved): its index is dropped from the lists of the running job.</summary>
        public void NoteLotRemoved(int lotIndex)
        {
            epoch++;
            if (IsRunning && lotIndex >= 0)
            {
                _ = removed.Add(lotIndex);
            }
        }

        public void Start(bool withNatureSources)
        {
            readNature = withNatureSources;
            stage = Stage.Begin;
            step = 0;
            frames = 0;
            totalMs = 0d;
            maxFrameMs = 0d;
            startEpoch = epoch;
            removed.Clear();
            result = null;
            overview = null;
            services = null;
            lines = null;
            roads = null;
            roadError = null;
            capturedLots = null;
        }

        /// <summary>Stops a running job (the city unloads or loads). Nothing is delivered.</summary>
        public void Abort()
        {
            stage = Stage.Idle;
            result = null;
            sweep = null;   // Its lists may belong to a city that is gone
            overview = null;
            services = null;
            lines = null;
            roads = null;
            removed.Clear();
        }

        /// <summary>
        /// Works for about <paramref name="budgetMs"/> milliseconds. Returns true when the result is ready (<see cref="TakeResult"/>).
        /// Every call does at least one unit of work, so the job always advances. An error stops the job and is thrown to the caller.
        /// </summary>
        public bool Step(double budgetMs)
        {
            if (!IsRunning)
            {
                return stage == Stage.Done;
            }

            clock.Restart();
            try
            {
                bool done = Run(budgetMs);
                double ms = clock.Elapsed.TotalMilliseconds;
                frames++;
                totalMs += ms;
                maxFrameMs = Math.Max(maxFrameMs, ms);
                if (done)
                {
                    result = Complete();
                    stage = Stage.Done;
                }
                return done;
            }
            catch (Exception)
            {
                stage = Stage.Idle;
                result = null;
                throw;
            }
        }

        private bool Run(double budgetMs)
        {
            while (true)
            {
                switch (stage)
                {
                    case Stage.Begin:
                        BeginStep();
                        if (++step >= BeginSteps)
                        {
                            stage = Stage.Sweep;
                        }
                        break;

                    case Stage.Sweep:
                        if (!reader.Sweep(sweep, clock, budgetMs))
                        {
                            return false;
                        }
                        stage = Stage.Crime;
                        break;

                    case Stage.Crime:
                        if (!reader.CrimeStep(sweep, clock, budgetMs))
                        {
                            return false;
                        }
                        stage = Stage.Finish;
                        break;

                    case Stage.Finish:
                        return true;

                    default:
                        return false;
                }

                if (clock.Elapsed.TotalMilliseconds >= budgetMs)
                {
                    return false;
                }
            }
        }

        private void BeginStep()
        {
            switch (step)
            {
                case 0:
                    capturedLots = LotManager.lots;
                    sweep = reader.BeginSweep(SweepParts.All, sweep);
                    break;
                case 1:
                    overview = CityOverviewReader.Read();
                    break;
                case 2:
                    services = GameAdvice.Read();
                    break;
                case 3:
                    lines = readTransit();
                    lanes = readLanes?.Invoke(lines);
                    break;
                default:
                    ReadRoadData();
                    break;
            }
        }

        private void ReadRoadData()
        {
            try
            {
                roads = readRoads();
            }
            catch (Exception e)
            {
                roads = Array.Empty<RoadSnapshot>();
                roadError = e.GetType().Name + ": " + e.Message;
            }
            passes = RoadReader.CongestionPassesSinceLoad;
            reach = RoadReader.BusStopWalkingReach;
            maxWalking = RoadReader.MaxWalkingDistance;
            wage = RoadReader.WageIndex;
        }

        /// <summary>The last stage: alerts, nature sources, the lots removed meanwhile, and the result. One frame.</summary>
        private ScanResult Complete()
        {
            reader.FinishAlerts(sweep);
            if (removed.Count > 0)
            {
                _ = sweep.Buildings.RemoveAll(b => removed.Contains(b.LotIndex));
                _ = sweep.OtherBuildings.RemoveAll(b => removed.Contains(b.LotIndex));
                _ = sweep.PrivateSchools.RemoveAll(b => removed.Contains(b.LotIndex));
                _ = sweep.Needs.RemoveAll(n => removed.Contains(n.LotIndex));
                _ = sweep.Homes.RemoveAll(h => removed.Contains(h.LotIndex));
                _ = sweep.Nature.RemoveAll(n => removed.Contains(n.LotIndex));
                _ = sweep.Crime.RemoveAll(c => removed.Contains(c.LotIndex));
            }

            CityState city = reader.BuildCity(sweep, overview);
            IReadOnlyList<NatureSource> nature = readNature ? CityAdvisor.src.Core.Analysis.NatureLayer.Merge(reader.ReadNatureSources()) : null;
            bool changed = epoch != startEpoch || !ReferenceEquals(LotManager.lots, capturedLots);

            // The next sweep gets fresh lists; only the scratch memory of this one is kept.
            return new ScanResult
            {
                City = city,
                Buildings = sweep.Buildings,
                OtherBuildings = sweep.OtherBuildings,
                PrivateSchools = sweep.PrivateSchools,
                LotNeeds = sweep.Needs,
                Points = sweep.Points,
                Flows = sweep.Flows,
                Services = services,
                TransitLines = lines ?? Array.Empty<TransitLine>(),
                TransitUnread = transitUnread?.Invoke() ?? false,
                Lanes = lanes,
                Roads = roads ?? Array.Empty<RoadSnapshot>(),
                CongestionPasses = passes,
                ReachMeters = reach,
                MaxWalkingMeters = maxWalking,
                WageIndex = wage,
                NatureSources = nature,
                LotsChanged = changed,
                Frames = frames + 1,
                TotalMs = totalMs + clock.Elapsed.TotalMilliseconds,
                MaxFrameMs = Math.Max(maxFrameMs, clock.Elapsed.TotalMilliseconds),
                RoadError = roadError,
            };
        }
    }
}
