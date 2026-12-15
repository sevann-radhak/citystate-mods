using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>The steps of the welcome tour: where it starts, moves and stops.</summary>
    public class WelcomeTourTests
    {
        [Fact]
        public void StartsAtTheFirstStep()
        {
            var tour = new WelcomeTour();
            Assert.Equal(0, tour.Step);
            Assert.True(tour.IsFirst);
            Assert.False(tour.IsLast);
        }

        [Fact]
        public void NextReachesTheLastStep()
        {
            var tour = new WelcomeTour();
            for (int i = 1; i < WelcomeTour.StepCount; i++)
            {
                Assert.True(tour.Next());
                Assert.Equal(i, tour.Step);
            }

            Assert.True(tour.IsLast);
        }

        [Fact]
        public void NextOnTheLastStepIsFalse()
        {
            var tour = new WelcomeTour();
            tour.GoTo(WelcomeTour.StepCount - 1);
            Assert.False(tour.Next());
            Assert.Equal(WelcomeTour.StepCount - 1, tour.Step);
        }

        [Fact]
        public void BackOnTheFirstStepIsFalse()
        {
            var tour = new WelcomeTour();
            Assert.False(tour.Back());
            Assert.Equal(0, tour.Step);
        }

        [Fact]
        public void BackMovesOneStep()
        {
            var tour = new WelcomeTour();
            tour.Next();
            tour.Next();
            Assert.True(tour.Back());
            Assert.Equal(1, tour.Step);
        }

        [Fact]
        public void GoToClampsToTheSteps()
        {
            var tour = new WelcomeTour();
            tour.GoTo(99);
            Assert.Equal(WelcomeTour.StepCount - 1, tour.Step);
            tour.GoTo(-4);
            Assert.Equal(0, tour.Step);
            tour.GoTo(2);
            Assert.Equal(2, tour.Step);
        }

        [Fact]
        public void RestartGoesBackToTheFirstStep()
        {
            var tour = new WelcomeTour();
            tour.GoTo(3);
            tour.Restart();
            Assert.Equal(0, tour.Step);
        }
    }
}
