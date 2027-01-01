using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// Bus line advice, phase A (design 1.2.1, section 5): jammed streets (A1), health of each line (A2), coverage of
    /// homes and jobs (A3) and the distance between stops (A4). Pure and stateless: the state goes in and out through
    /// <see cref="TransitAdviceInput.State"/> and <see cref="TransitAdviceResult.State"/>, so it can run on a worker thread.
    /// The advice only diagnoses. It never says to remove buses.
    /// </summary>
    public static class TransitAdvisor
    {
        // ---- A1 jammed streets ----

        /// <summary>The congestion of the game is reliable from this pass.</summary>
        public const int MinCongestionPasses = 20;

        /// <summary>Weight of a new reading in the smoothed flow of a road, per scan.</summary>
        public const float FlowSmoothing = 0.3f;

        /// <summary>A road shorter than this (m) is not a candidate.</summary>
        public const float MinRoadMeters = 30f;

        /// <summary>A smoothed flow below this is a jam: Info.</summary>
        public const float JamInfoFlow = 0.5f;

        /// <summary>A smoothed flow below this is a bad jam: Warning.</summary>
        public const float JamWarningFlow = 0.35f;

        /// <summary>Streets in the list of the card.</summary>
        public const int MaxJamRoads = 5;

        /// <summary>A line runs on a road when the road is at most this far (m) from the route.</summary>
        public const float RoadOnLineMeters = 15f;

        private const int MaxRoadsMatchedToLine = 40;

        // ---- A2 line health ----

        /// <summary>Scans a line must stay unchanged before its cards: the game's numbers need two passes after a change.</summary>
        public const int StableScans = 2;

        /// <summary>A line needs at least this many buses for the riders card.</summary>
        public const int MinBusesForRiders = 5;

        /// <summary>Riders per bus below this: Warning.</summary>
        public const float RidersPerBusWarning = 3f;

        /// <summary>Riders per bus below this: Info.</summary>
        public const float RidersPerBusInfo = 8f;

        /// <summary>The game's own metres of line per bus (optimalVehicles = length / 357). Shown in the text.</summary>
        public const float MetersPerBus = 357f;

        /// <summary>Line speed (1 = free) below this: Warning.</summary>
        public const float LineSpeedWarning = 0.6f;

        /// <summary>Developer log: the last detour search of each line, by line number.</summary>
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> DetourReports = new();

        /// <summary>Line speed (1 = free) below this: Info.</summary>
        public const float LineSpeedInfo = 0.8f;

        /// <summary>1.8.0: a line must be slow this many seconds of game time before its card shows.</summary>
        public const double SlowHoldSeconds = 180.0;

        /// <summary>1.8.0: the speed must rise this far above the limit before the slow time restarts.</summary>
        public const double SlowClearMargin = 0.05;

        /// <summary>1.5.0 P4: the bus lane corridor card needs a plan that raises some line by at least this (share of free speed, 0.10 = 10 points).</summary>
        public const double CorridorMinRaise = 0.10;

        // ---- A3 coverage ----

        /// <summary>The game's default reach, used when the host gives none.</summary>
        public const float DefaultReachMeters = 400f;

        /// <summary>The group with no stop needs at least this many residents for a card.</summary>
        public const int MinClusterResidents = 200;

        /// <summary>The "here" group of the coverage card: the cells with no stop within this many metres of the densest one.</summary>
        public const float LocalAreaMeters = 1000f;

        /// <summary>Share of all residents with no stop above which the card is a Warning.</summary>
        public const float UncoveredShareWarning = 0.30f;

        /// <summary>A stop with fewer residents than this and fewer jobs than <see cref="EmptyStopMinJobs"/> in reach is almost unused.</summary>
        public const int EmptyStopMinResidents = 50;

        public const int EmptyStopMinJobs = 50;

        /// <summary>Most "almost unused" stop cards in one scan.</summary>
        public const int MaxEmptyStopCards = 3;

        // ---- A4 stop distance ----

        /// <summary>Stops closer than this share of the reach are too close.</summary>
        public const float CloseReachFactor = 0.5f;

        /// <summary>Stops further than this many reaches are too far apart, when homes or jobs lie between.</summary>
        public const float FarReachFactor = 2f;

        /// <summary>Residents or jobs at the middle of a long gap (within reach) for the card.</summary>
        public const int FarGapMinPeople = 100;

        /// <summary>Two stops of a line closer than this (m) along the route are one stop.</summary>
        public const float SameStopMeters = 3f;

        /// <summary>A stop of the other way is at least this many reaches along the route from the stop, and within reach on the ground.</summary>
        public const float ReturnArcFactor = 3f;

        /// <summary>A stop projects on the route only when it is at most this far (m) from it.</summary>
        public const float StopOnRouteMeters = 60f;

        /// <summary>The game's monthly upkeep of one bus stop, before the wage index.</summary>
        public const float StopMonthlyCost = 40f;

        private const string Domain = "transit|" + nameof(TransitMode.Bus) + "|";

        /// <summary>Id of the "jammed streets" card. The host draws the streets while its place button is on.</summary>
        public const string JamCardId = Domain + "jam";

        /// <summary>1.5.0 P4: id of the "bus lane corridor" card. The host marks its streets with the card's button.</summary>
        public const string CorridorCardId = Domain + "corridor";

        /// <summary>Id of the "homes with no stop" card. The host marks the homes while its place button is on.</summary>
        public const string CoverageCardId = Domain + "coverage";

        /// <summary>Runs every rule once. Never throws for empty or partial input.</summary>
        public static TransitAdviceResult Evaluate(TransitAdviceInput input)
        {
            input ??= new TransitAdviceInput();
            IReadOnlyList<RoadSnapshot> roads = input.Roads ?? Array.Empty<RoadSnapshot>();
            IReadOnlyList<TransitLine> lines = (input.Lines ?? Array.Empty<TransitLine>()).Where(l => l != null).ToList();
            IReadOnlyList<LotPoint> lots = input.Lots ?? Array.Empty<LotPoint>();
            TransitAdviceState previous = input.State ?? TransitAdviceState.Empty;
            float reach = input.ReachMeters > 0f ? input.ReachMeters : DefaultReachMeters;
            float stopCost = StopMonthlyCost * (input.WageIndex > 0f ? input.WageIndex : 1f);

            List<Advice> cards = new();
            Dictionary<string, List<CongestedRoad>> lossRoads = new();   // 1.5.0 P3: the streets of each slow line card, by card id
            List<LineDetour> detours = new();                              // 1.5.0 P5: the detours found, for the log

            // Line change state first: A2 and A4 wait for settled lines.
            Dictionary<int, LineMemory> lineState = UpdateLines(lines, previous, input);
            double gameNow = input.GameSeconds;
            HashSet<int> waiting = WaitingLines(lines, lineState, gameNow);   // 1.8.0: slow, but not yet for long enough
            HashSet<int> settled = new(lineState.Where(p => p.Value.ScansSinceChange >= StableScans).Select(p => p.Key));

            // A1
            Dictionary<int, float> ema = UpdateFlow(roads, previous, input.CongestionPasses);
            List<Jam> jams = input.CongestionPasses >= MinCongestionPasses ? FindJams(roads, ema) : new List<Jam>();
            List<CongestedRoad> congested = new();
            if (jams.Count > 0)
            {
                congested = JamCard(jams, lines, cards);
            }

            // A2. 1.6.0 §1.9.2 rule 8: the cards that judge the game's measured traffic wait for MinCongestionPasses. The frozen card does not.
            bool measured = input.CongestionPasses >= MinCongestionPasses;
            foreach (TransitLine line in lines)
            {
                if (line.Stats == null || !settled.Contains(line.Id))
                {
                    continue;
                }
                RidersCard(line, stopCost, cards);
                FrozenCard(line, roads, cards, lossRoads);   // 1.6.0 §1.9.2 rule 1
                if (!measured)
                {
                    continue;
                }
                SlowCard(line, jams, cards, roads, lossRoads, input.LaneToolName, MemoryOf(lineState, line.Id), gameNow);
                MissedLaneCard(line, roads, cards, lossRoads, input.LaneToolName, input.RoadMenuName, input.BusListName);   // 1.5.0: a bus lane the line cannot use
                if (input.Lanes != null && line.Stats.Speed > 0f && line.Stats.Speed < LineSpeedWarning && !waiting.Contains(line.Number))
                {
                    DetourCard(line, input.Lanes, roads, cards, lossRoads, detours, input.RoadMenuName, input.BusListName);   // 1.5.0 P5
                }
            }
            IReadOnlyList<int> corridorLines = Array.Empty<int>();
            if (measured)
            {
                corridorLines = CorridorCard(lines, settled, roads, cards, lossRoads, input.LaneToolName, waiting);   // 1.5.0 P4: after the slow lines
                WithoutCorridor(cards, corridorLines, lossRoads);
            }

            // A3
            List<int> uncovered = new();
            int uncoveredResidents = 0;
            int uncoveredJobs = 0;
            IReadOnlyList<SuggestedStop> suggested = Array.Empty<SuggestedStop>();
            StopPlan stopPlan = StopPlan.Empty;
            if (lots.Count > 0 && (lines.Count > 0 || input.Population >= input.PopulationThreshold))
            {
                Coverage(lines, lots, roads, reach, stopCost, cards, uncovered, out uncoveredResidents, out uncoveredJobs, out suggested, out stopPlan);
            }

            // A4. 1.4.1 B3: a gap counts only the people with no stop of any line in reach; people a stop already serves cannot be
            // the reason for one more stop (a loop line passes them on the way back).
            IReadOnlyList<LotPoint> unserved = null;
            foreach (TransitLine line in lines)
            {
                if (!settled.Contains(line.Id))
                {
                    continue;
                }
                unserved ??= Unserved(lines, lots, reach);
                StopDistanceCards(line, roads, unserved, reach, stopCost, cards);
            }

            return new TransitAdviceResult
            {
                Cards = cards,
                State = new TransitAdviceState(ema, lineState, true),
                CongestedRoads = congested,
                LossRoads = lossRoads.ToDictionary(p => p.Key, p => (IReadOnlyList<CongestedRoad>)p.Value),
                Detours = detours,
                CorridorLines = corridorLines,
                UncoveredHomeLots = uncovered,
                UncoveredResidents = uncoveredResidents,
                UncoveredJobs = uncoveredJobs,
                SuggestedStops = suggested,
                StopPlan = stopPlan,
                SettlingLines = lines.Where(l => !settled.Contains(l.Id)).Select(l => l.Id).ToList(),   // 1.6.0 §1.4
            };
        }

        /// <summary>Every key of the cards, for the language files.</summary>
        public static IEnumerable<string> Keys => BusAdviceKeys.Keys;

        /// <summary>
        /// 1.4.1 B5: with no bus depot no bus runs, and the game says it only inside its line window. The coverage card then
        /// starts with "build a bus depot first".
        /// </summary>
        public static IReadOnlyList<Advice> WithDepotFirst(IReadOnlyList<Advice> cards, bool hasDepot)
        {
            if (hasDepot || cards == null)
            {
                return cards;
            }
            return cards.Select(c =>
            {
                if (c.Id != CoverageCardId)
                {
                    return c;
                }
                List<TextRef> steps = new() { new TextRef(BusAdviceKeys.DepotFirst) };
                if (c.FixFirst != null)
                {
                    steps.AddRange(c.FixFirst);
                }
                return c with { FixFirst = steps };
            }).ToList();
        }

        /// <summary>The lots with people and no stop of any line within reach.</summary>
        private static IReadOnlyList<LotPoint> Unserved(IReadOnlyList<TransitLine> lines, IReadOnlyList<LotPoint> lots, float reach)
        {
            PointGrid stops = new(StopPlaces.Of(lines).Select(p => new MapPoint(p.X, p.Y, p.Z)), reach);
            return lots.Where(l => (l.Residents > 0 || l.Jobs > 0) && !stops.AnyWithin(l.X, l.Z, reach)).ToList();
        }

        // ================= state =================

        private static Dictionary<int, LineMemory> UpdateLines(IReadOnlyList<TransitLine> lines, TransitAdviceState previous, TransitAdviceInput input)
        {
            Dictionary<int, LineMemory> next = new();
            bool timed = input.CongestionPasses >= MinCongestionPasses && !double.IsNaN(input.GameSeconds);
            foreach (TransitLine line in lines)
            {
                string key = line.ShapeKey + ":" + (line.Stats != null ? Rounding.Whole(line.Stats.LengthMeters) + ":" + line.Stats.Stops : "-");
                if (previous.Lines.TryGetValue(line.Id, out LineMemory old))
                {
                    next[line.Id] = old.Key == key
                        ? new LineMemory(key, Math.Min(old.ScansSinceChange + 1, 1000), old.SpeedRead, old.SlowSince, old.VerySlowSince)
                        : new LineMemory(key, 0);
                }
                else
                {
                    // At the first scan the lines are old (a loaded city). Later, a line that appears is new.
                    next[line.Id] = new LineMemory(key, previous.Started ? 0 : StableScans);
                }

                // 1.8.0: the slow time of the line, in game seconds.
                double speed = SpeedOf(line);
                if (timed && speed > 0.0)
                {
                    LineMemory m = next[line.Id];
                    next[line.Id] = m with
                    {
                        SpeedRead = true,
                        SlowSince = Since(m.SlowSince, m.SpeedRead, speed, LineSpeedInfo, input.GameSeconds),
                        VerySlowSince = Since(m.VerySlowSince, m.SpeedRead, speed, LineSpeedWarning, input.GameSeconds),
                    };
                }
            }
            return next;
        }

        /// <summary>1.8.0: the speed of a line the card judges (live when the route was read). 0 when there is no reading.</summary>
        private static double SpeedOf(TransitLine line)
        {
            if (line.Stats == null || line.Stats.Speed <= 0f)
            {
                return 0.0;
            }

            return line.Loss != null && line.Loss.RealTime > 0.0 ? line.Loss.LiveSpeed : line.Stats.Speed;
        }

        /// <summary>
        /// 1.8.0: the game time when the line became slow. It stays while the speed is low, and clears only 5 points above
        /// the limit. A first read that is already slow counts as slow since before the load.
        /// </summary>
        private static double Since(double old, bool read, double speed, double limit, double now)
        {
            if (speed < limit)
            {
                return !double.IsNaN(old) ? old : read ? now : double.NegativeInfinity;
            }

            return speed >= limit + SlowClearMargin ? double.NaN : old;
        }

        /// <summary>1.8.0: true when the line has been slow for <see cref="SlowHoldSeconds"/>. Always true with no game clock.</summary>
        private static bool Held(double since, double now)
        {
            return double.IsNaN(now) || (!double.IsNaN(since) && now - since >= SlowHoldSeconds);
        }

        private static LineMemory MemoryOf(Dictionary<int, LineMemory> state, int lineId)
        {
            return state.TryGetValue(lineId, out LineMemory m) ? m : new LineMemory(string.Empty, 0);
        }

        /// <summary>1.8.0: the line numbers that are slow, but not yet for long enough: no card, no detour, no corridor yet.</summary>
        private static HashSet<int> WaitingLines(IReadOnlyList<TransitLine> lines, Dictionary<int, LineMemory> state, double now)
        {
            HashSet<int> waiting = new();
            foreach (TransitLine line in lines)
            {
                double speed = SpeedOf(line);
                if (speed > 0.0 && speed < LineSpeedWarning && !Held(MemoryOf(state, line.Id).VerySlowSince, now))
                {
                    _ = waiting.Add(line.Number);
                }
            }
            return waiting;
        }

        private static Dictionary<int, float> UpdateFlow(IReadOnlyList<RoadSnapshot> roads, TransitAdviceState previous, int passes)
        {
            Dictionary<int, float> next = new();
            if (passes < MinCongestionPasses)
            {
                // The readings are not reliable yet: keep what we have.
                foreach (KeyValuePair<int, float> pair in previous.FlowAverage)
                {
                    next[pair.Key] = pair.Value;
                }
                return next;
            }

            foreach (RoadSnapshot road in roads)
            {
                if (road == null || road.LengthMeters < MinRoadMeters)
                {
                    continue;
                }
                float flow = Math.Max(0f, Math.Min(1f, road.Flow));
                next[road.Index] = previous.FlowAverage.TryGetValue(road.Index, out float old)
                    ? old + (FlowSmoothing * (flow - old))
                    : flow;
            }
            return next;
        }

        // ================= A1 =================

        private sealed record Jam(RoadSnapshot Road, float Flow, float Score);

        private static List<Jam> FindJams(IReadOnlyList<RoadSnapshot> roads, Dictionary<int, float> ema)
        {
            List<Jam> jams = new();
            foreach (RoadSnapshot road in roads)
            {
                if (road == null || road.LengthMeters < MinRoadMeters || !ema.TryGetValue(road.Index, out float flow) || flow >= JamInfoFlow)
                {
                    continue;
                }
                jams.Add(new Jam(road, flow, (1f - flow) * road.LengthMeters));
            }
            return jams.OrderByDescending(j => j.Score).ThenByDescending(j => j.Road.Volume).ThenBy(j => j.Road.Index).ToList();
        }

        private static List<CongestedRoad> JamCard(List<Jam> jams, IReadOnlyList<TransitLine> lines, List<Advice> cards)
        {
            List<Jam> top = jams.Take(MaxJamRoads).ToList();
            List<StepLine> steps = new();
            List<CongestedRoad> roads = new();
            List<MapTarget> places = new();
            List<Severity> levels = new();
            foreach (Jam jam in top)
            {
                TransitLine onLine = lines.FirstOrDefault(l => RunsOn(l, jam.Road));
                Severity level = jam.Flow < JamWarningFlow ? Severity.Warning : Severity.Info;
                TextRef item = new(jam.Road.OneWay ? BusAdviceKeys.JamItemOneWay : BusAdviceKeys.JamItemTwoWay,
                    Rounding.Whole(jam.Flow * 100f), Rounding.Whole(jam.Road.LengthMeters), jam.Road.CarLanes);
                steps.Add(new StepLine(item, onLine != null ? new TextRef(BusAdviceKeys.JamItemLine, onLine.Number) : null));
                roads.Add(new CongestedRoad(jam.Road.Index, new[] { jam.Road.Start, jam.Road.Mid, jam.Road.End }, level, jam.Flow, onLine?.Number ?? 0));
                places.Add(new MapTarget(jam.Road.Mid.X, jam.Road.Mid.Y, jam.Road.Mid.Z));
                levels.Add(level);
            }

            Severity worst = levels.Contains(Severity.Warning) ? Severity.Warning : Severity.Info;
            cards.Add(new Advice
            {
                Id = Domain + "jam",
                Domain = AdviceDomain.Transit,
                Severity = worst,
                TitleKey = BusAdviceKeys.JamTitle,
                CauseKey = BusAdviceKeys.JamCause,
                FixKey = BusAdviceKeys.JamFix,
                Args = new object[] { top.Count, new NumberedSteps(steps), Rounding.Whole(top.Min(j => j.Flow) * 100f) },   // The list goes by time lost (length x slowdown); "the worst one" is the slowest
                Category = Category.Transport,
                Impact = ImpactRules.Of(Category.Transport),
                Target = places[0],
                Places = places,
                PlaceKinds = places.Select(_ => PlaceKind.Street).ToList(),
                PlaceLevels = levels,
                MapAction = CardMapAction.Streets,
                Homes = 0,
            });
            return roads;
        }

        /// <summary>True when the route of the line passes within <see cref="RoadOnLineMeters"/> of the road.</summary>
        private static bool RunsOn(TransitLine line, RoadSnapshot road)
        {
            if (line.Points.Count < 2)
            {
                return false;
            }
            return TransitGeometry.ToPolyline(road.Mid.X, road.Mid.Z, line.Points) <= RoadOnLineMeters
                || TransitGeometry.ToPolyline(road.Start.X, road.Start.Z, line.Points) <= RoadOnLineMeters && TransitGeometry.ToPolyline(road.End.X, road.End.Z, line.Points) <= RoadOnLineMeters;
        }

        // ================= A2 =================

        private static void RidersCard(TransitLine line, float stopCost, List<Advice> cards)
        {
            TransitLineStats s = line.Stats;
            if (s.Assigned < MinBusesForRiders || s.Users <= 0)
            {
                // No riders at all is the "no riders" card of TransitRules.
                return;
            }

            float perBus = (float)s.Users / s.Assigned;
            Severity? level = perBus < RidersPerBusWarning ? Severity.Warning : perBus < RidersPerBusInfo ? Severity.Info : null;
            if (level == null)
            {
                return;
            }

            cards.Add(LineCard(line, "riders", level.Value, BusAdviceKeys.RidersTitle, BusAdviceKeys.RidersCause, BusAdviceKeys.RidersFix,
                new object[] { line.Number, s.Assigned, Math.Round(s.LengthMeters / 1000f, 1), s.Users, new MoneyArg(s.CostPerCommuter), Rounding.Whole(MetersPerBus) },
                BusAdviceKeys.BothEnds));
        }

        /// <summary>
        /// A line that is slow (A2). 1.5.0 P3: when its route was read, the card names the streets that lose the most of its time
        /// ("loses N % of the line's time"), with their map marks (the "Show the street" button, and the marks in <paramref name="lossRoads"/>).
        /// Without the route, the worst jam on the route is named as before.
        /// </summary>
        private static void SlowCard(TransitLine line, List<Jam> jams, List<Advice> cards, IReadOnlyList<RoadSnapshot> roads,
            Dictionary<string, List<CongestedRoad>> lossRoads, string laneTool, LineMemory memory, double now)
        {
            TransitLineStats s = line.Stats;
            if (s.Speed <= 0f)
            {
                return;   // No reading
            }
            // 1.6.0 §1.9.2 rule 2: the level comes from the live speed (no old traffic on frozen edges). The text keeps the game's %.
            double speed = line.Loss != null && line.Loss.RealTime > 0.0 ? line.Loss.LiveSpeed : s.Speed;
            // 1.8.0: a short slow spell (a fire, a crossing) makes no card: the line must stay slow for SlowHoldSeconds.
            Severity? level = speed < LineSpeedWarning && Held(memory.VerySlowSince, now) ? Severity.Warning
                : speed < LineSpeedInfo && Held(memory.SlowSince, now) ? Severity.Info
                : null;
            if (level == null)
            {
                return;
            }

            if (SlowLossCard(line, level.Value, roads, cards, lossRoads, laneTool))
            {
                return;
            }

            Jam worst = jams.Take(MaxRoadsMatchedToLine).FirstOrDefault(j => RunsOn(line, j.Road));
            Advice card = LineCard(line, "slow", level.Value, BusAdviceKeys.SlowTitle, BusAdviceKeys.SlowCause, BusAdviceKeys.SlowFix,
                new object[] { line.Number, Rounding.Whole(s.Speed * 100f), worst != null ? Rounding.Whole(worst.Flow * 100f) : 0 },
                worst != null ? BusAdviceKeys.SlowNote : null);
            if (worst != null)
            {
                MapTarget at = new(worst.Road.Mid.X, worst.Road.Mid.Y, worst.Road.Mid.Z);
                card = card with { Places = new[] { at }, PlaceKinds = new[] { PlaceKind.Street }, PlaceLevels = new[] { worst.Flow < JamWarningFlow ? Severity.Warning : Severity.Info } };
            }
            cards.Add(card);
        }

        /// <summary>Streets named by a slow-line card (1.6.0 §1.9.2 rule 3: at most 3).</summary>
        private const int MaxLossStreets = 3;

        /// <summary>Streets named by a frozen card.</summary>
        private const int MaxFrozenStreets = 3;

        /// <summary>
        /// 1.6.0 §1.9.2 rule 1: the old traffic of a line on bus-lane edges the game does not measure again. The line loses at least
        /// <see cref="MissedLaneMinSeconds"/> per trip (a warning from <see cref="MissedLaneWarningSeconds"/>). Shows the streets in orange.
        /// Args: {0} line, {1} seconds of old traffic, {2} live speed %, {3} the game's speed %.
        /// </summary>
        private static void FrozenCard(TransitLine line, IReadOnlyList<RoadSnapshot> roads, List<Advice> cards, Dictionary<string, List<CongestedRoad>> lossRoads)
        {
            LineTimeLoss loss = line.Loss;
            if (loss == null || loss.RealTime <= 0.0 || loss.FrozenLost < MissedLaneMinSeconds)
            {
                return;
            }

            Severity level = loss.FrozenLost >= MissedLaneWarningSeconds ? Severity.Warning : Severity.Info;
            float gameSpeed = line.Stats != null ? line.Stats.Speed * 100f : (float)(loss.FreeTime / loss.RealTime * 100.0);
            object[] args = { line.Number, Rounding.Whole((float)loss.FrozenLost), Rounding.Whole((float)(loss.LiveSpeed * 100.0)), Rounding.Whole(gameSpeed) };
            Advice card = LineCard(line, "frozen", level, BusAdviceKeys.FrozenTitle, BusAdviceKeys.FrozenCause, BusAdviceKeys.FrozenFix, args, BusAdviceKeys.FrozenNote);

            List<CongestedRoad> marks = new();
            foreach (RouteRoad route in loss.Roads.Where(r => r.FrozenLost > 0.0).OrderByDescending(r => r.FrozenLost).ThenBy(r => r.Road).Take(MaxFrozenStreets))
            {
                RoadSnapshot road = roads?.FirstOrDefault(r => r.Index == route.Road);
                if (road != null)
                {
                    marks.Add(new CongestedRoad(road.Index, new[] { road.Start, road.Mid, road.End }, Severity.Info, (float)route.FrozenLost, line.Number));
                }
            }
            if (marks.Count > 0)
            {
                card = card with
                {
                    Target = new MapTarget(marks[0].Points[1].X, marks[0].Points[1].Y, marks[0].Points[1].Z),
                    Places = marks.Select(m => new MapTarget(m.Points[1].X, m.Points[1].Y, m.Points[1].Z)).ToList(),
                    PlaceKinds = marks.Select(_ => PlaceKind.Street).ToList(),
                    PlaceLevels = marks.Select(m => m.Severity).ToList(),
                    MapAction = CardMapAction.LossStreets,
                };
                lossRoads[card.Id] = marks;
            }
            cards.Add(card);
        }

        /// <summary>
        /// 1.5.0 P3: the slow-line card with its streets. Args: {0} line, {1} speed %, {2} worst jam % (0: none), {3} the street's length (m),
        /// {4} its car lanes, {5} the share of the line's time it loses (%). False when no street loses time: the jam card is used then.
        /// 1.6.0 §1.9.2 rules 3 to 5: only the live time counts (not the frozen part). The streets without a bus lane come first (fix:
        /// build one). When only streets with a bus lane lose, they are named with <see cref="BusAdviceKeys.SlowFixHasLane"/>. When only
        /// streets whose missed bus lane the M1 card explains lose, no card: true with nothing added.
        /// </summary>
        private static bool SlowLossCard(TransitLine line, Severity level, IReadOnlyList<RoadSnapshot> roads, List<Advice> cards,
            Dictionary<string, List<CongestedRoad>> lossRoads, string laneTool)
        {
            if (line.Loss == null)
            {
                return false;   // No route: the jam card, as before
            }
            List<(RoadSnapshot Road, RouteRoad Route)> losing = line.Loss.Roads
                .Where(r => r.LiveLost > 0.0)
                .OrderByDescending(r => r.LiveLost).ThenBy(r => r.Road)
                .Select(r => (Road: roads?.FirstOrDefault(x => x.Index == r.Road), Route: r))
                .Where(p => p.Road != null)
                .ToList();
            if (losing.Count == 0)
            {
                return false;
            }

            // Rule 5: only the streets the M1 card really explains. A pass with no action ("Other"), or too short for a card, does not hide the line.
            List<MissedBusLane> acted = ActedMisses(line);
            HashSet<int> missed = new(acted.Sum(m => m.Lost) >= MissedLaneMinSeconds ? acted.Select(m => m.Road) : Array.Empty<int>());
            List<(RoadSnapshot Road, RouteRoad Route)> bare = losing.Where(p => !p.Road.HasBusLane).Take(MaxLossStreets).ToList();
            List<(RoadSnapshot Road, RouteRoad Route)> covered = bare.Count > 0
                ? bare
                : losing.Where(p => !missed.Contains(p.Road.Index)).Take(MaxLossStreets).ToList();
            if (covered.Count == 0)
            {
                return true;   // Rule 5: the M1 card explains these streets
            }
            bool bareStreets = bare.Count > 0;

            double[] shares = covered.Select(p => p.Route.LiveLost / line.Loss.RealTime).ToArray();
            RoadSnapshot first = covered[0].Road;
            object[] args =
            {
                line.Number, Rounding.Whole(line.Stats.Speed * 100f), 0, Rounding.Whole(first.LengthMeters), first.CarLanes,
                Rounding.Whole((float)(shares[0] * 100.0)), Rounding.Whole((float)(shares.Sum() * 100.0)),
                Rounding.Whole((float)line.Loss.BusLaneMeters), Rounding.Whole((float)line.Loss.Meters),
            };
            Advice card = bareStreets
                ? LineCard(line, "slow", level, BusAdviceKeys.SlowTitle, BusAdviceKeys.SlowCause, BusAdviceKeys.SlowFix, args, BusAdviceKeys.SlowLossNoteNoLane)
                : LineCard(line, "slow", level, BusAdviceKeys.SlowTitle, BusAdviceKeys.SlowCause, BusAdviceKeys.SlowFixHasLane, args, BusAdviceKeys.SlowLossNote);
            List<CongestedRoad> marks = new();
            for (int i = 0; i < covered.Count; i++)
            {
                RoadSnapshot road = covered[i].Road;
                Severity mark = i == 0 ? Severity.Warning : Severity.Info;   // The worst street in red, the others in orange
                marks.Add(new CongestedRoad(road.Index, new[] { road.Start, road.Mid, road.End }, mark, (float)shares[i], line.Number));
            }
            card = card with
            {
                Target = new MapTarget(marks[0].Points[1].X, marks[0].Points[1].Y, marks[0].Points[1].Z),   // 1.5.0: the camera goes to the worst street
                Places = marks.Select(m => new MapTarget(m.Points[1].X, m.Points[1].Y, m.Points[1].Z)).ToList(),
                PlaceKinds = marks.Select(_ => PlaceKind.Street).ToList(),
                PlaceLevels = marks.Select(m => m.Severity).ToList(),
                MapAction = CardMapAction.LossStreets,
            };
            if (bareStreets && covered.Any(p => line.Loss.LeftTurnRoads.Contains(p.Road.Index)))
            {
                card = card with { FixAfter = LeftTurnAfter(line, laneTool) };   // 1.6.0 §1.9.6 item 8: the lanes after the bus lane
            }
            cards.Add(card);
            lossRoads[card.Id] = marks;
            return true;
        }

        /// <summary>
        /// 1.5.0 P5: the detour card of a slow settled line: the part of its route where one more stop makes the game's bus line take
        /// a faster way (<see cref="DetourFinder"/>). Marks: the old part in red (Warning), the new part in green (Ok). Args: {0} line,
        /// {1} from stop, {2} to stop, {3} metres of the new street, {4} seconds saved per trip, {5} % of the part saved.
        /// </summary>
        private static void DetourCard(TransitLine line, LaneGraph lanes, IReadOnlyList<RoadSnapshot> roads, List<Advice> cards,
            Dictionary<string, List<CongestedRoad>> lossRoads, List<LineDetour> detours, string menuName, string listName)
        {
            if (lanes == null || line.Route == null || line.Route.Count == 0)
            {
                return;
            }

            DetourSuggestion s = DetourFinder.Find(lanes, line.Route);
            DetourReports[line.Number] = DetourFinder.LastReport;
            RoadSnapshot newRoad = s == null ? null : roads?.FirstOrDefault(r => r.Index == s.NewRoad);
            if (s == null || newRoad == null)
            {
                return;
            }

            List<CongestedRoad> marks = new();
            foreach (int road in s.OldRoads)
            {
                RoadSnapshot r = roads.FirstOrDefault(x => x.Index == road);
                if (r != null)
                {
                    marks.Add(new CongestedRoad(r.Index, new[] { r.Start, r.Mid, r.End }, Severity.Warning, 0f, line.Number));
                }
            }
            foreach (int road in s.NewRoads.Where(x => !s.OldRoads.Contains(x)))
            {
                RoadSnapshot r = roads.FirstOrDefault(x => x.Index == road);
                if (r != null)
                {
                    marks.Add(new CongestedRoad(r.Index, new[] { r.Start, r.Mid, r.End }, Severity.Ok, 0f, line.Number));
                }
            }
            if (marks.Count == 0 || !marks.Any(m => m.Severity == Severity.Ok))
            {
                return;
            }

            // 2.3.0 §6.3: the real numbers of the two stops when their streets give one clear pair; otherwise the title without numbers.
            (int From, int To)? numbers = StopNumbers.Between(line.StopRoads, s.FromRoad, s.ToRoad);
            string titleKey = numbers.HasValue ? BusAdviceKeys.DetourTitle : BusAdviceKeys.DetourTitleNoStops;
            object[] args =
            {
                line.Number, numbers?.From ?? 0, numbers?.To ?? 0, Rounding.Whole(newRoad.LengthMeters), Rounding.Whole((float)s.SavedSeconds),
                Rounding.Whole((float)(s.SavedShare * 100.0)), menuName, listName,
            };
            Advice card = LineCard(line, "detour", Severity.Info, titleKey, BusAdviceKeys.DetourCause, BusAdviceKeys.DetourFix,
                args, BusAdviceKeys.DetourNote);
            card = card with
            {
                Target = new MapTarget(marks[0].Points[1].X, marks[0].Points[1].Y, marks[0].Points[1].Z),   // 1.5.0: the camera goes to the worst street
                Places = marks.Select(m => new MapTarget(m.Points[1].X, m.Points[1].Y, m.Points[1].Z)).ToList(),
                PlaceKinds = marks.Select(_ => PlaceKind.Street).ToList(),
                PlaceLevels = marks.Select(m => m.Severity).ToList(),
                MapAction = CardMapAction.Detour,
                // 2.3.0 §4.1: the guide of a detour ends when the line drives through the new street
                Guide = new GuideInfo(GuideKind.Detour, line.Id, line.Number, s.NewRoad),
                // 2.3.0 §6.3: the two stops with their numbers, so the map can show them when the card is chosen
                StopPins = numbers.HasValue && line.Stops.Count >= Math.Max(numbers.Value.From, numbers.Value.To)
                    ? new[] { ToTarget(line.Stops[numbers.Value.From - 1]), ToTarget(line.Stops[numbers.Value.To - 1]) }
                    : null,
            };
            cards.Add(card);
            lossRoads[card.Id] = marks;
            detours.Add(new LineDetour(line.Number, s));
        }

        /// <summary>2.3.0 §6.3: a stop's place as a map target.</summary>
        private static MapTarget ToTarget(MapPoint p) => new(p.X, p.Y, p.Z);

        /// <summary>1.6.0 §1.9.6 item 8: the note "turns left after this street, build the bus lane first", for a street that the line turns left out of.</summary>
        private static IReadOnlyList<TextRef> LeftTurnAfter(TransitLine line, string laneTool) =>
            new[] { new TextRef(BusAdviceKeys.MissedLeftTurn, line.Number, 0, 0, laneTool) };

        /// <summary>1.6.0 §1.9.6 item 8: the left-turn note of the corridor, from the first settled line that turns left out of a planned street.</summary>
        private static IReadOnlyList<TextRef> CorridorLeftTurn(IReadOnlyList<TransitLine> lines, HashSet<int> settled, BusCorridorPlan plan, string laneTool)
        {
            TransitLine turning = lines.FirstOrDefault(l => settled.Contains(l.Id) && l.Loss != null
                && l.Loss.LeftTurnRoads.Any(r => plan.Roads.Any(p => p.Road == r)));
            return turning == null ? null : LeftTurnAfter(turning, laneTool);
        }

        /// <summary>Seconds a line must lose per trip on streets whose bus lane it cannot use before the card shows.</summary>
        public const double MissedLaneMinSeconds = 30.0;

        /// <summary>The same, for a warning (red) instead of information.</summary>
        public const double MissedLaneWarningSeconds = 120.0;

        /// <summary>1.6.0 §1.9.6 item 6: the missed bus lanes with an action. An "Other" pass has no card, and its seconds do not count.</summary>
        private static List<MissedBusLane> ActedMisses(TransitLine line) =>
            (line.Loss?.Missed ?? Array.Empty<MissedBusLane>()).Where(m => m.Reason != MissedLaneReason.Other).ToList();

        /// <summary>
        /// 1.5.0: the line drives in the car lanes of streets that already have a bus lane. The street is marked red and the street
        /// the line turns into orange. Args: {0} line, {1} metres, {2} seconds lost per trip.
        /// </summary>
        private static void MissedLaneCard(TransitLine line, IReadOnlyList<RoadSnapshot> roads, List<Advice> cards,
            Dictionary<string, List<CongestedRoad>> lossRoads, string laneTool, string roadMenu, string busList)
        {
            List<MissedBusLane> acted = ActedMisses(line);
            double lost = acted.Sum(m => m.Lost);
            if (acted.Count == 0 || lost < MissedLaneMinSeconds)
            {
                return;
            }

            // The card treats the junction that loses the most; the other junctions are counted.
            // 2.3.0: the editable junction that loses at least MissedLaneMinSeconds comes first; a junction the game does not let the player edit only when none does.
            MissedBusLane worst = acted.Where(m => m.Editable && m.Lost >= MissedLaneMinSeconds).OrderByDescending(m => m.Lost).FirstOrDefault()
                ?? acted.OrderByDescending(m => m.Lost).First();
            bool locked = (worst.Reason == MissedLaneReason.Exit || worst.Reason == MissedLaneReason.Entry) && !worst.Editable;
            // A line passes the same junction more than once (there and back): each junction, or street without one, counts once.
            int others = acted.Select(m => m.Junction.HasValue ? (-1, m.Junction.Value.X, m.Junction.Value.Z) : (m.Road, 0f, 0f)).Distinct().Count() - 1;
            string cause = worst.Reason switch
            {
                MissedLaneReason.Exit => BusAdviceKeys.MissedCauseExit,
                MissedLaneReason.Entry => BusAdviceKeys.MissedCauseEntry,
                _ => BusAdviceKeys.MissedCauseOldRoute,
            };
            string fix = locked ? BusAdviceKeys.MissedFixLocked : worst.Reason switch
            {
                MissedLaneReason.Exit => BusAdviceKeys.MissedFixExit,
                MissedLaneReason.Entry => BusAdviceKeys.MissedFixEntry,
                _ => BusAdviceKeys.MissedFixOldRoute,
            };
            Severity level = locked ? Severity.Info : lost >= MissedLaneWarningSeconds ? Severity.Warning : Severity.Info;
            // Args: {0} line, {1} metres of the street, {2} seconds lost per trip, {3} the game's lane tool, {4} other junctions,
            // {5} the game's road menu, {6} the game's bus line list (2.3.0).
            object[] args = { line.Number, Rounding.Whole((float)worst.Meters), Rounding.Whole((float)worst.Lost), laneTool, others, roadMenu, busList };
            Advice card = LineCard(line, "missedLane", level, BusAdviceKeys.MissedTitle, cause, fix, args,
                worst.Reason == MissedLaneReason.OldRoute || locked ? null : BusAdviceKeys.MissedNote);
            if (others > 0)
            {
                card = card with { FixAfter = new[] { new TextRef(BusAdviceKeys.MissedMore, args) } };
            }
            // 2.3.0: the lanes to connect, only on an editable junction (the worst one has none otherwise).
            card = card with { Lanes = locked ? null : worst.Lanes };
            // 2.3.0 §4.1: the guide: lanes on an editable junction, a stop to drag on an old route, none on a locked junction.
            if (!locked)
            {
                GuideKind? kind = worst.Reason == MissedLaneReason.OldRoute ? GuideKind.Drag
                    : worst.Lanes != null ? GuideKind.Lanes
                    : null;
                card = card with { Guide = kind.HasValue ? new GuideInfo(kind.Value, line.Id, line.Number, -1) : null };
            }

            // Only the street of the worst junction is marked (red); the street the line turns into is orange on an Exit.
            List<CongestedRoad> marks = new();
            RoadSnapshot r = roads?.FirstOrDefault(x => x.Index == worst.Road);
            if (r != null)
            {
                marks.Add(new CongestedRoad(r.Index, new[] { r.Start, r.Mid, r.End }, Severity.Warning, (float)worst.Lost, line.Number));
            }
            RoadSnapshot next = worst.Reason == MissedLaneReason.Exit ? roads?.FirstOrDefault(x => x.Index == worst.NextRoad) : null;
            if (next != null && marks.All(x => x.RoadIndex != next.Index))
            {
                marks.Add(new CongestedRoad(next.Index, new[] { next.Start, next.Mid, next.End }, Severity.Info, 0f, line.Number));
            }
            if (marks.Count > 0)
            {
                // 1.6.0 §1.4: an Exit or Entry card acts on its junction: the camera goes there and a ring marks it. The streets stay marked.
                bool atJunction = worst.Junction.HasValue && (worst.Reason == MissedLaneReason.Exit || worst.Reason == MissedLaneReason.Entry);
                MapTarget junctionAt = atJunction ? new MapTarget(worst.Junction.Value.X, worst.Junction.Value.Y, worst.Junction.Value.Z) : default;
                card = card with
                {
                    Target = atJunction ? junctionAt : new MapTarget(marks[0].Points[1].X, marks[0].Points[1].Y, marks[0].Points[1].Z),   // 1.5.0: the camera goes to the worst street
                    Places = atJunction ? new List<MapTarget> { junctionAt } : marks.Select(m => new MapTarget(m.Points[1].X, m.Points[1].Y, m.Points[1].Z)).ToList(),
                    PlaceKinds = atJunction ? new List<PlaceKind> { PlaceKind.Junction } : marks.Select(_ => PlaceKind.Street).ToList(),
                    PlaceLevels = atJunction ? new List<Severity> { Severity.Warning } : marks.Select(m => m.Severity).ToList(),
                    MapAction = atJunction ? CardMapAction.Junction : CardMapAction.LossStreets,
                };
                lossRoads[card.Id] = marks;
            }
            cards.Add(card);
        }

        /// <summary>2.7.0 CA-4: the fix of a slow line names the corridor card. When that card is not there, or it has no street of the line, the fix says what to do without it.</summary>
        private static void WithoutCorridor(List<Advice> cards, IReadOnlyList<int> corridorLines, Dictionary<string, List<CongestedRoad>> lossRoads)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                Advice card = cards[i];
                if (card.FixKey == BusAdviceKeys.SlowFix && !(card.LineId is int line && corridorLines.Contains(line)))
                {
                    cards[i] = card with { FixKey = lossRoads.ContainsKey(card.Id) ? BusAdviceKeys.SlowFixMarked : BusAdviceKeys.SlowFixMove };
                }
            }
        }

        /// <summary>
        /// 1.5.0 P4: the bus lane corridor. Shown when a settled line is slow (below <see cref="LineSpeedWarning"/>) and the plan raises
        /// some line by at least 10 points. Its streets are marked (the button, and <paramref name="lossRoads"/>).
        /// Args: {0} streets, {1} metres, {2} streets shared by several lines, {3} the lines (numbered steps).
        /// </summary>
        private static IReadOnlyList<int> CorridorCard(IReadOnlyList<TransitLine> lines, HashSet<int> settled, IReadOnlyList<RoadSnapshot> roads,
            List<Advice> cards, Dictionary<string, List<CongestedRoad>> lossRoads, string laneTool, HashSet<int> waiting)
        {
            // 1.5.0: a street that has a bus lane already is never proposed again (a line that cannot use it has its own card).
            HashSet<int> withLane = new((roads ?? Array.Empty<RoadSnapshot>()).Where(r => r.HasBusLane).Select(r => r.Index));
            List<CorridorLine> routed = lines.Where(l => settled.Contains(l.Id) && l.Loss != null && l.Loss.RealTime > 0.0)
                .Select(l => new CorridorLine(l.Number, l.Loss with { RealTime = l.Loss.LiveRealTime, Roads = l.Loss.Roads.Where(r => !withLane.Contains(r.Road)).ToList() }))   // 1.6.0 §1.9.2 rule 6
                .ToList();
            if (routed.Count == 0)
            {
                return Array.Empty<int>();
            }

            Dictionary<int, double> lengths = new();
            foreach (RoadSnapshot road in roads ?? Array.Empty<RoadSnapshot>())
            {
                lengths.TryAdd(road.Index, road.LengthMeters);
            }
            BusCorridorPlan plan = BusCorridorPlanner.Plan(routed, lengths);
            bool slow = plan.Lines.Any(l => l.Before < LineSpeedWarning && !waiting.Contains(l.Number));   // 1.8.0: waiting lines do not count yet
            bool raised = plan.Lines.Any(l => l.After - l.Before >= CorridorMinRaise - 1e-9);
            if (plan.Roads.Count == 0 || !slow || !raised)
            {
                return Array.Empty<int>();
            }

            List<CongestedRoad> marks = new();
            List<MapTarget> places = new();
            foreach (CorridorRoad planned in plan.Roads)
            {
                RoadSnapshot road = roads?.FirstOrDefault(r => r.Index == planned.Road);
                if (road == null)
                {
                    continue;
                }
                marks.Add(new CongestedRoad(road.Index, new[] { road.Start, road.Mid, road.End }, Severity.Info, 0f, planned.Lines.FirstOrDefault()));
                places.Add(new MapTarget(road.Mid.X, road.Mid.Y, road.Mid.Z));
            }
            if (places.Count == 0)
            {
                return Array.Empty<int>();
            }

            List<StepLine> steps = plan.Lines
                .Select(l => new StepLine(new TextRef(BusAdviceKeys.CorridorItem, l.Number, Rounding.Whole((float)(l.Before * 100.0)), Rounding.Whole((float)(l.After * 100.0)))))
                .ToList();
            Advice card = new()
            {
                Id = CorridorCardId,
                Domain = AdviceDomain.Transit,
                Severity = Severity.Info,
                TitleKey = BusAdviceKeys.CorridorTitle,
                CauseKey = BusAdviceKeys.CorridorCause,
                NoteKey = BusAdviceKeys.CorridorNote,
                FixKey = BusAdviceKeys.CorridorFix,
                Args = new object[] { plan.Roads.Count, Rounding.Whole((float)plan.Meters), plan.SharedRoads, new NumberedSteps(steps) },
                Category = Category.Transport,
                Impact = ImpactRules.Of(Category.Transport),
                Target = places[0],
                Places = places,
                PlaceKinds = places.Select(_ => PlaceKind.Street).ToList(),
                PlaceLevels = places.Select(_ => Severity.Info).ToList(),
                MapAction = CardMapAction.CorridorStreets,
                FixAfter = CorridorLeftTurn(lines, settled, plan, laneTool),   // 1.6.0 §1.9.6 item 8
                Homes = 0,
            };
            cards.Add(card);
            lossRoads[card.Id] = marks;
            HashSet<int> numbers = new(plan.Roads.SelectMany(r => r.Lines));
            return lines.Where(l => numbers.Contains(l.Number)).Select(l => l.Id).ToList();
        }

        private static Advice LineCard(TransitLine line, string name, Severity severity, string title, string cause, string fix, object[] args, string note = null, MapTarget target = null)

        {
            MapPoint? centre = line.Centre;
            return new Advice
            {
                Id = Domain + line.Id + "|" + name,
                Domain = AdviceDomain.Transit,
                Severity = severity,
                TitleKey = title,
                CauseKey = cause,
                FixKey = fix,
                NoteKey = note,
                Args = args,
                Category = Category.Transport,
                Impact = ImpactRules.Of(Category.Transport),
                MapAction = CardMapAction.Line,
                LineId = line.Id,
                Target = target ?? (centre.HasValue ? new MapTarget(centre.Value.X, centre.Value.Y, centre.Value.Z) : null),
            };
        }

        // ================= A3 =================

        /// <summary>One line of the coverage card: what to do with a proposal (add the stop to a line, extend a line, or a new line).</summary>
        private static TextRef ProposalText(StopProposal p)
        {
            bool many = p.Stops.Count > 1;
            object note = string.Empty;
            if (p.Kind != PlanKind.NewLine)
            {
                if (p.LineReachesJobs)
                {
                    note = new TextRef(BusAdviceKeys.PlanLineJobs, p.Number, p.LineNumber, 0, 0, 0, p.JobLabel ?? string.Empty, p.LineJobs, string.Empty, 0f);
                }
                else if (p.Job != null)
                {
                    note = new TextRef(BusAdviceKeys.PlanLineFewJobs, p.Number, p.LineNumber, 0, 0, 0, p.JobLabel, p.LineJobs, string.Empty, p.JobMeters / 1000f);
                }
            }

            float km = p.JobMeters / 1000f;
            switch (p.Kind)
            {
                case PlanKind.AddStop:
                    return new TextRef(many ? BusAdviceKeys.PlanAddMany : BusAdviceKeys.PlanAdd, p.Number, p.LineNumber, Rounding.Whole(p.LineMeters),
                        p.Residents, p.Stops.Count, p.JobLabel ?? string.Empty, p.LineJobs, note, km);
                case PlanKind.Extend:
                    return new TextRef(many ? BusAdviceKeys.PlanExtendMany : BusAdviceKeys.PlanExtend, p.Number, p.LineNumber, Rounding.Whole(p.LineMeters),
                        p.Residents, p.Stops.Count, p.JobLabel ?? string.Empty, p.LineJobs, note, km);
                default:
                    return p.Job == null
                        ? new TextRef(BusAdviceKeys.PlanNewNoJobs, p.Number, 0, 0, p.Residents, p.Stops.Count, string.Empty, 0, string.Empty, 0f)
                        : new TextRef(many ? BusAdviceKeys.PlanNewMany : BusAdviceKeys.PlanNew, p.Number, 0, km, p.Residents, p.Stops.Count, p.JobLabel, 0,
                            string.Empty, km);
            }
        }

        private static void Coverage(IReadOnlyList<TransitLine> lines, IReadOnlyList<LotPoint> lots, IReadOnlyList<RoadSnapshot> roads, float reach,
            float stopCost, List<Advice> cards, List<int> uncovered, out int uncoveredResidents, out int uncoveredJobs, out IReadOnlyList<SuggestedStop> suggested, out StopPlan stopPlan)
        {
            suggested = Array.Empty<SuggestedStop>();
            stopPlan = StopPlan.Empty;
            List<int> uncoveredPeople = new();
            IReadOnlyList<StopPlace> places = StopPlaces.Of(lines);
            PointGrid stops = new(places.Select(p => new MapPoint(p.X, p.Y, p.Z)), reach);

            int totalResidents = 0;
            uncoveredResidents = 0;
            uncoveredJobs = 0;
            Dictionary<(int, int), Cell> cells = new();
            for (int i = 0; i < lots.Count; i++)
            {
                LotPoint lot = lots[i];
                totalResidents += lot.Residents;
                if (lot.Residents <= 0 && lot.Jobs <= 0)
                {
                    continue;
                }
                if (stops.AnyWithin(lot.X, lot.Z, reach))
                {
                    continue;
                }

                uncoveredResidents += lot.Residents;
                uncoveredJobs += lot.Jobs;
                uncoveredPeople.Add(i);
                if (lot.Residents > 0)
                {
                    uncovered.Add(i);
                }
                (int, int) key = ((int)Math.Floor(lot.X / reach), (int)Math.Floor(lot.Z / reach));
                if (!cells.TryGetValue(key, out Cell cell))
                {
                    cell = new Cell();
                    cells[key] = cell;
                }
                cell.Residents += lot.Residents;
                if (lot.Residents > 0)
                {
                    cell.Lots++;
                }
                cell.Jobs += lot.Jobs;
                cell.SumX += lot.X * Math.Max(1, lot.Residents);
                cell.SumZ += lot.Z * Math.Max(1, lot.Residents);
                cell.Weight += Math.Max(1, lot.Residents);
            }

            Cluster best = BestCluster(cells, reach);
            if (best != null && best.Residents >= MinClusterResidents)
            {
                float share = totalResidents > 0 ? (float)uncoveredResidents / totalResidents : 0f;
                MapTarget at = new(best.X, 0f, best.Z);
                suggested = StopSuggester.Suggest(lots, uncoveredPeople, roads, reach);

                // "In all" only when it adds something: when the local group is all the city has, the sentence is dropped.
                bool all = best.Residents >= uncoveredResidents;
                stopPlan = LinePlanHint.Plan(suggested, lines, lots, reach, uncoveredPeople);
                object stopsBlock = stopPlan.Proposals.Count == 0
                    ? string.Empty
                    : new TextRef(BusAdviceKeys.CoverageStops, new LineList(stopPlan.Proposals.Select(ProposalText).ToList()));
                if (stopPlan.Walkable && stopPlan.Proposals.Count == 0)
                {
                    suggested = Array.Empty<SuggestedStop>();   // Every home walks to its jobs: no line to make yet, so no card
                }
                else
                {
                    cards.Add(new Advice
                    {
                        Id = Domain + "coverage",
                        Domain = AdviceDomain.Transit,
                        Severity = share > UncoveredShareWarning ? Severity.Warning : Severity.Info,
                        TitleKey = BusAdviceKeys.CoverageTitle,
                        CauseKey = best.Jobs <= 0
                            ? (all ? BusAdviceKeys.CoverageCauseNoJobs : BusAdviceKeys.CoverageCauseTotalNoJobs)
                            : (all ? BusAdviceKeys.CoverageCause : BusAdviceKeys.CoverageCauseTotal),
                        FixKey = suggested.Count > 0 ? BusAdviceKeys.CoverageFix : BusAdviceKeys.CoverageFixNoStops,
                        NoteKey = BusAdviceKeys.BothEnds,
                        Args = new object[] { Rounding.Whole(reach), best.Residents, best.Jobs, Rounding.Whole(share * 100f), uncoveredResidents, stopsBlock },
                        Category = Category.Transport,
                        Impact = ImpactRules.Of(Category.Transport),
                        MapAction = suggested.Count > 0 ? CardMapAction.HomesAndStops : CardMapAction.Homes,
                        Target = at,
                        Places = new[] { at },
                        PlaceKinds = new[] { PlaceKind.Home },
                        Homes = best.Lots,
                        // 2.3.0 §5: the hint only when a proposal extends a line (a new line or a new stop has no street to hint about)
                        FixAfter = stopPlan.Proposals.Any(p => p.Kind == PlanKind.Extend) ? new[] { new TextRef(BusAdviceKeys.StopHint) } : null,
                    });
                }
            }

            // Stops with almost nobody in reach.
            if (places.Count > 0)
            {
                LotGrid grid = new(lots, reach);
                List<(StopPlace Place, int Residents, int Jobs)> empty = new();
                foreach (StopPlace place in places)
                {
                    grid.Sum(place.X, place.Z, reach, out int residents, out int jobs);
                    if (residents < EmptyStopMinResidents && jobs < EmptyStopMinJobs)
                    {
                        empty.Add((place, residents, jobs));
                    }
                }

                foreach ((StopPlace place, int residents, int jobs) in empty.OrderBy(e => e.Residents + e.Jobs).Take(MaxEmptyStopCards))
                {
                    TransitLine first = place.Lines.Count > 0 ? place.Lines[0] : null;
                    MapTarget at = new(place.X, place.Y, place.Z);
                    cards.Add(new Advice
                    {
                        Id = Domain + "stop|" + Rounding.Whole(place.X) + "|" + Rounding.Whole(place.Z),
                        Domain = AdviceDomain.Transit,
                        Severity = Severity.Info,
                        TitleKey = BusAdviceKeys.EmptyStopTitle,
                        CauseKey = BusAdviceKeys.EmptyStopCause,
                        FixKey = BusAdviceKeys.EmptyStopFix,
                        Args = new object[] { first?.Number ?? 0, Rounding.Whole(reach), residents, jobs, new MoneyArg(stopCost) },
                        Category = Category.Transport,
                        Impact = ImpactRules.Of(Category.Transport),
                        MapAction = CardMapAction.Stop,
                        PlaceKinds = new[] { PlaceKind.Stop },
                        Target = at,
                        Places = new[] { at },
                    });
                }
            }
        }

        private sealed class Cell
        {
            public int Residents;
            public int Jobs;
            public float SumX;
            public float SumZ;
            public float Weight;
            public int Lots;
        }

        private sealed class Cluster
        {
            public int Residents;
            public int Jobs;
            public int Lots;
            public float X;
            public float Z;
            public List<(int, int)> Keys = new();
        }

        /// <summary>A stop item mentions the jobs only from this many.</summary>
        public const int MinJobsToMention = 10;

        /// <summary>
        /// The local area with the most people with no stop: the group of neighbouring cells (8 neighbours) with the most residents,
        /// cut to the cells within <see cref="LocalAreaMeters"/> of its densest cell, so "here" is one place of the map, not a whole district.
        /// </summary>
        private static Cluster BestCluster(Dictionary<(int, int), Cell> cells, float reach)
        {
            HashSet<(int, int)> seen = new();
            Cluster best = null;
            foreach ((int, int) start in cells.Keys.OrderBy(k => k.Item1).ThenBy(k => k.Item2))
            {
                if (!seen.Add(start))
                {
                    continue;
                }

                Cluster cluster = new();
                Queue<(int, int)> queue = new();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    (int cx, int cz) = queue.Dequeue();
                    Cell cell = cells[(cx, cz)];
                    cluster.Residents += cell.Residents;
                    cluster.Keys.Add((cx, cz));
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            (int, int) n = (cx + dx, cz + dz);
                            if ((dx != 0 || dz != 0) && cells.ContainsKey(n) && seen.Add(n))
                            {
                                queue.Enqueue(n);
                            }
                        }
                    }
                }

                if (best == null || cluster.Residents > best.Residents)
                {
                    best = cluster;
                }
            }

            return best == null ? null : Local(best, cells, reach);
        }

        /// <summary>The cells of the cluster within <see cref="LocalAreaMeters"/> of its densest cell, with their totals and centre.</summary>
        private static Cluster Local(Cluster whole, Dictionary<(int, int), Cell> cells, float reach)
        {
            (int, int) densest = whole.Keys
                .OrderByDescending(k => cells[k].Residents).ThenBy(k => k.Item1).ThenBy(k => k.Item2).First();
            float dx0 = (densest.Item1 + 0.5f) * reach;
            float dz0 = (densest.Item2 + 0.5f) * reach;

            Cluster local = new();
            float sumX = 0f, sumZ = 0f, weight = 0f;
            foreach ((int, int) key in whole.Keys)
            {
                float dx = ((key.Item1 + 0.5f) * reach) - dx0;
                float dz = ((key.Item2 + 0.5f) * reach) - dz0;
                if ((dx * dx) + (dz * dz) > LocalAreaMeters * LocalAreaMeters)
                {
                    continue;
                }

                Cell cell = cells[key];
                local.Residents += cell.Residents;
                local.Jobs += cell.Jobs;
                local.Lots += cell.Lots;
                local.Keys.Add(key);
                sumX += cell.SumX;
                sumZ += cell.SumZ;
                weight += cell.Weight;
            }

            local.X = weight > 0f ? sumX / weight : dx0;
            local.Z = weight > 0f ? sumZ / weight : dz0;
            return local;
        }

        // ================= A4 =================

        private static void StopDistanceCards(TransitLine line, IReadOnlyList<RoadSnapshot> roads, IReadOnlyList<LotPoint> lots,
            float reach, float stopCost, List<Advice> cards)
        {
            if (line.Points.Count < 2 || line.Stops.Count < 2)
            {
                return;
            }

            float[] cumulative = TransitGeometry.Cumulative(line.Points);
            List<(float Arc, MapPoint Stop)> stops = new();
            foreach (MapPoint stop in line.Stops)
            {
                float arc = TransitGeometry.Project(stop.X, stop.Z, line.Points, cumulative, out float distance);
                if (distance <= StopOnRouteMeters)
                {
                    stops.Add((arc, stop));
                }
            }
            stops = stops.OrderBy(s => s.Arc).ToList();

            float closeLimit = CloseReachFactor * reach;
            float farLimit = FarReachFactor * reach;
            LotGrid grid = lots.Count > 0 ? new LotGrid(lots, reach) : null;

            int close = 0;
            float nearest = float.MaxValue;
            MapTarget closeAt = null;
            int far = 0;
            int farResidents = 0, farJobs = 0, farBest = -1;
            MapTarget farAt = null;
            List<MapTarget> farPlaces = new();

            for (int i = 0; i < stops.Count - 1; i++)
            {
                float gap = stops[i + 1].Arc - stops[i].Arc;
                if (gap < SameStopMeters)
                {
                    continue;
                }

                if (gap < closeLimit)
                {
                    close++;
                    nearest = Math.Min(nearest, gap);
                    if (closeAt == null)
                    {
                        closeAt = new MapTarget(stops[i].Stop.X, stops[i].Stop.Y, stops[i].Stop.Z);
                    }
                }
                else if (gap > farLimit && grid != null)
                {
                    MapPoint mid = TransitGeometry.PointAt(line.Points, cumulative, (stops[i].Arc + stops[i + 1].Arc) / 2f);
                    grid.Sum(mid.X, mid.Z, reach, out int residents, out int jobs);
                    if (residents >= FarGapMinPeople || jobs >= FarGapMinPeople)
                    {
                        far++;
                        MapTarget at = new(mid.X, mid.Y, mid.Z);
                        farPlaces.Add(at);
                        if (residents + jobs > farBest)
                        {
                            farBest = residents + jobs;
                            farResidents = residents;
                            farJobs = jobs;
                            farAt = at;
                        }
                    }
                }
            }

            if (close > 0)
            {
                cards.Add(LineCard(line, "close", Severity.Info, BusAdviceKeys.CloseTitle, close == 1 ? BusAdviceKeys.CloseCauseOne : BusAdviceKeys.CloseCause, BusAdviceKeys.CloseFix,
                    new object[] { line.Number, close, Rounding.Whole(closeLimit), Rounding.Whole(nearest), new MoneyArg(stopCost) }, null, closeAt));
            }
            if (far > 0)
            {
                Advice card = LineCard(line, "far", Severity.Warning, BusAdviceKeys.FarTitle, BusAdviceKeys.FarCause, BusAdviceKeys.FarFix,
                    new object[] { line.Number, far, Rounding.Whole(farLimit), farResidents, farJobs, Rounding.Whole(reach) }, null, farAt);
                cards.Add(card with { Places = farPlaces, PlaceKinds = farPlaces.Select(_ => PlaceKind.Street).ToList() });
            }

            OneWayCard(line, roads, stops, reach, cards);
        }

        /// <summary>Stops on a one-way street with no stop of the same line for the way back within reach.</summary>
        private static void OneWayCard(TransitLine line, IReadOnlyList<RoadSnapshot> roads, List<(float Arc, MapPoint Stop)> stops, float reach, List<Advice> cards)
        {
            if (!roads.Any(r => r != null && r.OneWay))
            {
                return;
            }

            List<MapTarget> places = new();
            foreach ((float arc, MapPoint stop) in stops)
            {
                if (!OnOneWay(stop, roads))
                {
                    continue;
                }

                bool hasReturn = stops.Any(o => Math.Abs(o.Arc - arc) >= ReturnArcFactor * reach
                    && TransitGeometry.Manhattan(stop.X, stop.Z, o.Stop.X, o.Stop.Z) <= reach);
                if (!hasReturn)
                {
                    places.Add(new MapTarget(stop.X, stop.Y, stop.Z));
                }
            }

            if (places.Count > 0)
            {
                Advice card = LineCard(line, "oneWay", Severity.Info, BusAdviceKeys.OneWayTitle, BusAdviceKeys.OneWayCause, BusAdviceKeys.OneWayFix,
                    new object[] { line.Number, places.Count, Rounding.Whole(reach) }, null, places[0]);
                cards.Add(card with { Places = places, PlaceKinds = places.Select(_ => PlaceKind.Stop).ToList(), FixAfter = new[] { new TextRef(BusAdviceKeys.StopHint) } });   // 2.3.0 §5
            }
        }

        /// <summary>The nearest road to the stop (within a street width) is one-way.</summary>
        private static bool OnOneWay(MapPoint stop, IReadOnlyList<RoadSnapshot> roads)
        {
            float best = OneWayRoadMeters;
            bool oneWay = false;
            foreach (RoadSnapshot road in roads)
            {
                if (road == null)
                {
                    continue;
                }
                float d = Math.Min(
                    TransitGeometry.ToSegment(stop.X, stop.Z, road.Start, road.Mid, out _),
                    TransitGeometry.ToSegment(stop.X, stop.Z, road.Mid, road.End, out _));
                if (d <= best)
                {
                    best = d;
                    oneWay = road.OneWay;
                }
            }
            return oneWay;
        }

        /// <summary>A stop is on a road when its kerb place is at most this far (m) from the road line.</summary>
        public const float OneWayRoadMeters = 12f;
    }
}
