using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Zoning;
using CityAdvisor.src.Game;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 B8: the fixes after the PC2 measures (measure 6 time, false places, unemployment while warming up).</summary>
    [Collection("Perf")]
    public class V260B8Tests
    {
        /// <summary>A map source with flat values, so only the layout decides. Lots and streets are set by the test.</summary>
        private sealed class FlatSource : IZoneMapSource
        {
            public int VegetationSweeps => 1;
            public bool WarmingUp => false;
            public IReadOnlyList<ZoneLotInfo> Lots { get; set; } = Array.Empty<ZoneLotInfo>();
            public IReadOnlyList<ZoneStreetInfo> Streets { get; set; } = Array.Empty<ZoneStreetInfo>();
            public IReadOnlyList<ZoneHome> Homes { get; } = Array.Empty<ZoneHome>();
            public ClassLand LandRule(TaxClass c) => new ClassLand(40, 0, 9);
            public ZoneCause? EmptyCause(int lot, TaxClass c) => null;
            public float LandAt(ZonePoint p) => 60f;
            public float AirAt(ZonePoint p) => 95f;
            public float QuietAt(ZonePoint p) => 90f;
            public float SecurityAt(ZonePoint p) => 90f;
            public float NatureAt(ZonePoint p) => 60f;
            public bool UnderWater(ZonePoint p) => false;
            public bool InPark(ZonePoint p) => false;
        }

        private static ZoneReaderRun RunToEnd(IZoneMapSource source, TaxClass c)
        {
            var reader = new ZoneMapReader();
            reader.Start(source, c);
            var steps = new List<double>();
            Trace.Clear();
            var clock = new Stopwatch();
            int guard = 0;
            while (guard++ < 5_000_000)
            {
                int stageBefore = reader.Stage;
                clock.Restart();
                bool done = reader.Step();
                double ms = clock.Elapsed.TotalMilliseconds;
                steps.Add(ms);
                Trace.Add((ms, stageBefore));
                if (done)
                {
                    break;
                }
            }
            return new ZoneReaderRun(reader, steps);
        }

        private sealed record ZoneReaderRun(ZoneMapReader Reader, List<double> StepMs);

        private static readonly List<(double Ms, int Stage)> Trace = new();

        /// <summary>A grid of lots (20 m boxes, 30 m apart) and streets (straight lines, 9 points), as large as the PC2 city.</summary>
        private static FlatSource BigCity(int lotsPerSide, int streetCount, bool allZoned)
        {
            var lots = new List<ZoneLotInfo>();
            for (int i = 0; i < lotsPerSide; i++)
            {
                for (int j = 0; j < lotsPerSide; j++)
                {
                    double x = i * 30, z = j * 30;
                    lots.Add(new ZoneLotInfo
                    {
                        Polygon = new[] { new ZonePoint(x, z), new ZonePoint(x + 20, z), new ZonePoint(x + 20, z + 20), new ZonePoint(x, z + 20) },
                        Land = 20 + (i * 7 + j * 3) % 70,
                    });
                }
            }
            var streets = new List<ZoneStreetInfo>();
            for (int s = 0; s < streetCount; s++)
            {
                double z0 = 15 + s * 13;
                var line = new List<ZonePoint>();
                for (int k = 0; k <= 8; k++)
                {
                    line.Add(new ZonePoint(k * 75.0, z0));
                }
                streets.Add(new ZoneStreetInfo
                {
                    Id = s,
                    CentreLine = line,
                    HalfWidth = 8,
                    Flow = 0,
                    Y = 0,
                    ZonedLeft = allZoned,
                    ZonedRight = allZoned,
                });
            }
            return new FlatSource { Lots = lots, Streets = streets };
        }

        [Fact]
        public void IndexFindsEveryOverlappingBoxOnce()
        {
            var rnd = new Random(260);
            var index = new ZoneIndex();
            var boxes = new List<(double X0, double Z0, double X1, double Z1)>();
            for (int id = 0; id < 400; id++)
            {
                double x0 = rnd.NextDouble() * 2000, z0 = rnd.NextDouble() * 2000;
                double x1 = x0 + rnd.NextDouble() * 300, z1 = z0 + rnd.NextDouble() * 300;
                boxes.Add((x0, z0, x1, z1));
                index.Add(id, x0, z0, x1, z1);
            }
            var hits = new List<int>();
            for (int q = 0; q < 300; q++)
            {
                double x0 = rnd.NextDouble() * 2000, z0 = rnd.NextDouble() * 2000;
                double x1 = x0 + rnd.NextDouble() * 60, z1 = z0 + rnd.NextDouble() * 60;
                index.Query(x0, z0, x1, z1, hits);
                var expected = Enumerable.Range(0, boxes.Count)
                    .Where(i => boxes[i].X0 <= x1 && boxes[i].X1 >= x0 && boxes[i].Z0 <= z1 && boxes[i].Z1 >= z0)
                    .ToHashSet();
                Assert.Equal(hits.Count, hits.Distinct().Count());
                // The grid may return more than the boxes that overlap: never fewer.
                Assert.True(expected.IsSubsetOf(hits), $"query {q}");
            }
        }

        [Fact]
        public void IndexClearForgetsEverything()
        {
            var index = new ZoneIndex();
            index.Add(3, 0, 0, 10, 10);
            index.Clear();
            var hits = new List<int>();
            index.Query(0, 0, 10, 10, hits);
            Assert.Empty(hits);
        }

        [Fact]
        public void NoSideWithoutZonePointsIsEverProposed()
        {
            // Street 0 has zone points on the left only; street 1 has none and sits in the same free land.
            var source = BigCity(lotsPerSide: 4, streetCount: 0, allZoned: false);
            var streets = new List<ZoneStreetInfo>
            {
                new ZoneStreetInfo { Id = 0, CentreLine = Line(0, 15), HalfWidth = 8, ZonedLeft = true, ZonedRight = false },
                new ZoneStreetInfo { Id = 1, CentreLine = Line(0, 300), HalfWidth = 8, ZonedLeft = false, ZonedRight = false },
            };
            source.Streets = streets;
            ZoneMapReader reader = RunToEnd(source, TaxClass.LowIncome).Reader;
            Assert.NotNull(reader.Answer);
            foreach (ZonePlace p in reader.Answer.Places)
            {
                Assert.Equal(0, p.Side.StreetId);
                Assert.True(p.Side.Left);
            }
        }

        [Fact]
        public void AStreetWithoutZonePointsGivesNoPlaceAtAll()
        {
            var source = BigCity(lotsPerSide: 4, streetCount: 6, allZoned: false);
            ZoneMapReader reader = RunToEnd(source, TaxClass.LowIncome).Reader;
            Assert.NotNull(reader.Answer);
            Assert.Empty(reader.Answer.Places);
        }

        [Fact]
        public void ReadEndsAndCountsItsChecks()
        {
            ZoneReaderRun run = RunToEnd(BigCity(lotsPerSide: 10, streetCount: 20, allZoned: true), TaxClass.LowIncome);
            Assert.NotNull(run.Reader.Answer);
            Assert.Null(run.Reader.FirstError);
            Assert.True(run.Reader.Checks > 0);
        }

        [Fact]
        public void PC2CitySizeKeepsEachStepUnderAMillisecondAndTheCheckCountSmall()
        {
            // The PC2 city: about 1 600 lots and 364 streets. A first read warms the JIT up. Three measured reads: the best
            // longest step counts, so one garbage collection in a read does not fail the test.
            RunToEnd(BigCity(lotsPerSide: 40, streetCount: 364, allZoned: true), TaxClass.LowIncome);
            FlatSource city = BigCity(lotsPerSide: 40, streetCount: 364, allZoned: true);
            ZoneReaderRun best = null;
            for (int r = 0; r < 3; r++)
            {
                ZoneReaderRun run = RunToEnd(city, TaxClass.LowIncome);
                Assert.NotNull(run.Reader.Answer);
                if (best == null || run.StepMs.Max() < best.StepMs.Max())
                {
                    best = run;
                }
            }
            Assert.True(best.Reader.WorstUnitMs < 1.0, $"longest unit {best.Reader.WorstUnitMs:0.000} ms in stage {best.Reader.WorstUnitStage}");
            Assert.True(best.Reader.Checks < 60_000, $"checks {best.Reader.Checks}");
        }

        [Fact]
        public void ReadWithoutSourceReportsItAndStops()
        {
            var reader = new ZoneMapReader();
            reader.Start(null, TaxClass.LowIncome);
            Assert.False(reader.Running);
            Assert.NotNull(reader.FirstError);
        }

        [Fact]
        public void JobsLimitGrowthWaitsForTheGameToWarmUp()
        {
            var warm = new CityEconomy(null, null, null, Array.Empty<SchoolStats>(), 0f, 50f, 40f) { UnemploymentKnown = false };
            var known = new CityEconomy(null, null, null, Array.Empty<SchoolStats>(), 12f, 50f, 40f);
            Assert.False(GoalCoach.JobsLimitGrowth(warm));
            Assert.True(GoalCoach.JobsLimitGrowth(known));
            Assert.True(new CityEconomy(null, null, null, Array.Empty<SchoolStats>(), 12f, 50f, 40f).UnemploymentKnown);
        }

        private static List<ZonePoint> Line(double x0, double z)
        {
            var line = new List<ZonePoint>();
            for (int k = 0; k <= 8; k++)
            {
                line.Add(new ZonePoint(x0 + k * 75.0, z));
            }
            return line;
        }
    }
}
