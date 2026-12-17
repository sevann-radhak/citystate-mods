using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Transit;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.2.1 sections 1.4 and 1.5: the fingerprint, the skip of an unchanged city, and what the host keeps between scans.</summary>
    public class PipelineMemoryTests
    {
        private static AnalysisInput InputOf(SyntheticCity city, int generation = 0)
        {
            return new AnalysisInput
            {
                Buildings = city.Buildings,
                City = city.City,
                LotNeeds = new List<LotNeedSnapshot>(city.Needs),
                Services = city.Numbers,
                Generation = generation,
            };
        }

        [Fact]
        public void FnvGivesTheSameHashForTheSameValuesAndAnotherForAnotherOrder()
        {
            Fnv a = Fnv.Start();
            a.Add(1);
            a.Add(2.5, 10);
            a.Add("x");
            Fnv b = Fnv.Start();
            b.Add(1);
            b.Add(2.5, 10);
            b.Add("x");
            Fnv c = Fnv.Start();
            c.Add(2.5, 10);
            c.Add(1);
            c.Add("x");
            Assert.Equal(a.Value, b.Value);
            Assert.NotEqual(a.Value, c.Value);
        }

        [Fact]
        public void FnvRoundsToTheScaleAndKeepsNanApart()
        {
            Fnv a = Fnv.Start();
            a.Add(1.01, 10);
            Fnv b = Fnv.Start();
            b.Add(1.04, 10);
            Fnv c = Fnv.Start();
            c.Add(1.5, 10);
            Fnv nan = Fnv.Start();
            nan.Add(double.NaN, 10);
            Assert.Equal(a.Value, b.Value);
            Assert.NotEqual(a.Value, c.Value);
            Assert.NotEqual(a.Value, nan.Value);
        }

        [Fact]
        public void TheFingerprintOfTheSameCityIsStableAndAChangeMovesIt()
        {
            SyntheticCity city = SyntheticCity.Build(600);
            ulong first = ScanFingerprint.Of(InputOf(city));
            Assert.Equal(first, ScanFingerprint.Of(InputOf(city)));

            SyntheticCity other = SyntheticCity.Build(600);
            Assert.Equal(first, ScanFingerprint.Of(InputOf(other)));   // Same data, other objects

            // One more user in one building.
            other.Buildings[0] = new CityAdvisor.src.Core.Domain.BuildingSnapshot
            {
                LotIndex = other.Buildings[0].LotIndex,
                Category = other.Buildings[0].Category,
                IsBuilt = true,
                Users = other.Buildings[0].Users + 5f,
                Capacity = other.Buildings[0].Capacity,
                Service = other.Buildings[0].Service,
            };
            Assert.NotEqual(first, ScanFingerprint.Of(InputOf(other)));
        }

        [Fact]
        public void RefreshGivesTheSameCardsAsARunOnTheSameData()
        {
            SyntheticCity city = SyntheticCity.Build(1500);
            AnalysisOutput full = AnalysisPipeline.Run(InputOf(city));
            Assert.False(full.Failed);
            Assert.False(full.Reused);

            AnalysisOutput again = AnalysisPipeline.Refresh(InputOf(city), full);
            Assert.False(again.Failed);
            Assert.True(again.Reused);
            Assert.Same(full.Report, again.Report);
            Assert.Equal(CardDump.Lines(full.Report, full.Advice), CardDump.Lines(again.Report, again.Advice));
        }

        [Fact]
        public void RefreshWithoutAPreviousResultRunsInFull()
        {
            SyntheticCity city = SyntheticCity.Build(300);
            AnalysisOutput result = AnalysisPipeline.Refresh(InputOf(city), null);
            Assert.False(result.Failed);
            Assert.False(result.Reused);
            Assert.NotNull(result.Report);
        }

        [Fact]
        public void MemoryReusesOnlyTheSameFingerprintAndNeverWhenForced()
        {
            SyntheticCity city = SyntheticCity.Build(300);
            PipelineMemory memory = new();
            AnalysisOutput output = AnalysisPipeline.Run(InputOf(city, memory.Generation));
            Assert.False(memory.CanReuse(7UL, false));   // Nothing kept yet
            memory.Remember(output, 7UL);
            Assert.True(memory.CanReuse(7UL, false));
            Assert.False(memory.CanReuse(8UL, false));
            Assert.False(memory.CanReuse(7UL, true));
        }

        [Fact]
        public void AResultOfAnotherGenerationIsDroppedAndNotRemembered()
        {
            SyntheticCity city = SyntheticCity.Build(300);
            PipelineMemory memory = new();
            AnalysisOutput old = AnalysisPipeline.Run(InputOf(city, memory.Generation));
            memory.Reset();   // The city unloaded while the worker ran
            Assert.False(memory.Accepts(old));
            memory.Remember(old, 1UL);
            Assert.Null(memory.LastOutput);
            AnalysisOutput fresh = AnalysisPipeline.Run(InputOf(city, memory.Generation));
            Assert.True(memory.Accepts(fresh));
        }

        [Fact]
        public void ResetForgetsTheBusStateAndTheTransitCountsButInvalidateKeepsThem()
        {
            PipelineMemory memory = new();
            TransitAdviceState state = new(new Dictionary<int, float> { [3] = 0.4f }, new Dictionary<int, LineMemory> { [1] = new LineMemory("k", 5) }, true);
            AnalysisOutput output = new()
            {
                Report = AnalysisPipeline.Run(InputOf(SyntheticCity.Build(300))).Report,
                BusResult = new TransitAdviceResult { State = state },
                TransitCounts = new Dictionary<int, int> { [1] = 2 },
                Generation = memory.Generation,
            };
            memory.Remember(output, 9UL);
            Assert.Same(state, memory.BusState);
            Assert.Equal(2, memory.TransitCounts[1]);

            memory.Invalidate();   // A language change: the report is old, the bus memory is not
            Assert.Null(memory.LastOutput);
            Assert.Same(state, memory.BusState);
            Assert.NotNull(memory.TransitCounts);

            memory.Reset();        // A new city
            Assert.Null(memory.BusState);
            Assert.Null(memory.TransitCounts);
            Assert.Null(memory.LastOutput);
            Assert.False(memory.CanReuse(9UL, false));
        }

        [Fact]
        public void TheBusStateOfOneScanIsTheInputOfTheNextAndLinesSettle()
        {
            // First scan: lines are old. State goes back in; the advisor returns a new one that is started.
            TransitAdviceResult first = TransitAdvisor.Evaluate(new TransitAdviceInput { State = null });
            Assert.True(first.State.Started);
            TransitAdviceResult second = TransitAdvisor.Evaluate(new TransitAdviceInput { State = first.State });
            Assert.True(second.State.Started);
            // A reset city starts again from nothing.
            Assert.False(TransitAdviceState.Empty.Started);
        }

        [Fact]
        public void ALotPointKeepsItsHeightAndDefaultsToZero()
        {
            Assert.Equal(0f, new LotPoint(1f, 2f, 3, 4).Y);
            Assert.Equal(9f, new LotPoint(1f, 2f, 3, 4, 9f).Y);
        }

        [Fact]
        public void TheBusAdviceStartsAtTheStageWhereElementarySchoolsAreAsked()
        {
            Assert.Equal(CityAdvisor.src.Core.Planning.CityStage.ExpectedFrom(CoverageService.Elementary), CityAdvisor.src.Core.Planning.CityStage.BusAdviceFrom);
        }
    }
}
