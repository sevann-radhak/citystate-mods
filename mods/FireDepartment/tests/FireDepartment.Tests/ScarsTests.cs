using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ScarsTests
    {
        private static Scars One(int month = 0)
        {
            var scars = new Scars();
            scars.Add(new Scar(0f, 0f, month));
            return scars;
        }

        [Fact]
        public void A_place_with_a_loss_gives_10_points_at_once()
        {
            Assert.Equal(10.0, One().PointsAt(0f, 0f, 0), 9);
        }

        [Fact]
        public void Points_near_the_place_within_40_m_give_4()
        {
            Scars scars = One();
            Assert.Equal(4.0, scars.PointsAt(20f, 0f, 0), 9);
            Assert.Equal(4.0, scars.PointsAt(0f, 40f, 0), 9);
        }

        [Fact]
        public void Nothing_beyond_40_m()
        {
            Assert.Equal(0.0, One().PointsAt(41f, 0f, 0), 9);
        }

        [Fact]
        public void Half_the_points_after_6_months()
        {
            Scars scars = One();
            Assert.Equal(5.0, scars.PointsAt(0f, 0f, 6), 9);
            Assert.Equal(2.0, scars.PointsAt(20f, 0f, 6), 9);
        }

        [Fact]
        public void Nothing_after_12_months()
        {
            Assert.Equal(0.0, One().PointsAt(0f, 0f, 12), 9);
        }

        [Fact]
        public void Points_before_the_month_of_the_loss_are_zero()
        {
            Assert.Equal(0.0, One(5).PointsAt(0f, 0f, 4), 9);
        }

        [Fact]
        public void The_sum_is_never_above_12()
        {
            var scars = new Scars();
            for (int i = 0; i < 5; i++) scars.Add(new Scar(0f, 0f, 0));
            Assert.Equal(12.0, scars.PointsAt(0f, 0f, 0), 9);
        }

        [Fact]
        public void Prune_removes_the_scars_after_12_months_and_future_ones()
        {
            var scars = new Scars();
            scars.Add(new Scar(0f, 0f, 0));
            scars.Add(new Scar(0f, 0f, 5));
            scars.Add(new Scar(0f, 0f, 20));

            scars.Prune(11);
            Assert.Equal(2, scars.Places.Count);

            scars.Prune(12);
            Assert.Single(scars.Places);
            Assert.Equal(5, scars.Places[0].Month);
        }
    }
}
