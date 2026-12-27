using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ReportCardTests
    {
        [Theory]
        [InlineData(FireOutcome.Saved, 0.0, ReportResult.Saved)]
        [InlineData(FireOutcome.Saved, 1.0, ReportResult.Damaged)]
        [InlineData(FireOutcome.Damaged, 0.0, ReportResult.Damaged)]
        [InlineData(FireOutcome.Lost, 1.0, ReportResult.Lost)]
        public void The_result_is_that_of_the_fire_message(FireOutcome outcome, double damage, ReportResult result)
        {
            Assert.Equal(result, ReportCard.Result(outcome, damage));
        }

        [Theory]
        [InlineData(false, false, ReportResult.Saved, true)]
        [InlineData(false, true, ReportResult.Saved, false)]
        [InlineData(false, true, ReportResult.Damaged, true)]
        [InlineData(false, true, ReportResult.Lost, true)]
        [InlineData(true, false, ReportResult.Lost, false)]
        public void The_messages_option_decides_whether_the_card_shows(bool none, bool losses, ReportResult result, bool shows)
        {
            Assert.Equal(shows, ReportCard.Shows(none, losses, result));
        }

        [Theory]
        [InlineData(NoCover.NoStation, false, 0.0, 0.0, ExplainReason.NoStation)]
        [InlineData(NoCover.StationClosed, false, 0.0, 0.0, ExplainReason.StationClosed)]
        [InlineData(NoCover.NoRoad, false, 0.0, 0.0, ExplainReason.NoRoad)]
        [InlineData(NoCover.None, true, 150.0, 100.0, ExplainReason.SlowStation)]
        [InlineData(NoCover.None, false, 100.0, 100.0, ExplainReason.FarStation)]
        [InlineData(NoCover.None, false, 40.0, 100.0, ExplainReason.SlowStation)] // quality 50 %
        public void A_loss_has_a_reason(NoCover noCover, bool allBusy, double arrival, double quality, ExplainReason reason)
        {
            double control = quality == 100.0 || allBusy ? 20.0 : 60.0;
            double station = arrival == 40.0 ? 50.0 : quality;
            Explanation? why = ReportCard.Reason(ReportResult.Lost, noCover, allBusy, arrival, control, 130.0, station);
            Assert.Equal(reason, why?.Reason);
        }

        [Fact]
        public void A_saved_building_has_no_advice_and_a_close_call_has_one()
        {
            Assert.Null(ReportCard.Reason(ReportResult.Saved, NoCover.None, false, 90.0, 20.0, 130.0, 100.0));
            Assert.Equal(ExplainReason.Other, ReportCard.Reason(ReportResult.Damaged, NoCover.None, false, 50.0, 20.0, 130.0, 100.0)?.Reason);
        }

        [Fact]
        public void A_crew_that_needed_more_time_than_the_fire_gave_did_not_arrive()
        {
            Assert.True(ReportCard.Arrived(100.0, 90.0));
            Assert.False(ReportCard.Arrived(100.0, 130.0));
        }
    }
}
