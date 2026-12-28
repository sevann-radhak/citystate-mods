using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>
    /// Everything one analysis reads, copied from the game on the main thread. Plain data: no game or Unity types, so
    /// <see cref="AnalysisPipeline.Run"/> can run on a worker thread. Nothing in it may change after the run starts: the histories
    /// (usage, networks, city trends, idle fleets) are filled before the input is made, and nothing touches them afterwards.
    /// </summary>
    public sealed class AnalysisInput
    {
        /// <summary>Every building of the scan, with its usage trend already set.</summary>
        public IReadOnlyList<BuildingSnapshot> Buildings { get; init; } = Array.Empty<BuildingSnapshot>();

        /// <summary>The city (the game check and the months to critical already set).</summary>
        public CityState City { get; init; }

        /// <summary>The needs of every lot. Not changed after the run starts (the planners index the list once).</summary>
        public IReadOnlyList<LotNeedSnapshot> LotNeeds { get; init; } = Array.Empty<LotNeedSnapshot>();

        /// <summary>The game's numbers per service type (GameAdvice.Read). A service without numbers gets no balance.</summary>
        public IReadOnlyDictionary<CoverageService, ServiceNumbers> Services { get; init; }

        /// <summary>The lines of every transit mode.</summary>
        public IReadOnlyList<TransitLine> TransitLines { get; init; } = Array.Empty<TransitLine>();

        /// <summary>The scans in a row without riders per line, from the last result (<see cref="AnalysisOutput.TransitCounts"/>).</summary>
        public IReadOnlyDictionary<int, int> PreviousTransitCounts { get; init; }

        /// <summary>The ferry lines of another mod. Apart from the game's lines: the bus rules do not read them. Empty without that mod.</summary>
        public IReadOnlyList<OutsideLine> Ferries { get; init; } = Array.Empty<OutsideLine>();

        /// <summary>The first month without riders per ferry line, from the last result (<see cref="AnalysisOutput.FerryMonths"/>).</summary>
        public IReadOnlyDictionary<string, int> PreviousFerryMonths { get; init; }

        /// <summary>World.totalMonths, or -1 when not known. The "no riders" card counts game months with it.</summary>
        public int GameMonth { get; init; } = -1;

        /// <summary>Changes of residents and money over the last months.</summary>
        public CityTrends Trends { get; init; } = CityTrends.None;

        /// <summary>The input of the bus advisor (phase A). Null: no bus cards this time.</summary>
        public TransitAdviceInput BusAdvice { get; init; }

        /// <summary>The city generation (it grows when a city loads or unloads): a result of another generation is dropped. Copied to the output.</summary>
        public int Generation { get; init; }

        /// <summary>The number of the scan. Copied to the output.</summary>
        public long Sequence { get; init; }
    }
}
