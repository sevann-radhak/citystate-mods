using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>
    /// The analysis of one scan from plain data: the building analysis, the advisors, the transit rules and the money check of
    /// the cards. Pure: it reads only the input, writes nothing outside the output and does not log, so it can run on a worker
    /// thread. An error is caught and returned, never thrown.
    /// </summary>
    public static class AnalysisPipeline
    {
        public static AnalysisOutput Run(AnalysisInput input)
        {
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                if (input == null)
                {
                    throw new ArgumentNullException(nameof(input));
                }

                CityAnalyzer analyzer = new(DiagnosisEngine.Default);
                CityReport report = analyzer.Analyze(input.Buildings, input.City, input.LotNeeds);
                report.Trends = input.Trends ?? CityAdvisor.src.Core.City.CityTrends.None;
                double analysisMs = clock.Elapsed.TotalMilliseconds;

                CitySnapshot snapshot = new(report, input.City, input.Services, CityAdvisor.src.Core.Zoning.ZoneGuide.Of(input.City, input.BusAdvice?.Roads));
                List<Advice> baseCards = new();
                foreach (IAdvisor advisor in Advisors)
                {
                    baseCards.AddRange(advisor.Evaluate(snapshot));
                }

                return Finish(input, report, baseCards, snapshot.Zone, analysisMs, clock, reused: false);
            }
            catch (Exception e)
            {
                return new AnalysisOutput
                {
                    Generation = input?.Generation ?? 0,
                    Sequence = input?.Sequence ?? 0,
                    TotalMs = clock.Elapsed.TotalMilliseconds,
                    Exception = e,
                };
            }
        }

        /// <summary>
        /// The scan of an unchanged city (same <see cref="ScanFingerprint"/>): the report and the advisor cards of
        /// <paramref name="previous"/> are kept, and the parts that move on their own run again: the transit rules, the bus advice
        /// (its roads change every scan) and the money check. Same result as <see cref="Run"/> on the same data. When
        /// <paramref name="previous"/> has no report, it runs in full.
        /// </summary>
        public static AnalysisOutput Refresh(AnalysisInput input, AnalysisOutput previous)
        {
            if (previous == null || previous.Failed || previous.Report == null)
            {
                return Run(input);
            }

            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                if (input == null)
                {
                    throw new ArgumentNullException(nameof(input));
                }

                return Finish(input, previous.Report, new List<Advice>(previous.BaseCards), previous.Zone, 0d, clock, reused: true);
            }
            catch (Exception e)
            {
                return new AnalysisOutput
                {
                    Generation = input?.Generation ?? 0,
                    Sequence = input?.Sequence ?? 0,
                    TotalMs = clock.Elapsed.TotalMilliseconds,
                    Exception = e,
                };
            }
        }

        private static AnalysisOutput Finish(AnalysisInput input, CityReport report, List<Advice> baseCards, CityAdvisor.src.Core.Zoning.ZoneGuide zone,
            double analysisMs, Stopwatch clock, bool reused)
        {
            List<Advice> cards = new(baseCards);
            bool depotsCard = report?.Problems?.Any(g => g.Problem is Domain.ProblemId.BusFleetShort or Domain.ProblemId.BusFleetTight) ?? false;
            cards.AddRange(ServicesAdvisor.WithDepotsFirst(TransitRules.WithoutRepeatedShortage(
                TransitRules.Evaluate(input.TransitLines, input.PreviousTransitCounts, out Dictionary<int, int> counts, input.GameMonth,
                    BusTrips.ByLine(input.TransitLines, input.BusAdvice?.Flows, input.BusAdvice?.ReachMeters ?? TransitAdvisor.DefaultReachMeters)), depotsCard), report));
            cards.AddRange(FerryRules.Evaluate(input.Ferries, input.PreviousFerryMonths, out Dictionary<string, int> ferryMonths, input.GameMonth));
            TransitAdviceResult bus = null;
            if (input.BusAdvice != null)
            {
                bus = TransitAdvisor.Evaluate(input.BusAdvice);
                bool hasDepot = report?.Buildings?.Any(b => b.Snapshot.IsFleet) ?? false;
                cards.AddRange(TransitAdvisor.WithDepotFirst(bus.Cards, hasDepot));
            }

            // Every card that spends gets its money check.
            IReadOnlyList<Advice> advice = MoneyPass.Apply(cards, report.Overview?.Finance);
            double total = clock.Elapsed.TotalMilliseconds;
            return new AnalysisOutput
            {
                Report = report,
                Advice = advice,
                BaseCards = baseCards,
                Zone = zone,
                Reused = reused,
                TransitCounts = counts,
                FerryMonths = ferryMonths,
                BusResult = bus,
                Generation = input.Generation,
                Sequence = input.Sequence,
                AnalysisMs = analysisMs,
                AdvisorsMs = total - analysisMs,
                TotalMs = total,
            };
        }

        // The advisors keep no state: one set of them serves every run, on any thread.
        private static readonly IAdvisor[] Advisors = { new ServicesAdvisor(), new AlertAdvisor(), new FinanceAdvisor(), new DemandAdvisor(),
            new ClassOutlookAdvisor(), new HomeRiskAdvisor() };
    }
}
