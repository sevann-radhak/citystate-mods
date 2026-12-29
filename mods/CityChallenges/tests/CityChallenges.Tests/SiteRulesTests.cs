using System.Linq;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The place check of the Great Pyramid: the grid, the edge of the map, the order of the answers and the read clock.</summary>
    public class SiteRulesTests
    {
        private static MonumentModel Pyramid()
        {
            return MonumentModel.Find("pyramid");
        }

        [Fact]
        public void The_grid_has_81_points_and_the_corners_at_turn_0()
        {
            MonumentModel row = Pyramid();
            SitePoint[] points = SiteRules.Points(row, 0, 0, 0);

            Assert.Equal(81, points.Length);
            Assert.Contains(points, p => p.X == row.MinX && p.Z == row.MinZ);
            Assert.Contains(points, p => p.X == row.MaxX && p.Z == row.MinZ);
            Assert.Contains(points, p => p.X == row.MinX && p.Z == row.MaxZ);
            Assert.Contains(points, p => p.X == row.MaxX && p.Z == row.MaxZ);
        }

        [Fact]
        public void At_turn_90_the_local_far_end_of_z_is_on_the_world_plus_x_side()
        {
            MonumentModel row = Pyramid();
            SitePoint[] points = SiteRules.Points(row, 0, 0, 90);

            Assert.Single(points, p => System.Math.Abs(p.X - row.MaxZ) < 1e-6 && System.Math.Abs(p.Z) < 1e-6);
        }

        [Fact]
        public void A_flat_site_is_free()
        {
            SiteResult result = SiteRules.Judge(false, false, false, 5, 5, 10);

            Assert.Equal(SiteAnswer.Free, result.Answer);
            Assert.Equal(0, result.Metres);
        }

        [Fact]
        public void Exactly_the_limit_is_free_and_0_1_more_is_11_metres()
        {
            Assert.Equal(SiteAnswer.Free, SiteRules.Judge(false, false, false, 0, 10.0, 10).Answer);

            SiteResult steep = SiteRules.Judge(false, false, false, 0, 10.1, 10);
            Assert.Equal(SiteAnswer.TooSteep, steep.Answer);
            Assert.Equal(11, steep.Metres);
        }

        [Fact]
        public void A_height_difference_of_25_metres_says_25()
        {
            SiteResult steep = SiteRules.Judge(false, false, false, 0, 25.0, 10);

            Assert.Equal(SiteAnswer.TooSteep, steep.Answer);
            Assert.Equal(25, steep.Metres);
        }

        [Fact]
        public void The_first_true_answer_wins_in_the_order_outside_water_blocked_steep()
        {
            Assert.Equal(SiteAnswer.Outside, SiteRules.Judge(true, true, true, 0, 20, 10).Answer);
            Assert.Equal(SiteAnswer.Water, SiteRules.Judge(false, true, true, 0, 20, 10).Answer);
            Assert.Equal(SiteAnswer.Blocked, SiteRules.Judge(false, false, true, 0, 20, 10).Answer);
            Assert.Equal(SiteAnswer.TooSteep, SiteRules.Judge(false, false, false, 0, 20, 10).Answer);
        }

        [Fact]
        public void One_corner_outside_at_turn_45_while_all_corners_are_inside_at_turn_0()
        {
            MonumentModel row = Pyramid();
            double halfWorld = row.MaxZ; // 102.5: the corner at (MaxX, MaxZ) sits exactly on the edge at turn 0

            Assert.False(SiteRules.IsOutside(SiteRules.Points(row, 0, 0, 0), halfWorld));
            Assert.True(SiteRules.IsOutside(SiteRules.Points(row, 0, 0, 45), halfWorld));
        }

        [Fact]
        public void The_clock_reads_first_then_only_after_0_1_s_and_a_move_of_1_m_or_a_turn()
        {
            var first = new SiteClock();
            Assert.True(first.Due(0, 0, 0, 0));
            Assert.False(first.Due(0, 0, 0, 0.05));

            var still = new SiteClock();
            Assert.True(still.Due(0, 0, 0, 0));
            Assert.False(still.Due(0, 0, 0, 0.2));

            var moved = new SiteClock();
            Assert.True(moved.Due(0, 0, 0, 0));
            Assert.True(moved.Due(1, 0, 0, 0.2));

            var halfMetre = new SiteClock();
            Assert.True(halfMetre.Due(0, 0, 0, 0));
            Assert.True(halfMetre.Due(1, 0, 0, 0.2));
            Assert.False(halfMetre.Due(1.5, 0, 0, 0.5));

            var turned = new SiteClock();
            Assert.True(turned.Due(0, 0, 0, 0));
            Assert.True(turned.Due(0, 0, 5, 0.2));
        }
    }
}
