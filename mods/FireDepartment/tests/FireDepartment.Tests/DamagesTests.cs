using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DamagesTests
    {
        [Fact]
        public void Share_of_a_damaged_lot_is_there_in_its_built_month()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(1, 10, 3, 0.5));
            Assert.Equal(0.5, damages.ShareOf(1, 10, 3), 9);
        }

        [Fact]
        public void Share_falls_after_the_fire_and_is_0_after_the_repair()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(1, 0, 0, 0.5));
            Assert.Equal(0.4, damages.ShareOf(1, 0, 1), 9);
            Assert.Equal(0.0, damages.ShareOf(1, 0, 5), 9);
        }

        [Fact]
        public void No_entry_or_another_built_month_gives_0()
        {
            var damages = new Damages();
            Assert.Equal(0.0, damages.ShareOf(1, 0, 0), 9);

            damages.Add(new DamagedLot(1, 10, 0, 0.5));
            Assert.Equal(0.0, damages.ShareOf(1, 12, 0), 9);
            Assert.Equal(0.0, damages.ShareOf(2, 10, 0), 9);
        }

        [Fact]
        public void Add_replaces_the_entry_of_the_same_lot()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(3, 10, 0, 0.2));
            damages.Add(new DamagedLot(3, 10, 5, 0.6)); // the old one is repaired by then

            Assert.Single(damages.Lots);
            Assert.Equal(5, damages.Lots[0].Month);
            Assert.Equal(0.6, damages.Lots[0].Share, 9);
        }

        [Fact]
        public void Add_keeps_the_larger_share_now_with_the_new_month()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(3, 10, 0, 0.9));
            damages.Add(new DamagedLot(3, 10, 1, 0.2)); // old share now: 0.9 x (1 - 1/9) = 0.8

            Assert.Single(damages.Lots);
            Assert.Equal(1, damages.Lots[0].Month);
            Assert.Equal(0.8, damages.Lots[0].Share, 9);
        }

        [Fact]
        public void Add_with_another_built_month_replaces_the_entry()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(3, 10, 0, 0.9));
            damages.Add(new DamagedLot(3, 12, 1, 0.2));

            Assert.Single(damages.Lots);
            Assert.Equal(12, damages.Lots[0].BuiltMonth);
            Assert.Equal(0.2, damages.Lots[0].Share, 9);
        }

        [Fact]
        public void Add_ignores_zero_negative_nan_and_no_lot()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(1, 0, 0, 0.0));
            damages.Add(new DamagedLot(2, 0, 0, -0.3));
            damages.Add(new DamagedLot(3, 0, 0, double.NaN));
            damages.Add(new DamagedLot(-1, 0, 0, 0.5));
            Assert.Empty(damages.Lots);
        }

        [Fact]
        public void Prune_removes_repaired_entries_and_entries_from_the_future()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(1, 0, 0, 0.5));   // repaired after 5 months
            damages.Add(new DamagedLot(2, 0, 2, 0.1));   // repaired after 2 months
            damages.Add(new DamagedLot(3, 0, 20, 0.3));  // from the future

            damages.Prune(4);
            Assert.Single(damages.Lots);
            Assert.Equal(1, damages.Lots[0].Lot);

            damages.Prune(5);
            Assert.Empty(damages.Lots);
        }

        [Fact]
        public void Forget_removes_the_entry_of_a_lot()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(1, 0, 0, 0.5));
            damages.Add(new DamagedLot(2, 0, 0, 0.5));

            damages.Forget(1);
            Assert.Single(damages.Lots);
            Assert.Equal(0.0, damages.ShareOf(1, 0, 0), 9);
            Assert.Equal(0.5, damages.ShareOf(2, 0, 0), 9);

            damages.Forget(99); // nothing there: no error
            Assert.Single(damages.Lots);
        }

        [Fact]
        public void Months_left_count_down_to_the_repair_and_are_0_after()
        {
            var damages = new Damages();
            damages.Add(new DamagedLot(1, 10, 0, 0.5)); // 1 + ceil(8 x 0.5) = 5 months
            Assert.Equal(5, damages.MonthsLeft(1, 10, 0));
            Assert.Equal(4, damages.MonthsLeft(1, 10, 1));
            Assert.Equal(0, damages.MonthsLeft(1, 10, 5));
        }

        [Fact]
        public void Months_left_are_0_without_an_entry_or_for_another_built_month()
        {
            var damages = new Damages();
            Assert.Equal(0, damages.MonthsLeft(1, 10, 0));

            damages.Add(new DamagedLot(1, 10, 0, 0.5));
            Assert.Equal(0, damages.MonthsLeft(1, 12, 0));
        }
    }
}
