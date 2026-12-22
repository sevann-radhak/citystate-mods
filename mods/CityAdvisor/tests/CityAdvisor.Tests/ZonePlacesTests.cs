using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 parte 4B: "Ver dónde" (design 4.3, 4.9.8). The streets, the causes and the texts.</summary>
    public class ZonePlacesTests
    {
        private static TextFormatter English() => new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        private static ZoneStreet Street(int id, double x = 0, double z = 0) => new() { Id = id, Centre = new ZonePoint(x, z) };

        /// <summary>Lots around the street's centre: <paramref name="fitting"/> of <paramref name="total"/> fit, all 10 m away.</summary>
        private static IEnumerable<ZoneLot> Lots(int total, int fitting, double x = 0, double z = 0) =>
            Enumerable.Range(0, total).Select(i => new ZoneLot { At = new ZonePoint(x + 10 + i, z), Fits = i < fitting });

        private static IEnumerable<ZonePeople> People(int count, double x = 0, double z = 0) =>
            count > 0 ? new[] { new ZonePeople { At = new ZonePoint(x + 20, z), People = count } } : new ZonePeople[0];

        [Fact]
        public void AStreetNeedsThreeLotsNear()
        {
            var picks = ZonePlaces.Pick(new[] { Street(1) }, Lots(2, 2), People(50));
            Assert.Empty(picks);
        }

        [Fact]
        public void AStreetNeedsHalfTheLotsToFit()
        {
            Assert.Empty(ZonePlaces.Pick(new[] { Street(1) }, Lots(4, 1), People(50)));
            Assert.Single(ZonePlaces.Pick(new[] { Street(1) }, Lots(4, 2), People(50)));
        }

        [Fact]
        public void LotsFartherThan150MetresDoNotCount()
        {
            var far = Lots(5, 5, x: 200);
            Assert.Empty(ZonePlaces.Pick(new[] { Street(1) }, far, People(50)));
        }

        [Fact]
        public void AStreetWithNoPeopleNearIsLeftOut()
        {
            Assert.Empty(ZonePlaces.Pick(new[] { Street(1) }, Lots(5, 5), People(0)));
        }

        [Fact]
        public void PeopleFartherThan400MetresDoNotCount()
        {
            var far = new[] { new ZonePeople { At = new ZonePoint(500, 0), People = 90 } };
            Assert.Empty(ZonePlaces.Pick(new[] { Street(1) }, Lots(5, 5), far));
        }

        [Fact]
        public void StreetsAreSortedByThePeopleNearMostFirst()
        {
            var streets = new[] { Street(1, 0, 0), Street(2, 1000, 0) };
            var lots = Lots(5, 5).Concat(Lots(5, 5, x: 1000));
            var people = People(10).Concat(People(40, x: 1000));
            var picks = ZonePlaces.Pick(streets, lots, people);
            Assert.Equal(new[] { 2, 1 }, picks.Select(p => p.StreetId).ToArray());
            Assert.Equal(40, picks[0].People);
        }

        [Fact]
        public void AtMostFiveStreetsAreMarked()
        {
            var streets = Enumerable.Range(1, 7).Select(i => Street(i, i * 1000, 0));
            var lots = Enumerable.Range(1, 7).SelectMany(i => Lots(5, 5, x: i * 1000));
            var people = Enumerable.Range(1, 7).SelectMany(i => People(i, x: i * 1000));
            Assert.Equal(5, ZonePlaces.Pick(streets, lots, people).Count);
        }

        [Fact]
        public void NoStreetsGivesNoPick()
        {
            Assert.Empty(ZonePlaces.Pick(new ZoneStreet[0], Lots(5, 5), People(10)));
        }

        [Fact]
        public void TheCauseOfALotIsTheFirstLineNotMet()
        {
            LotCheckResult road = LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = LotMissing.Road, Classes = new ClassFacts[0] });
            Assert.Equal(ZoneCause.Access, ZoneAdvice.CauseOf(road));
            Assert.Equal(ZoneCause.None, ZoneAdvice.CauseOf(LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = LotMissing.None, Classes = new ClassFacts[0] })));
        }

        [Fact]
        public void TheMostCommonCauseWins()
        {
            ZoneCause[] causes = { ZoneCause.Demand, ZoneCause.Turn, ZoneCause.Turn, ZoneCause.Land, ZoneCause.None };
            Assert.Equal(ZoneCause.Turn, ZoneAdvice.MostCommon(causes));
            Assert.Equal(ZoneCause.None, ZoneAdvice.MostCommon(new[] { ZoneCause.None }));
        }

        [Fact]
        public void ATieGoesToTheFirstCauseOfTheOrder()
        {
            Assert.Equal(ZoneCause.Access, ZoneAdvice.MostCommon(new[] { ZoneCause.Demand, ZoneCause.Access }));
        }

        [Fact]
        public void TheWaitCauseSaysFillThemFirst()
        {
            Assert.Equal("You already have 4 empty lots for low income. Fill them first.",
                ZoneAdvice.EmptyLine(4, "low income", ZoneCause.Turn, English()));
        }

        [Fact]
        public void AnotherCauseNamesIt()
        {
            Assert.Equal("You already have 4 empty lots for low income. Most of them wait for this: more demand.",
                ZoneAdvice.EmptyLine(4, "low income", ZoneCause.Demand, English()));
        }

        private static CityAdvisor.src.Core.Transit.RoadSnapshot Road(int index, float x, float z, bool highway = false, bool pedestrian = false) =>
            new()
            {
                Index = index,
                Start = new CityAdvisor.src.Core.Transit.MapPoint(x - 5, 1f, z),
                Mid = new CityAdvisor.src.Core.Transit.MapPoint(x, 2f, z),
                End = new CityAdvisor.src.Core.Transit.MapPoint(x + 5, 3f, z),
                IsHighway = highway,
                IsPedestrian = pedestrian,
            };

        [Fact]
        public void StreetsComeFromTheMiddleOfTheRoadWithoutFreewaysOrPedestrianStreets()
        {
            var roads = new[] { Road(1, 10, 20), Road(2, 30, 40, highway: true), Road(3, 50, 60, pedestrian: true), Road(1, 10, 20) };
            var streets = ZonePlaces.StreetsOf(roads);
            Assert.Single(streets);
            Assert.Equal(1, streets[0].Id);
            Assert.Equal(10, streets[0].Centre.X);
            Assert.Equal(20, streets[0].Centre.Z);
            Assert.Equal(2f, streets[0].Y);
        }

        [Fact]
        public void TheMarksFollowThePicksInOrder()
        {
            var streets = ZonePlaces.StreetsOf(new[] { Road(1, 0, 0), Road(2, 1000, 0) });
            var picks = new[]
            {
                new ZonePick { StreetId = 2, People = 40 },
                new ZonePick { StreetId = 1, People = 10 },
                new ZonePick { StreetId = 9, People = 5 },
            };
            var marks = ZonePlaces.TargetsOf(picks, streets);
            Assert.Equal(2, marks.Count);
            Assert.Equal(1000f, marks[0].X);
            Assert.Equal(2f, marks[0].Y);
            Assert.Equal(0f, marks[1].X);
        }

        [Fact]
        public void TheAreasLineNamesTheClassAndThePeople()
        {
            Assert.Equal("The marked streets have land that fits high income, and 40 people without a job near. Look for free land beside them.",
                ZoneAdvice.AreasLine("high income", 40, English()));
        }
    }
}
