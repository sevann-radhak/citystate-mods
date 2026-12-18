using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// The cards of the synthetic city of 1 500 lots must not change when the planners are made faster (1.2.1 E1-E4).
    /// The golden lines were captured from the code before that work: the benchmark city (demand 5 per lot) and the same
    /// city with a demand that makes the buildings about 70 % used (so build, relief and crime plans are found).
    /// Set CITYADVISOR_GOLDEN_OUT to a file path to write the current lines there (used to regenerate the list).
    /// </summary>
    public class EqualityTests
    {
        internal static List<string> CurrentLines()
        {
            var lines = new List<string>();
            foreach (float? demand in new float?[] { null, SyntheticCity.CalibratedDemand(1500) })
            {
                SyntheticCity c = demand.HasValue ? SyntheticCity.Build(1500, demand.Value) : SyntheticCity.Build(1500);
                var analyzer = new CityAnalyzer(DiagnosisEngine.Default);
                CityReport report = analyzer.Analyze(c.Buildings, c.City, c.Needs);
                var snapshot = new CitySnapshot(report, c.City, c.Numbers);
                var advisors = new IAdvisor[] { new ServicesAdvisor(), new AlertAdvisor(), new FinanceAdvisor(), new DemandAdvisor() };
                IReadOnlyList<Advice> cards = advisors.SelectMany(a => a.Evaluate(snapshot)).ToList();
                cards = MoneyPass.Apply(cards, report.Overview?.Finance);
                lines.Add("=== city " + (demand.HasValue ? "calibrated" : "benchmark"));
                lines.AddRange(CardDump.Lines(report, cards));
            }
            return lines;
        }

        [Fact]
        public void CardsOfTheSyntheticCityStayTheSame()
        {
            List<string> now = CurrentLines();
            string output = Environment.GetEnvironmentVariable("CITYADVISOR_GOLDEN_OUT");
            if (!string.IsNullOrEmpty(output))
            {
                File.WriteAllLines(output, now);
            }

            Assert.Equal(GoldenCards.Lines, now);
        }
    }
}
