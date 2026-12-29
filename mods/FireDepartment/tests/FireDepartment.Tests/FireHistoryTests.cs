using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireHistoryTests
    {
        private static FireEvent Event(int month) => new FireEvent(month, FireOutcome.Saved, NoCover.None, 1f, 2f, BuildingKind.Shop);

        [Fact]
        public void Window_is_12_months_from_month_minus_11()
        {
            var h = new FireHistory();
            h.Count(0, FireOutcome.Saved);
            h.Count(11, FireOutcome.Saved);
            h.Count(11, FireOutcome.Lost);
            h.Count(11, FireOutcome.Damaged); // a fire, but not saved and not lost

            Assert.Equal(new YearNumbers(4, 2, 1), h.Last12Months(11)); // months 0 to 11
            Assert.Equal(new YearNumbers(3, 1, 1), h.Last12Months(12)); // months 1 to 12: month 0 is out
        }

        [Fact]
        public void Older_months_are_deleted_when_the_city_moves_on()
        {
            var h = new FireHistory();
            h.Count(0, FireOutcome.Lost);
            h.Count(24, FireOutcome.Lost); // 24 months are kept: month 0 is now out
            Assert.Equal(1, h.Last12Months(24).Fires);
            Assert.Equal(0, h.Last12Months(5).Fires);
        }

        [Fact]
        public void Events_are_newest_first_and_at_most_five()
        {
            var h = new FireHistory();
            for (int month = 1; month <= 7; month++) h.AddEvent(Event(month));
            Assert.Equal(5, h.Events.Count);
            Assert.Equal(new[] { 7, 6, 5, 4, 3 }, h.Events.Select(e => e.Month).ToArray());
        }

        [Fact]
        public void Immunity_lasts_24_months_exactly()
        {
            var h = new FireHistory();
            h.RememberFire(3, 10);
            Assert.True(h.IsImmune(3, 10));
            Assert.True(h.IsImmune(3, 33));
            Assert.False(h.IsImmune(3, 34));
            Assert.False(h.IsImmune(4, 20)); // another lot
        }

        [Fact]
        public void Hold_lasts_6_months_exactly()
        {
            var h = new FireHistory();
            h.HoldLot(5, 10);
            Assert.True(h.IsHeld(5, 10));
            Assert.True(h.IsHeld(5, 15));
            Assert.False(h.IsHeld(5, 16));
            Assert.True(h.HasHeldLots(15));
            Assert.False(h.HasHeldLots(16));
        }

        [Fact]
        public void Older_month_than_the_stored_month_gives_false_without_error()
        {
            var h = new FireHistory();
            h.RememberFire(4, 50);
            h.HoldLot(4, 50);
            Assert.False(h.IsImmune(4, 40));
            Assert.False(h.IsHeld(4, 45));
        }

        [Fact]
        public void Forget_removes_the_lot_from_both_lists()
        {
            var h = new FireHistory();
            h.RememberFire(6, 10);
            h.HoldLot(6, 10);
            h.Forget(6);
            Assert.False(h.IsImmune(6, 11));
            Assert.False(h.IsHeld(6, 11));
            Assert.False(h.HasHeldLots(11));
        }

        [Fact]
        public void Prune_removes_only_entries_without_effect()
        {
            var h = new FireHistory();
            h.RememberFire(1, 0);
            h.HoldLot(2, 0);

            h.Prune(5); // both still have an effect at month 5 (the hold ends at month 6)
            Assert.True(h.IsImmune(1, 5));
            Assert.True(h.IsHeld(2, 5));

            h.Prune(6); // the hold has no effect any more: removed; the immunity still has
            Assert.False(h.IsHeld(2, 5));
            Assert.True(h.IsImmune(1, 10));

            h.Prune(30); // the immunity has no effect any more: removed
            Assert.False(h.IsImmune(1, 10));
            Assert.False(h.HasHeldLots(5));
        }

        [Fact]
        public void Prune_keeps_entries_of_a_later_fire_when_the_month_is_older()
        {
            var h = new FireHistory();
            h.RememberFire(1, 50);
            h.Prune(10); // month before the stored month: keep
            Assert.False(h.IsImmune(1, 10));
            Assert.True(h.IsImmune(1, 50));
        }

        [Fact]
        public void Months_held_count_down_from_6_and_are_0_outside_the_hold()
        {
            var h = new FireHistory();
            Assert.Equal(0, h.MonthsHeld(3, 10));

            h.HoldLot(3, 10);
            Assert.Equal(0, h.MonthsHeld(3, 9));  // before the loss
            Assert.Equal(6, h.MonthsHeld(3, 10));
            Assert.Equal(5, h.MonthsHeld(3, 11));
            Assert.Equal(1, h.MonthsHeld(3, 15));
            Assert.Equal(0, h.MonthsHeld(3, 16));
        }
    }
}
