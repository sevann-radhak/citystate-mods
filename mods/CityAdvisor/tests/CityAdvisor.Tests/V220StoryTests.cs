using System;
using System.Linq;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.2.0 block 1: the story reader's rules, without the game.</summary>
    public class V220StoryTests
    {
        // ---------- Slots and position ----------

        [Fact]
        public void SlotsKeepTheIndicesOfTheMembersThatAreNotZero()
        {
            Assert.Equal(new[] { 1, 3 }, HomeStory.Slots(new[] { 0, 5, 0, 3 }).ToArray());
        }

        [Fact]
        public void SlotsOfAllZeroAreEmpty()
        {
            Assert.Empty(HomeStory.Slots(new[] { 0, 0, 0 }));
        }

        [Theory]
        [InlineData(-1, 3, 0)]
        [InlineData(0, 3, 0)]
        [InlineData(2, 3, 2)]
        [InlineData(7, 3, 2)]
        [InlineData(0, 0, -1)]
        [InlineData(4, 0, -1)]
        public void ClampPositionStaysInTheList(int position, int count, int expected)
        {
            Assert.Equal(expected, HomeStory.ClampPosition(position, count));
        }

        // ---------- Work ----------

        [Fact]
        public void NotCountedWhenNoOneWorksAndThereIsNoJob()
        {
            Assert.Equal(StoryWork.NotCounted, HomeStory.WorkOf(0, false));
        }

        [Fact]
        public void WorksWhenThereIsAJobEvenWithZeroWorkersCounted()
        {
            Assert.Equal(StoryWork.Works, HomeStory.WorkOf(0, true));
            Assert.Equal(StoryWork.Works, HomeStory.WorkOf(1, true));
            Assert.Equal(StoryWork.Works, HomeStory.WorkOf(2, true));
        }

        [Fact]
        public void NoJobWhenTheyWorkButHaveNoJob()
        {
            Assert.Equal(StoryWork.NoJob, HomeStory.WorkOf(2, false));
        }

        [Fact]
        public void WorksWhenTheyWorkAndHaveAJob()
        {
            Assert.Equal(StoryWork.Works, HomeStory.WorkOf(2, true));
        }

        // ---------- Place ----------

        [Theory]
        [InlineData("AR", "Elementary", StoryPlace.Education)]
        [InlineData("AR", "HighSchool", StoryPlace.Education)]
        [InlineData("AR", "University", StoryPlace.Education)]
        [InlineData("AR", "PrivateElementary", StoryPlace.Education)]
        [InlineData("AR", "PrivateHighSchool", StoryPlace.Education)]
        [InlineData("BO", "Hospital", StoryPlace.Hospital)]
        [InlineData("BO", "Police", StoryPlace.Police)]
        [InlineData("BO", "Fire", StoryPlace.Fire)]
        [InlineData("POL", "Prison", StoryPlace.PublicService)]
        [InlineData("BR", "None", StoryPlace.Shop)]
        [InlineData("AR", "None", StoryPlace.Shop)]
        [InlineData("BO", "None", StoryPlace.Office)]
        [InlineData("AO", "None", StoryPlace.Office)]
        [InlineData("BI", "None", StoryPlace.Industry)]
        [InlineData("AI", "None", StoryPlace.Industry)]
        [InlineData("POL", "None", StoryPlace.PublicService)]
        [InlineData("XX", "Unknown", StoryPlace.PublicService)]
        public void PlaceFollowsTheServiceThenTheEstate(string estate, string service, StoryPlace expected)
        {
            Assert.Equal(expected, HomeStory.PlaceOf(estate, service));
        }

        // ---------- Trip ----------

        [Fact]
        public void BusRiderWithCommuteOneIsBusNotWalk()
        {
            Assert.Equal(StoryTrip.Bus, HomeStory.TripOf(true, 1, 1));
        }

        [Fact]
        public void RailRiderIsRail()
        {
            Assert.Equal(StoryTrip.Rail, HomeStory.TripOf(true, 0, 2));
        }

        [Fact]
        public void WalkerIsWalk()
        {
            Assert.Equal(StoryTrip.Walk, HomeStory.TripOf(true, 1, 0));
        }

        [Fact]
        public void DriverIsCar()
        {
            Assert.Equal(StoryTrip.Car, HomeStory.TripOf(true, 0, 0));
        }

        [Fact]
        public void UnknownModeIsUnknown()
        {
            Assert.Equal(StoryTrip.Unknown, HomeStory.TripOf(true, 3, 0));
        }

        [Fact]
        public void NoJobIsUnknownTrip()
        {
            Assert.Equal(StoryTrip.Unknown, HomeStory.TripOf(false, 0, 2));
        }

        // ---------- Minutes ----------

        [Theory]
        [InlineData(null)]
        [InlineData(float.NaN)]
        [InlineData(0f)]
        [InlineData(-5f)]
        [InlineData(7201f)]
        [InlineData(10000f)]
        public void MinutesAreNullWhenTheTimeCannotBeRead(float? seconds)
        {
            Assert.Null(HomeStory.Minutes(seconds));
        }

        [Theory]
        [InlineData(20f, 1)]
        [InlineData(89f, 1)]
        [InlineData(90f, 2)]
        [InlineData(1260f, 21)]
        public void MinutesRoundAwayFromZeroAndAreAtLeastOne(float seconds, int expected)
        {
            Assert.Equal(expected, HomeStory.Minutes(seconds));
        }

        // ---------- Jam ----------

        [Fact]
        public void JamIsTheDifferenceForACar()
        {
            Assert.Equal(8, HomeStory.JamMinutes(StoryTrip.Car, 1260f, 780f));
        }

        [Fact]
        public void JamIsNullForABus()
        {
            Assert.Null(HomeStory.JamMinutes(StoryTrip.Bus, 1260f, 780f));
        }

        [Fact]
        public void JamIsNullWhenTheDifferenceIsUnderAMinute()
        {
            Assert.Null(HomeStory.JamMinutes(StoryTrip.Car, 100f, 80f));
        }

        [Fact]
        public void JamIsNullWhenTheFreeTimeIsLongerThanTheRealOne()
        {
            Assert.Null(HomeStory.JamMinutes(StoryTrip.Car, 600f, 900f));
        }

        [Fact]
        public void JamIsNullForAOneMinuteTrip()
        {
            Assert.Null(HomeStory.JamMinutes(StoryTrip.Car, 80f, 15f));
        }

        [Fact]
        public void JamLeavesAtLeastOneMinuteOfRoad()
        {
            Assert.Equal(2, HomeStory.JamMinutes(StoryTrip.Car, 180f, 20f));
            Assert.Equal(8, HomeStory.JamMinutes(StoryTrip.Car, 660f, 180f));
        }

        [Fact]
        public void TrafficIsNeverTheWholeTrip()
        {
            for (float real = 60f; real <= 1200f; real += 30f)
            {
                foreach (float free in new[] { 10f, 30f, real / 2f, real - 10f })
                {
                    int? jam = HomeStory.JamMinutes(StoryTrip.Car, real, free);
                    int? total = HomeStory.Minutes(real);
                    Assert.True(jam == null || jam.Value < total.Value, real + " s with " + free + " s free");
                }
            }
        }

        // ---------- School ----------

        [Fact]
        public void NoSchoolLotIsNone()
        {
            Assert.Equal(StorySchool.None, HomeStory.SchoolOf(-1, 50f));
        }

        [Fact]
        public void UnknownUseIsUnknown()
        {
            Assert.Equal(StorySchool.Unknown, HomeStory.SchoolOf(5, null));
        }

        [Fact]
        public void UseOfExactlyOneHundredIsOk()
        {
            Assert.Equal(StorySchool.Ok, HomeStory.SchoolOf(5, 100f));
        }

        [Fact]
        public void UseAboveOneHundredIsFull()
        {
            Assert.Equal(StorySchool.Full, HomeStory.SchoolOf(5, 100.1f));
        }

        // ---------- Brake ----------

        [Fact]
        public void NoJobWinsOverEverything()
        {
            var home = Home(HomeClass.High, 100f);
            Assert.Equal(StoryBrake.NoJob, HomeStory.BrakeOf(StoryWork.NoJob, home));
        }

        [Fact]
        public void ReadyWhenTheHouseholdCanMoveUp()
        {
            var home = Home(HomeClass.Low, 50f);
            Assert.Equal(StoryBrake.Ready, HomeStory.BrakeOf(StoryWork.Works, home));
        }

        [Fact]
        public void BrakeMatchesTheWealthViewWhenNotReady()
        {
            // The jobs row is the weakest: 0.42 * P is far below its best of 42.
            var home = Home(HomeClass.Low, 10f);
            WealthRow? expected = HomeWealth.MainBrake(home);
            Assert.NotNull(expected);
            Assert.Equal(StoryBrake.Jobs, HomeStory.BrakeOf(StoryWork.Works, home));
        }

        [Fact]
        public void NullHomeGivesNoBrake()
        {
            Assert.Equal(StoryBrake.None, HomeStory.BrakeOf(StoryWork.Works, null));
        }

        private static HomeWealthInput Home(HomeClass c, float gameWealth)
        {
            return new HomeWealthInput { Class = c, GameWealth = gameWealth, Productivity = 10f, TaxScore = 60f, HomeValue = 40f };
        }

        // ---------- The "now" line ----------

        [Fact]
        public void WaitingAtStopIsWaitingForTheBus()
        {
            Assert.Equal("agent_waiting_bus", HomeStory.NowKeyOf("WaitingAtStop", 3, true, true, "go", "at"));
        }

        [Fact]
        public void ParkedGoingToWorkIsAtHome()
        {
            Assert.Equal("agent_at_home", HomeStory.NowKeyOf("Parked", 0, true, false, "go", "at"));
        }

        [Fact]
        public void ParkedNotGoingToWorkWithActivityIsTheActivity()
        {
            Assert.Equal("at", HomeStory.NowKeyOf("Parked", 0, false, true, "go", "at"));
        }

        [Fact]
        public void ParkedNotGoingToWorkWithoutActivityIsAtWork()
        {
            Assert.Equal("agent_at_work", HomeStory.NowKeyOf("Parked", 0, false, false, "go", "at"));
        }

        [Fact]
        public void LocalWithPathStepIsTreatedAsParked()
        {
            Assert.Equal("agent_at_work", HomeStory.NowKeyOf("Local", 2, false, false, "go", "at"));
        }

        [Fact]
        public void GoingWithActivityIsTheGoingKey()
        {
            Assert.Equal("go", HomeStory.NowKeyOf("Moving", 0, true, true, "go", "at"));
        }

        [Fact]
        public void GoingToWorkWithoutActivityIsGoingToWork()
        {
            Assert.Equal("agent_going_to_work", HomeStory.NowKeyOf("Moving", 0, true, false, "go", "at"));
        }

        [Fact]
        public void GoingHomeIsGoingHome()
        {
            Assert.Equal("agent_going_home", HomeStory.NowKeyOf("Moving", 0, false, false, "go", "at"));
        }
    }
}
