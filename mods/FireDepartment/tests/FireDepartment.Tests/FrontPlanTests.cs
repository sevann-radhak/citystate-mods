using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FrontPlanTests
    {
        private static bool[] All(int width) => Enumerable.Repeat(true, width).ToArray();

        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        public void A_lot_of_one_column_keeps_none(int entrance)
        {
            Assert.Empty(FrontPlan.Columns(All(1), 1, entrance));
        }

        [Fact]
        public void A_lot_of_two_columns_keeps_the_one_that_is_not_the_entrance()
        {
            Assert.Equal(new List<int> { 1 }, FrontPlan.Columns(All(2), 2, 0));
            Assert.Equal(new List<int> { 0 }, FrontPlan.Columns(All(2), 2, 1));
            Assert.Equal(new List<int> { 0 }, FrontPlan.Columns(All(2), 2, -1));
        }

        [Fact]
        public void A_lot_of_three_columns_keeps_one_next_to_the_entrance()
        {
            Assert.Equal(new List<int> { 0 }, FrontPlan.Columns(All(3), 3, 1)); // distance equal: the lower column
            Assert.Equal(new List<int> { 1 }, FrontPlan.Columns(All(3), 3, 0));
            Assert.Equal(new List<int> { 0 }, FrontPlan.Columns(All(3), 3, -1));
        }

        [Fact]
        public void The_neighbours_of_the_entrance_come_first()
        {
            Assert.Equal(new List<int> { 1, 2 }, FrontPlan.Columns(All(4), 4, 0));
            Assert.Equal(new List<int> { 1, 3 }, FrontPlan.Columns(All(4), 4, 2));
        }

        [Fact]
        public void A_lot_of_eight_columns_keeps_four_nearest_to_the_entrance()
        {
            Assert.Equal(new List<int> { 2, 4, 1, 5 }, FrontPlan.Columns(All(8), 8, 3));
            Assert.Equal(new List<int> { 0, 1, 2, 3 }, FrontPlan.Columns(All(8), 8, -1));
        }

        [Fact]
        public void A_column_without_a_building_is_not_kept()
        {
            bool[] building = { false, true, false, true };
            Assert.Equal(new List<int> { 1, 3 }, FrontPlan.Columns(building, 4, 0));
            Assert.Equal(new List<int> { 3 }, FrontPlan.Columns(new[] { false, false, false, true }, 4, 0));
            Assert.Empty(FrontPlan.Columns(new bool[4], 4, 1));
        }

        [Fact]
        public void Widths_1_to_8_with_each_entrance_keep_the_right_number_and_never_the_entrance()
        {
            for (int width = 1; width <= 8; width++)
            {
                int most = width < 2 ? 0 : width == 2 ? 1 : System.Math.Min(BayPlan.MostBays, width - 2);
                for (int entrance = -1; entrance < width; entrance++)
                {
                    List<int> columns = FrontPlan.Columns(All(width), width, entrance);
                    Assert.Equal(most, columns.Count);
                    Assert.DoesNotContain(entrance, columns);
                    Assert.Equal(columns.Distinct().Count(), columns.Count);
                    Assert.All(columns, x => Assert.InRange(x, 0, width - 1));
                }
            }
        }

        [Fact]
        public void Each_column_without_a_building_is_left_out_for_any_width_and_entrance()
        {
            bool[] building = { true, false, true, false, true, false, true, false };
            for (int entrance = -1; entrance < 8; entrance++)
            {
                List<int> columns = FrontPlan.Columns(building, 8, entrance);
                Assert.All(columns, x => Assert.True(building[x]));
                int candidates = Enumerable.Range(0, 8).Count(x => building[x] && x != entrance);
                Assert.Equal(System.Math.Min(BayPlan.MostBays, candidates), columns.Count);
            }
        }
    }
}
