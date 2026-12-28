using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>What one analysis gives back. When it failed, <see cref="Exception"/> is set and the rest is empty.</summary>
    public sealed class AnalysisOutput
    {
        /// <summary>The report of the scan (its trends set). Null when the run failed.</summary>
        public CityReport Report { get; init; }

        /// <summary>The cards: advisors, transit rules and bus advice, each with its money check. Empty when the run failed.</summary>
        public IReadOnlyList<Advice> Advice { get; init; } = Array.Empty<Advice>();

        /// <summary>The cards of the advisors only (no transit, no bus advice, no money check). Kept so an unchanged city can be refreshed without running them again.</summary>
        public IReadOnlyList<Advice> BaseCards { get; init; } = Array.Empty<Advice>();

        /// <summary>1.6.0 §4.3: where to zone for jobs, for the goal plans (the cards have it already). Null when not known.</summary>
        public CityAdvisor.src.Core.Zoning.ZoneGuide Zone { get; init; }

        /// <summary>True when the report and the advisor cards are those of an earlier scan (<see cref="AnalysisPipeline.Refresh"/>).</summary>
        public bool Reused { get; init; }

        /// <summary>The scans without riders per line to give back as <see cref="AnalysisInput.PreviousTransitCounts"/> next time.</summary>
        public IReadOnlyDictionary<int, int> TransitCounts { get; init; } = new Dictionary<int, int>();

        /// <summary>The first month without riders per ferry line, to give back as <see cref="AnalysisInput.PreviousFerryMonths"/> next time.</summary>
        public IReadOnlyDictionary<string, int> FerryMonths { get; init; } = new Dictionary<string, int>();

        /// <summary>The result of the bus advisor. Null when the input had none.</summary>
        public TransitAdviceResult BusResult { get; init; }

        public int Generation { get; init; }

        public long Sequence { get; init; }

        /// <summary>Milliseconds of the building analysis, of the advisors (with transit and money check), and of both.</summary>
        public double AnalysisMs { get; init; }

        public double AdvisorsMs { get; init; }

        public double TotalMs { get; init; }

        /// <summary>The error that stopped the run, caught here so the worker thread never throws. The host logs it.</summary>
        public Exception Exception { get; init; }

        public bool Failed => Exception != null;
    }
}
