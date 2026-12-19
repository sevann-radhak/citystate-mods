using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Planning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P1 to P3 in the report and in the fingerprint of a scan (view spec V2.1, V2.2).</summary>
    public class WealthReportTests
    {
        private static readonly HomeWealthInput Home = new()
        {
            LotIndex = 7, Class = HomeClass.Middle, Residents = 100, Occupants = 100, GameWealth = 50f, LowerClassAllowed = true, FloodChecks = 2,
        };

        private static CityOverview Overview(float middleDemand = 0f, bool warmingUp = false, float middlePotential = 100f) => new()
        {
            WarmingUp = warmingUp,
            Classes = new ClassPotentials(100, 0f, 200f, middlePotential, 0f),
            Demand = new DemandSnapshot(new[]
            {
                new DemandLine(TaxClass.LowIncome, 0f, 0f, 0f, 0f, 0, 10f),
                new DemandLine(TaxClass.MiddleIncome, middleDemand, 0f, 0f, 0f, 100, 10f),
                new DemandLine(TaxClass.HighIncome, 0f, 0f, 0f, 0f, 0, 10f),
            }),
        };

        private static AnalysisInput InputOf(CityOverview overview, params HomeWealthInput[] homes)
        {
            return new AnalysisInput
            {
                Buildings = new List<BuildingSnapshot>(),
                Services = new Dictionary<CoverageService, ServiceNumbers>(),
                City = new CityState { Overview = overview, WealthHomes = homes },
            };
        }

        private static CityReport Report(CityOverview overview, params HomeWealthInput[] homes)
        {
            AnalysisOutput output = AnalysisPipeline.Run(InputOf(overview, homes));
            Assert.True(!output.Failed, output.Exception?.ToString());
            return output.Report;
        }

        [Fact]
        public void TheReportHasTheOutlookAndTheRisks()
        {
            CityReport report = Report(Overview(), Home);
            Assert.Equal(new[] { HomeClass.Low, HomeClass.Middle, HomeClass.High }, report.Classes.Select(c => c.Class));
            Assert.Equal(100, report.Classes[1].Population);
            Assert.Equal(RiskCause.Flood, report.HomeRisks.Single().Cause);
        }

        [Fact]
        public void WithoutHomesOrDemandThereIsNoOutlookAndNoRisk()
        {
            CityReport noHomes = Report(Overview(), null);
            Assert.Null(noHomes.Classes);
            Assert.Empty(noHomes.HomeRisks);

            CityReport noDemand = Report(Overview() with { Demand = null }, Home);
            Assert.Null(noDemand.Classes);
            Assert.Empty(noDemand.HomeRisks);

            Assert.Empty(Report(Overview(warmingUp: true), Home).HomeRisks);
            Assert.Null(Report(null, Home).Classes);
        }

        [Fact]
        public void EveryValueThatMovesACardMovesTheFingerprint()
        {
            ulong first = ScanFingerprint.Of(InputOf(Overview(), Home));
            Assert.Equal(first, ScanFingerprint.Of(InputOf(Overview(), Home with { })));

            HomeWealthInput[] changed =
            {
                Home with { GameWealth = 52f }, Home with { Occupants = 90 }, Home with { FloodChecks = 3 }, Home with { RoadlessPasses = 1 },
                Home with { NoRoutePasses = 1 }, Home with { LowLandValuePasses = 1 }, Home with { InAbandonList = true },
                Home with { LowerClassAllowed = false }, Home with { Class = HomeClass.High },
            };
            foreach (HomeWealthInput h in changed)
            {
                Assert.NotEqual(first, ScanFingerprint.Of(InputOf(Overview(), h)));
            }
            Assert.NotEqual(first, ScanFingerprint.Of(InputOf(Overview(warmingUp: true), Home)));
            Assert.NotEqual(first, ScanFingerprint.Of(InputOf(Overview(middlePotential: 150f), Home)));
            Assert.NotEqual(first, ScanFingerprint.Of(InputOf(Overview(), null)));
        }
    }
}
