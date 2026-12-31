using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Nature;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 C and D: the pure models behind the zone block and the park list.</summary>
    public class V260CDTests
    {
        [Theory]
        [InlineData(TaxClass.BasicRetail)]
        [InlineData(TaxClass.BasicOffice)]
        [InlineData(TaxClass.BasicIndustry)]
        [InlineData(TaxClass.AdvancedRetail)]
        [InlineData(TaxClass.AdvancedOffice)]
        [InlineData(TaxClass.AdvancedIndustry)]
        public void ClassOfSectorIsTheInverseOfSectorOf(TaxClass c)
        {
            int sector = DemandMath.SectorOf(c);
            Assert.Equal(c, DemandMath.ClassOfSector(sector));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(6)]
        public void ClassOfSectorIsNullOutsideTheSixSectors(int sector)
        {
            Assert.Null(DemandMath.ClassOfSector(sector));
        }

        private static ZonePlace Place(bool warning)
        {
            var p = new ZonePlace { Side = new ZoneSide() };
            if (warning)
            {
                p.Against = new[] { new ZoneReason(ZoneFactKind.Commute, ZoneVote.Against, 900f) };
            }
            return p;
        }

        [Fact]
        public void ZoneBlockShowsReadingAndFixLotsAsOneRow()
        {
            ZoneRow reading = Assert.Single(ZoneBlockModel.Rows(new ZoneAnswer { State = ZoneAnswerState.Reading }));
            Assert.Equal(ZoneRowKind.Reading, reading.Kind);
            ZoneRow fix = Assert.Single(ZoneBlockModel.Rows(new ZoneAnswer { State = ZoneAnswerState.FixLots, EmptyLots = 7 }));
            Assert.Equal(ZoneRowKind.FixLots, fix.Kind);
            Assert.Equal(7, fix.EmptyLots);
        }

        [Fact]
        public void ZoneBlockSaysWhyThereIsNoPlace()
        {
            ZoneRow land = Assert.Single(ZoneBlockModel.Rows(new ZoneAnswer { State = ZoneAnswerState.None, Missing = ZoneMissing.Land }));
            Assert.Equal(ZoneRowKind.MissingLand, land.Kind);
            ZoneRow free = Assert.Single(ZoneBlockModel.Rows(new ZoneAnswer { State = ZoneAnswerState.None, Missing = ZoneMissing.FreeLand }));
            Assert.Equal(ZoneRowKind.MissingFreeLand, free.Kind);
        }

        [Fact]
        public void ZonePlacesAreNumberedFromOneWithAtMostFiveRowsAndAWarningForAReasonAgainst()
        {
            var places = new List<ZonePlace> { Place(false), Place(true), Place(false), Place(false), Place(false), Place(false), Place(true) };
            ZoneAnswer answer = ZoneAnswer.Of(TaxClass.LowIncome, 0, ZoneCause.None, places.Count, places, true);
            IReadOnlyList<ZoneRow> rows = ZoneBlockModel.Rows(answer);
            Assert.Equal(ZoneAnswer.MaxPlaces, rows.Count);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, rows.Select(r => r.Number).ToArray());
            Assert.False(rows[0].Warning);
            Assert.True(rows[1].Warning);
        }

        [Fact]
        public void ZoneBlockWithoutAnswerIsEmpty()
        {
            Assert.Empty(ZoneBlockModel.Rows(null));
        }

        private static ParkCard Card(int number, int score, bool exact, params ParkWork[] gains)
        {
            return new ParkCard
            {
                Park = new ParkFacts { X = number * 10f, Z = 5f },
                Number = number,
                Score = score,
                AreaM2 = 400f,
                Level = Severity.Warning,
                Exact = exact,
                Gains = gains.Select(g => new ParkGain(g, 3, 1)).ToList(),
                CanReach = score + 10,
            };
        }

        [Fact]
        public void ParkRowsKeepTheNumberOrderAndShowImprovementsOnlyWhenExact()
        {
            IReadOnlyList<ParkRowModel> rows = ParkListModel.Rows(new[]
            {
                Card(2, 40, exact: true, ParkWork.Trees),
                Card(1, 28, exact: false, ParkWork.Water),
            });
            Assert.Equal(new[] { 1, 2 }, rows.Select(r => r.Number).ToArray());
            Assert.Empty(rows[0].Improvements);
            Assert.Equal(new[] { ParkWork.Trees }, rows[1].Improvements);
            Assert.Equal(400, rows[0].AreaM2);
        }

        [Fact]
        public void ParksNeverCountAsProblems()
        {
            Assert.False(ParkListModel.CountsAsProblem(Card(1, 10, exact: true, ParkWork.Trees)));
            Assert.Equal(2, ParkListModel.ButtonCount(new[] { Card(1, 10, true), Card(2, 20, true) }));
            Assert.Equal(0, ParkListModel.ButtonCount(null));
        }

        [Fact]
        public void ParkSignatureChangesWithTheShownNumbersOnly()
        {
            long a = ParkListModel.Signature(new[] { Card(1, 40, true, ParkWork.Trees) });
            Assert.Equal(a, ParkListModel.Signature(new[] { Card(1, 40, true, ParkWork.Trees) }));
            Assert.NotEqual(a, ParkListModel.Signature(new[] { Card(1, 41, true, ParkWork.Trees) }));
            Assert.NotEqual(a, ParkListModel.Signature(new[] { Card(1, 40, true, ParkWork.Water) }));
        }

        [Fact]
        public void ScanFingerprintChangesWhenAParkMoves()
        {
            ParkFacts Park(float x) => new ParkFacts { X = x, Z = 5f, Cells = 30, Have = new float[6], Wanted = new float[6] };
            ulong a = ScanFingerprint.Of(new AnalysisInput { City = new CityState { GameParks = new[] { Park(10f) } } });
            ulong b = ScanFingerprint.Of(new AnalysisInput { City = new CityState { GameParks = new[] { Park(10f) } } });
            ulong c = ScanFingerprint.Of(new AnalysisInput { City = new CityState { GameParks = new[] { Park(20f) } } });
            Assert.Equal(a, b);
            Assert.NotEqual(a, c);
        }
    }
}
