using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The "last month" amounts must not show money of another path, or money that was not paid.</summary>
    public class PathAmountTests
    {
        private static RewardsState Paid()
        {
            return new RewardsState
            {
                HighestLevel = 3, Path = PathIds.Industry, PathMonth = 100, LastPaidMonth = 200,
                LastPath = 1550, LastInterest = 310, LastFestival = 40
            };
        }

        [Fact]
        public void A_new_choice_clears_the_old_paths_amount_and_keeps_the_paid_month()
        {
            RewardsState state = Paid();

            PathsRules.Choose(state, PathIds.Commerce, 201);

            Assert.Equal(PathIds.Commerce, state.Path);
            Assert.Equal(201, state.PathMonth);
            Assert.True(state.AskedPath);
            Assert.Equal(0, state.LastPath);
            Assert.Equal(310, state.LastInterest);
            Assert.Equal(200, state.LastPaidMonth);
        }

        [Fact]
        public void A_month_with_benefits_off_shows_zero_and_does_not_move_the_paid_month()
        {
            RewardsState state = Paid();

            PathsStep step = PathsMonth.Run(state, null, 3, false, false);

            Assert.Equal(0, step.PaymentTotal);
            Assert.Equal(0, state.LastPath);
            Assert.Equal(0, state.LastInterest);
            Assert.Equal(0, state.LastFestival);
            Assert.Equal(200, state.LastPaidMonth);
        }

        [Fact]
        public void A_month_that_was_already_paid_keeps_its_amounts()
        {
            RewardsState state = Paid();

            PathsStep step = PathsMonth.Run(state, new PathReading { TotalMonths = 200 }, 3, true, false);

            Assert.Equal(0, step.PaymentTotal);
            Assert.Equal(1550, state.LastPath);
            Assert.Equal(310, state.LastInterest);
        }
    }
}
