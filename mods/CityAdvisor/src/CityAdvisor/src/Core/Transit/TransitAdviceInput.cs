using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>What <see cref="TransitAdvisor"/> reads at one scan. Plain data: it is safe to use on a worker thread.</summary>
    public sealed record TransitAdviceInput
    {
        public IReadOnlyList<RoadSnapshot> Roads { get; init; } = Array.Empty<RoadSnapshot>();

        public IReadOnlyList<TransitLine> Lines { get; init; } = Array.Empty<TransitLine>();

        /// <summary>The lots with people. A lot index in the result is the index in this list.</summary>
        public IReadOnlyList<LotPoint> Lots { get; init; } = Array.Empty<LotPoint>();

        /// <summary>1.4.2 B6: the trips to work of the households. Null when not read.</summary>
        public IReadOnlyList<CommuteFlow> Flows { get; init; }

        /// <summary>TrafficManager.busStopWalkingReach (the game's value, 400 by default).</summary>
        public float ReachMeters { get; init; } = TransitAdvisor.DefaultReachMeters;

        /// <summary>TrafficManager.maxWalkingDistance (1500 by default). Kept for texts and later rules.</summary>
        public float MaxWalkingMeters { get; init; } = 1500f;

        /// <summary>TrafficNetwork.congestionPassesSinceLoad.</summary>
        public int CongestionPasses { get; init; }

        /// <summary>Budget.WageIndex(): a stop costs 40 times this each month.</summary>
        public float WageIndex { get; init; } = 1f;

        /// <summary>1.8.0: the game's clock (Time.time), for "slow for N seconds". NaN: the time rule is off, as before 1.8.0.</summary>
        public double GameSeconds { get; init; } = double.NaN;

        /// <summary>The population of the city, for the stage gate of the coverage card.</summary>
        public int Population { get; init; }

        /// <summary>The population from which a city with no line gets the coverage card. Unset: only cities with a line.</summary>
        public int PopulationThreshold { get; init; } = int.MaxValue;

        /// <summary>The state the last call returned. Null at the first scan.</summary>
        public TransitAdviceState State { get; init; }

        /// <summary>1.5.0 P5: the game's lane graph (a copy). Null when not read: no detour card.</summary>
        public LaneGraph Lanes { get; init; }

        /// <summary>1.6.0: the name of the game's lane editor tool, in the game's language ("Edit Lane Connections" by default). Plain text for the cards.</summary>
        public string LaneToolName { get; init; } = "Edit Lane Connections";

        /// <summary>2.3.0: the game's road menu that holds the lane editor, in the game's language. Plain text for the cards.</summary>
        public string RoadMenuName { get; init; } = "Transport";

        /// <summary>2.3.0: the game's bus line list (the tool that moves stops), in the game's language. Plain text for the cards.</summary>
        public string BusListName { get; init; } = "Manage Transit Lines";
    }

    /// <summary>
    /// The memory of one line between scans: a key of its shape and the scans since the key changed.
    /// 1.8.0: SlowSince / VerySlowSince are the game times when the line became slow (below the info / warning speed);
    /// NaN when it is not slow. -infinity: slow before the first read after a load. SpeedRead: the speed was read once.
    /// </summary>
    public sealed record LineMemory(string Key, int ScansSinceChange,
        bool SpeedRead = false, double SlowSince = double.NaN, double VerySlowSince = double.NaN);

    /// <summary>What the advisor keeps between scans. Immutable: the advisor returns a new one.</summary>
    public sealed class TransitAdviceState
    {
        public static readonly TransitAdviceState Empty = new(new Dictionary<int, float>(), new Dictionary<int, LineMemory>(), false);

        public TransitAdviceState(IReadOnlyDictionary<int, float> flowAverage, IReadOnlyDictionary<int, LineMemory> lines, bool started)
        {
            FlowAverage = flowAverage;
            Lines = lines;
            Started = started;
        }

        /// <summary>The smoothed flow of each road, by road index.</summary>
        public IReadOnlyDictionary<int, float> FlowAverage { get; }

        /// <summary>The change state of each line, by line id.</summary>
        public IReadOnlyDictionary<int, LineMemory> Lines { get; }

        /// <summary>False before the first scan. Lines seen at the first scan count as settled; later new lines do not.</summary>
        public bool Started { get; }
    }

    /// <summary>1.5.0 P5: the detour found for a line.</summary>
    public sealed record LineDetour(int LineNumber, DetourSuggestion Suggestion);

    /// <summary>A congested road for the map: its points (start, middle, end) and its level.</summary>
    public sealed record CongestedRoad(int RoadIndex, IReadOnlyList<MapPoint> Points, Severity Severity, float SmoothedFlow, int LineNumber);

    /// <summary>What <see cref="TransitAdvisor"/> gives back.</summary>
    public sealed record TransitAdviceResult
    {
        public IReadOnlyList<Advice> Cards { get; init; } = Array.Empty<Advice>();

        public TransitAdviceState State { get; init; } = TransitAdviceState.Empty;

        /// <summary>The roads of the "jammed streets" card, worst first. Empty before the warm-up.</summary>
        public IReadOnlyList<CongestedRoad> CongestedRoads { get; init; } = Array.Empty<CongestedRoad>();

        /// <summary>1.5.0 P3: the streets that a slow line card marks, by card id ("Show the street"). Empty when none.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<CongestedRoad>> LossRoads { get; init; } =
            new Dictionary<string, IReadOnlyList<CongestedRoad>>();

        /// <summary>Indexes (in the input lots) of the homes with no stop in reach. Empty when the coverage rule did not run.</summary>

        public IReadOnlyList<int> UncoveredHomeLots { get; init; } = Array.Empty<int>();

        /// <summary>The suggested stop points of the coverage card, the best first (at most <see cref="StopSuggester.MaxStops"/>). Empty when none.</summary>
        public IReadOnlyList<SuggestedStop> SuggestedStops { get; init; } = Array.Empty<SuggestedStop>();

        /// <summary>What to do with the suggested stops: add to a line, extend a line, or a new line to a job area (and the job pins). Empty when none.</summary>
        public StopPlan StopPlan { get; init; } = StopPlan.Empty;

        /// <summary>1.6.0 §3.2: the ids of the lines that use a street of the corridor card. Empty without that card.</summary>
        public IReadOnlyList<int> CorridorLines { get; init; } = Array.Empty<int>();

        /// <summary>1.5.0 P5: the detours found, one per line at most (for the diagnostics log).</summary>
        public IReadOnlyList<LineDetour> Detours { get; init; } = Array.Empty<LineDetour>();

        /// <summary>Residents with no stop in reach (all the city).</summary>
        public int UncoveredResidents { get; init; }

        /// <summary>Jobs with no stop in reach (all the city).</summary>
        public int UncoveredJobs { get; init; }

        /// <summary>
        /// 1.6.0 §1.4: the lines whose route changed in the last scans and are not settled yet. Their cards wait, and a focus on one
        /// of them keeps its marks ("Reading the line again"). Empty when none.
        /// </summary>
        public IReadOnlyCollection<int> SettlingLines { get; init; } = Array.Empty<int>();
    }
}
