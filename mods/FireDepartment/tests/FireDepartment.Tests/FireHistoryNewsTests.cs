using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireHistoryNewsTests
    {
        private static FireEvent Fire(int month, FireOutcome outcome, bool landmark = false, BuildingKind kind = BuildingKind.Home) =>
            new FireEvent(month, outcome, NoCover.None, 1f, 2f, kind, landmark);

        [Fact]
        public void Kept_months_are_24()
        {
            var h = new FireHistory();
            for (int month = 0; month <= 24; month++) h.Count(month, FireOutcome.Saved);

            Assert.Equal(0, h.Between(0, 0).Fires); // month 0 is out: 25 months were counted
            Assert.Equal(24, h.Between(1, 24).Fires);
        }

        [Fact]
        public void Last12Months_is_unchanged_with_24_kept()
        {
            var h = new FireHistory();
            for (int month = 0; month <= 24; month++) h.Count(month, FireOutcome.Saved);

            Assert.Equal(12, h.Last12Months(24).Fires); // months 13 to 24
        }

        [Fact]
        public void Between_includes_both_ends()
        {
            var h = new FireHistory();
            h.Count(11, FireOutcome.Saved);
            h.Count(12, FireOutcome.Saved);
            h.Count(23, FireOutcome.Lost);
            h.Count(24, FireOutcome.Damaged);

            YearNumbers year = h.Between(12, 23);
            Assert.Equal(2, year.Fires);
            Assert.Equal(1, year.Saved);
            Assert.Equal(1, year.Lost);
        }

        [Fact]
        public void Lost_and_landmark_fires_are_notable_newest_first()
        {
            var h = new FireHistory();
            h.AddEvent(Fire(1, FireOutcome.Saved));
            h.AddEvent(Fire(2, FireOutcome.Lost));
            h.AddEvent(Fire(3, FireOutcome.Saved, landmark: true));
            h.AddEvent(Fire(4, FireOutcome.Damaged));

            Assert.Equal(new[] { 3, 2 }, h.Notable.Select(e => e.Month).ToArray());
        }

        [Fact]
        public void Notable_is_at_most_30_and_keeps_the_newest()
        {
            var h = new FireHistory();
            for (int month = 1; month <= 35; month++) h.AddEvent(Fire(month, FireOutcome.Lost));

            Assert.Equal(30, h.Notable.Count);
            Assert.Equal(35, h.Notable[0].Month);
            Assert.Equal(6, h.Notable[29].Month);
        }

        [Fact]
        public void Notable_keeps_a_lost_building_after_the_five_newest_events_are_gone()
        {
            var h = new FireHistory();
            h.AddEvent(Fire(1, FireOutcome.Lost));
            for (int month = 2; month <= 8; month++) h.AddEvent(Fire(month, FireOutcome.Saved));

            Assert.Equal(5, h.Events.Count);
            Assert.Single(h.Notable);
            Assert.Equal(1, h.Notable[0].Month);
        }

        [Fact]
        public void Saved_fires_without_landmark_are_not_notable()
        {
            var h = new FireHistory();
            h.AddEvent(Fire(1, FireOutcome.Saved));
            h.AddEvent(Fire(2, FireOutcome.Damaged));

            Assert.Empty(h.Notable);
        }

        [Fact]
        public void Landmark_is_false_by_default()
        {
            Assert.False(Fire(1, FireOutcome.Saved).Landmark);
            Assert.True(Fire(1, FireOutcome.Saved, landmark: true).Landmark);
        }
    }
}
