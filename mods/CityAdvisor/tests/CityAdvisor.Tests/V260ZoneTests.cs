using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 part A1-A4: where to zone. Votes, land, order, the free strip and the answer.</summary>
    [Collection("Perf")]
    public class V260ZoneTests
    {
        private static ZoneSide Side(float air = 95, float quiet = 95, float security = 90, float nature = 60, float flow = 1f) => new()
        {
            StreetId = 1,
            Left = true,
            At = new ZonePoint(0, 0),
            Land = new float[] { 60, 60, 60 },
            Air = air,
            Quiet = quiet,
            Security = security,
            Nature = nature,
            Flow = flow,
        };

        private static ZoneNeighbours Near(float? commute = 300, float? noElem = 0f, float? noHosp = 0f, int? unemployed = 0, int? residents = 1500, bool? homesNear = false) => new()
        {
            CommuteSeconds = commute,
            NoElementary = noElem,
            NoHospital = noHosp,
            Unemployed = unemployed,
            Residents = residents,
            HomesNear = homesNear,
        };

        private static ZoneVote Vote(TaxClass c, ZoneSide side, ZoneNeighbours near, ZoneFactKind kind) =>
            ZoneRank.Votes(c, side, near).First(r => r.Kind == kind).Vote;

        private static ZonePlace PlaceOf(TaxClass c, ZoneSide side, ZoneNeighbours near) =>
            ZoneRank.Order(c, new[] { (side, near) }, 5).Single();

        [Fact]
        public void CommuteBoundaries()
        {
            TaxClass c = TaxClass.LowIncome;
            Assert.Equal(ZoneVote.For, Vote(c, Side(), Near(commute: 400), ZoneFactKind.Commute));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(), Near(commute: 401), ZoneFactKind.Commute));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(), Near(commute: 799), ZoneFactKind.Commute));
            Assert.Equal(ZoneVote.Against, Vote(c, Side(), Near(commute: 800), ZoneFactKind.Commute));
        }

        [Fact]
        public void AirAndCalmBoundaries()
        {
            TaxClass c = TaxClass.MiddleIncome;
            Assert.Equal(ZoneVote.For, Vote(c, Side(air: 90, quiet: 90), Near(), ZoneFactKind.AirAndCalm));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(air: 89, quiet: 89.8f), Near(), ZoneFactKind.AirAndCalm));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(air: 60, quiet: 60), Near(), ZoneFactKind.AirAndCalm));
            Assert.Equal(ZoneVote.Against, Vote(c, Side(air: 59, quiet: 59.8f), Near(), ZoneFactKind.AirAndCalm));
        }

        [Fact]
        public void SecurityAndNatureBoundaries()
        {
            TaxClass c = TaxClass.HighIncome;
            Assert.Equal(ZoneVote.For, Vote(c, Side(security: 80), Near(), ZoneFactKind.Security));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(security: 50), Near(), ZoneFactKind.Security));
            Assert.Equal(ZoneVote.Against, Vote(c, Side(security: 49.9f), Near(), ZoneFactKind.Security));
            Assert.Equal(ZoneVote.For, Vote(c, Side(nature: 50), Near(), ZoneFactKind.Nature));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(nature: 35), Near(), ZoneFactKind.Nature));
            Assert.Equal(ZoneVote.Against, Vote(c, Side(nature: 34.9f), Near(), ZoneFactKind.Nature));
        }

        [Fact]
        public void SchoolAndHospitalRules()
        {
            TaxClass c = TaxClass.LowIncome;
            Assert.Equal(ZoneVote.For, Vote(c, Side(), Near(noElem: 0.1f, noHosp: 0.1f), ZoneFactKind.SchoolAndHospital));
            Assert.Equal(ZoneVote.Against, Vote(c, Side(), Near(noElem: 0.5f, noHosp: 0f), ZoneFactKind.SchoolAndHospital));
            Assert.Equal(ZoneVote.Neutral, Vote(c, Side(), Near(noElem: 0.2f, noHosp: 0f), ZoneFactKind.SchoolAndHospital));
            // One value null: the other decides.
            Assert.Equal(ZoneVote.For, Vote(c, Side(), Near(noElem: null, noHosp: 0.05f), ZoneFactKind.SchoolAndHospital));
            Assert.Equal(ZoneVote.Unknown, Vote(c, Side(), Near(noElem: null, noHosp: null), ZoneFactKind.SchoolAndHospital));
        }

        [Fact]
        public void MissingServiceIsTheWorstWithElementaryOnTie()
        {
            TaxClass c = TaxClass.LowIncome;
            ZoneReason tie = ZoneRank.Votes(c, Side(), Near(noElem: 0.6f, noHosp: 0.6f)).First(r => r.Kind == ZoneFactKind.SchoolAndHospital);
            Assert.Equal(CoverageService.Elementary, tie.Missing);
            ZoneReason hospital = ZoneRank.Votes(c, Side(), Near(noElem: 0.6f, noHosp: 0.7f)).First(r => r.Kind == ZoneFactKind.SchoolAndHospital);
            Assert.Equal(CoverageService.Hospital, hospital.Missing);
        }

        [Fact]
        public void CompanyRules()
        {
            Assert.Equal(ZoneVote.For, Vote(TaxClass.BasicOffice, Side(), Near(unemployed: 1), ZoneFactKind.Unemployed));
            Assert.Equal(ZoneVote.Neutral, Vote(TaxClass.BasicOffice, Side(), Near(unemployed: 0), ZoneFactKind.Unemployed));
            Assert.Equal(ZoneVote.For, Vote(TaxClass.AdvancedRetail, Side(), Near(residents: 1000), ZoneFactKind.Residents));
            Assert.Equal(ZoneVote.Against, Vote(TaxClass.AdvancedRetail, Side(), Near(residents: 199), ZoneFactKind.Residents));
            Assert.Equal(ZoneVote.Against, Vote(TaxClass.BasicIndustry, Side(), Near(homesNear: true), ZoneFactKind.HomesNear));
            Assert.Equal(ZoneVote.Neutral, Vote(TaxClass.BasicIndustry, Side(), Near(homesNear: false), ZoneFactKind.HomesNear));
            Assert.Equal(ZoneVote.Unknown, Vote(TaxClass.BasicIndustry, Side(), Near(homesNear: null), ZoneFactKind.HomesNear));
        }

        [Fact]
        public void TrafficBelowHalfIsAgainstEverywhere()
        {
            Assert.Equal(ZoneVote.Against, Vote(TaxClass.BasicOffice, Side(flow: 0.4f), Near(), ZoneFactKind.Traffic));
            Assert.Equal(ZoneVote.Neutral, Vote(TaxClass.BasicOffice, Side(flow: 0.5f), Near(), ZoneFactKind.Traffic));
            Assert.Equal(ZoneVote.Against, Vote(TaxClass.LowIncome, Side(flow: 0.4f), Near(), ZoneFactKind.Traffic));
        }

        [Fact]
        public void NullValueIsUnknownAndCountsForNothing()
        {
            ZonePlace withNull = PlaceOf(TaxClass.LowIncome, Side(), Near(commute: null));
            ZonePlace withValue = PlaceOf(TaxClass.LowIncome, Side(), Near(commute: 300));
            Assert.Equal(ZoneVote.Unknown, ZoneRank.Votes(TaxClass.LowIncome, Side(), Near(commute: null)).First(r => r.Kind == ZoneFactKind.Commute).Vote);
            Assert.Equal(withValue.ForCount - 1, withNull.ForCount);
            Assert.Equal(withValue.AgainstCount, withNull.AgainstCount);
            Assert.Null(withNull.Main);
        }

        [Fact]
        public void LandNeedsTheMinimumAndTheRankRange()
        {
            var side = new ZoneSide { Land = new float[] { 46, 46, 39 } };
            Assert.False(ZoneRank.LandFits(side, new ClassLand(40, 0, 9), null));
            var ok = new ZoneSide { Land = new float[] { 45, 46, 47 } };
            Assert.True(ZoneRank.LandFits(ok, new ClassLand(40, 0, 9), null));
            Assert.False(ZoneRank.LandFits(ok, new ClassLand(40, 0, 1), LandRanks.Of(Enumerable.Range(0, 100).Select(i => (float)i))));
        }

        [Fact]
        public void LandRanksFollowTheGameRounding()
        {
            LandRanks ranks = LandRanks.Of(Enumerable.Range(0, 100).Select(i => (float)i));
            Assert.Equal((int?)0, ranks.RankOf(0));
            Assert.Equal((int?)5, ranks.RankOf(55));
            Assert.Equal((int?)9, ranks.RankOf(99));
            Assert.Null(LandRanks.Of(Array.Empty<float>()).RankOf(10));
        }

        [Fact]
        public void FewerAgainstWinsThenMoreForThenMain()
        {
            var zeroAgainst = new ZoneSide { StreetId = 1, Left = true, Land = new float[] { 60, 60, 60 }, Flow = 1f, Air = 95, Quiet = 95, Security = 60, Nature = 40, At = new ZonePoint(0, 0) };
            var oneAgainst = new ZoneSide { StreetId = 2, Left = true, Land = new float[] { 60, 60, 60 }, Flow = 0.1f, Air = 95, Quiet = 95, Security = 95, Nature = 95, At = new ZonePoint(0, 0) };
            var places = ZoneRank.Order(TaxClass.LowIncome, new[] { (oneAgainst, Near(commute: 300)), (zeroAgainst, Near(commute: 500)) }, 5);
            Assert.Equal(1, places[0].Side.StreetId);
            Assert.Equal(0, places[0].AgainstCount);
        }

        [Fact]
        public void OnlyTheBetterSideOfAStreetCounts()
        {
            ZoneSide left = Side();
            ZoneSide right = Side();
            right.Left = false;
            right.Nature = 10;
            IReadOnlyList<ZonePlace> places = ZoneRank.Order(TaxClass.LowIncome, new[] { (right, Near()), (left, Near()) }, 5);
            Assert.Single(places);
            Assert.True(places[0].Side.Left);
        }

        [Fact]
        public void KeepOrderKeepsWhoStays()
        {
            ZonePlace P(int id) => new() { Side = new ZoneSide { StreetId = id, Left = true } };
            var shown = new[] { P(1), P(2), P(3) };
            var next = new[] { P(3), P(1), P(4) };
            IReadOnlyList<ZonePlace> result = ZoneRank.KeepOrder(shown, next);
            Assert.Equal(new[] { 1, 4, 3 }, result.Select(p => p.Side.StreetId).ToArray());
        }

        [Fact]
        public void StraightStreetHasThreeCellsPerSide()
        {
            var line = new[] { new ZonePoint(0, 0), new ZonePoint(100, 0) };
            IReadOnlyList<StripCell> left = FreeStrip.Cells(line, 8f, true);
            IReadOnlyList<StripCell> right = FreeStrip.Cells(line, 8f, false);
            Assert.Equal(3, left.Count);
            Assert.Equal(3, right.Count);
            Assert.All(left, c => Assert.InRange(c.Centre.X, 12.0, 88.0));
            Assert.All(left, c => Assert.True(c.Centre.Z > 9 && c.Centre.Z < 33));
            Assert.All(right, c => Assert.True(c.Centre.Z < -9 && c.Centre.Z > -33));
        }

        [Fact]
        public void TouchesLotCases()
        {
            var line = new[] { new ZonePoint(0, 0), new ZonePoint(100, 0) };
            StripCell cell = FreeStrip.Cells(line, 8f, true)[0];   // cell x from 12 to 36, z from 9 to 33

            var lotInside = new[] { new ZonePoint(20, 15), new ZonePoint(25, 15), new ZonePoint(25, 20), new ZonePoint(20, 20) };
            Assert.True(FreeStrip.TouchesLot(cell, lotInside));

            var lotAround = new[] { new ZonePoint(0, 0), new ZonePoint(100, 0), new ZonePoint(100, 100), new ZonePoint(0, 100) };
            Assert.True(FreeStrip.TouchesLot(cell, lotAround));

            // An L-shaped lot whose notch holds the cell: it does not touch.
            var lShape = new[]
            {
                new ZonePoint(0, 0), new ZonePoint(60, 0), new ZonePoint(60, 40), new ZonePoint(40, 40),
                new ZonePoint(40, 20), new ZonePoint(0, 20),
            };
            // The notch is x 40 to 60 and z above 20 on the left: x 10 to 30 at z 25 to 35 is empty.
            var notchCell = new StripCell(new ZonePoint(10, 25), new ZonePoint(30, 25), new ZonePoint(30, 35), new ZonePoint(10, 35));
            Assert.False(FreeStrip.TouchesLot(notchCell, lShape));
            Assert.True(FreeStrip.TouchesLot(cell, lShape));

            var oneMetreAway = new[] { new ZonePoint(12, 34), new ZonePoint(30, 34), new ZonePoint(30, 40), new ZonePoint(12, 40) };
            Assert.False(FreeStrip.TouchesLot(cell, oneMetreAway));
        }

        [Fact]
        public void TooShortOrEmptyStreetHasNoCells()
        {
            Assert.Empty(FreeStrip.Cells(new[] { new ZonePoint(0, 0), new ZonePoint(40, 0) }, 8f, true));
            Assert.Empty(FreeStrip.Cells(null, 8f, true));
        }

        [Fact]
        public void LongestRunPicksTheFirstLongest()
        {
            var run = FreeStrip.LongestRun(new[] { true, false, true, true, false, true, true });
            Assert.Equal((2, 2), run);
            Assert.Equal((0, 0), FreeStrip.LongestRun(new[] { false, false }));
        }

        [Fact]
        public void AnswerRules()
        {
            Assert.Equal(ZoneAnswerState.FixLots, ZoneAnswer.Of(TaxClass.LowIncome, 3, ZoneCause.Land, 0, null, true).State);
            Assert.Equal(ZoneAnswerState.Places, ZoneAnswer.Of(TaxClass.LowIncome, 3, ZoneCause.Turn, 1, new[] { new ZonePlace() }, true).State);
            ZoneAnswer land = ZoneAnswer.Of(TaxClass.LowIncome, 0, ZoneCause.None, 0, null, false);
            Assert.Equal(ZoneAnswerState.None, land.State);
            Assert.Equal(ZoneMissing.Land, land.Missing);
            ZoneAnswer free = ZoneAnswer.Of(TaxClass.LowIncome, 0, ZoneCause.None, 2, null, true);
            Assert.Equal(ZoneMissing.FreeLand, free.Missing);
        }

        [Fact]
        public void NeighboursNeedThreeHomesNearForShares()
        {
            var homes = new List<ZoneHome>
            {
                new() { At = new ZonePoint(10, 0), Residents = 100, CommuteSeconds = 300, ElementaryUsers = 10, ElementaryUncovered = true },
                new() { At = new ZonePoint(20, 0), Residents = 300, CommuteSeconds = 600, ElementaryUsers = 10 },
            };
            var index = new ZoneNeighbourhood(homes);
            ZoneNeighbours two = index.Of(new ZonePoint(0, 0));
            Assert.Null(two.CommuteSeconds);
            Assert.Null(two.NoElementary);
            Assert.True(two.HomesNear);

            homes.Add(new ZoneHome { At = new ZonePoint(0, 30), Residents = 0 });
            ZoneNeighbours three = new ZoneNeighbourhood(homes).Of(new ZonePoint(0, 0));
            Assert.Equal((100 * 300f + 300 * 600f) / 400f, three.CommuteSeconds.Value, 0.01f);
            Assert.Equal(0.5f, three.NoElementary.Value, 0.001f);
        }

        [Fact]
        public void NeighboursUseTheirOwnDistances()
        {
            var homes = new List<ZoneHome>
            {
                new() { At = new ZonePoint(300, 0), Unemployed = 5, Residents = 50 },    // 300 m: jobs yes, people yes
                new() { At = new ZonePoint(500, 0), Unemployed = 7, Residents = 70 },    // 500 m: jobs no, people yes
                new() { At = new ZonePoint(900, 0), Unemployed = 9, Residents = 90 },    // 900 m: neither
            };
            ZoneNeighbours near = new ZoneNeighbourhood(homes).Of(new ZonePoint(0, 0));
            Assert.Equal(5, near.Unemployed);
            Assert.Equal(120, near.Residents);
        }

        [Fact]
        public void OrderOfFiveThousandStreetsIsFast()
        {
            var rnd = new Random(260);
            var homes = Enumerable.Range(0, 5000)
                .Select(i => new ZoneHome { At = new ZonePoint(rnd.Next(0, 5000), rnd.Next(0, 5000)), Residents = rnd.Next(0, 300), CommuteSeconds = 200 + rnd.Next(0, 800), Unemployed = rnd.Next(0, 20) })
                .ToList();
            var hood = new ZoneNeighbourhood(homes);
            var pairs = new List<(ZoneSide, ZoneNeighbours)>();
            for (int i = 0; i < 5000; i++)
            {
                var side = new ZoneSide
                {
                    StreetId = i,
                    Left = i % 2 == 0,
                    At = new ZonePoint(rnd.Next(0, 5000), rnd.Next(0, 5000)),
                    Land = new float[] { 60, 60, 60 },
                    Air = 80,
                    Quiet = 80,
                    Security = 80,
                    Nature = 50,
                    Flow = 1f,
                };
                pairs.Add((side, hood.Of(side.At)));
            }
            ZoneRank.Order(TaxClass.LowIncome, pairs, 5);   // warm up

            var watch = Stopwatch.StartNew();
            IReadOnlyList<ZonePlace> places = ZoneRank.Order(TaxClass.LowIncome, pairs, 5);
            watch.Stop();
            Assert.Equal(5, places.Count);
            Assert.True(watch.ElapsedMilliseconds < 50, $"Order took {watch.ElapsedMilliseconds} ms");
        }

        [Fact]
        public void HomesJoinByLotIndex()
        {
            var homes = new List<HomeHealthInput> { new() { LotIndex = 7, X = 10, Z = 20, Residents = 50 } };
            var wealth = new List<HomeWealthInput> { new() { LotIndex = 7, CommuteSeconds = 300, Workers = 10, Employed = 7 } };
            var needs = new List<LotNeedSnapshot>
            {
                new LotNeedSnapshot(7, true, 10, 0, 20, new[]
                {
                    new ServiceNeed(CoverageService.Elementary, 40f, -1, 0f),
                    new ServiceNeed(CoverageService.Hospital, 20f, 3, 50f),
                }),
            };
            ZoneHome h = ZoneHomes.From(homes, wealth, needs).Single();
            Assert.Equal(50, h.Residents);
            Assert.Equal(300f, h.CommuteSeconds);
            Assert.Equal(3, h.Unemployed);
            Assert.True(h.ElementaryUncovered);
            Assert.Equal(40f, h.ElementaryUsers);
            Assert.False(h.HospitalUncovered);
        }
    }
}
