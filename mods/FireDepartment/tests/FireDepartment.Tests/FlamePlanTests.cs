using System;
using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FlamePlanTests
    {
        private const double TwelveStoreys = 36.0;   // 12 floors
        private const double FourFloors = 12.0;      // 4 floors

        [Fact]
        public void Place_count_is_today_s_count()
        {
            Assert.Equal(4, FlamePlan.PlaceCount(FireLevel.Small, 0));
            Assert.Equal(4, FlamePlan.PlaceCount(FireLevel.Small, 50));
            Assert.Equal(9, FlamePlan.PlaceCount(FireLevel.Moderate, 0));
            Assert.Equal(9, FlamePlan.PlaceCount(FireLevel.Moderate, 2));
            Assert.Equal(14, FlamePlan.PlaceCount(FireLevel.Moderate, 8));
            Assert.Equal(24, FlamePlan.PlaceCount(FireLevel.Moderate, 40));
            Assert.Equal(11, FlamePlan.PlaceCount(FireLevel.Large, 0));   // 9 x 1.25 = 11.25
            Assert.Equal(30, FlamePlan.PlaceCount(FireLevel.Large, 40));  // 24 x 1.25
            Assert.Equal(14, FlamePlan.PlaceCount(FireLevel.Extreme, 0)); // 9 x 1.5 = 13.5, rounded to even
            Assert.Equal(36, FlamePlan.PlaceCount(FireLevel.Extreme, 40)); // 24 x 1.5
        }

        [Fact]
        public void Negative_roof_tiles_are_refused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FlamePlan.PlaceCount(FireLevel.Moderate, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => FlamePlan.Plan(FireLevel.Moderate, -1, 20, 0));
        }

        [Theory]
        [InlineData(FireLevel.Small)]
        [InlineData(FireLevel.Moderate)]
        [InlineData(FireLevel.Large)]
        [InlineData(FireLevel.Extreme)]
        public void Plan_has_the_place_count_for_each_level(FireLevel level)
        {
            IReadOnlyList<FlamePlace> places = FlamePlan.Plan(level, 6, TwelveStoreys, 3);
            Assert.Equal(FlamePlan.PlaceCount(level, 6), places.Count);
        }

        [Fact]
        public void Small_fire_is_thin_smoke_at_one_window_of_the_fire_floor_and_no_roof()
        {
            IReadOnlyList<FlamePlace> places = FlamePlan.Plan(FireLevel.Small, 10, TwelveStoreys, 0);

            Assert.Equal(4, places.Count);
            double share = places[0].HeightShare;
            Assert.Equal((FlamePlan.FireFloor(12, 0) + 0.5) / 12, share, 12);
            foreach (FlamePlace place in places)
            {
                Assert.False(place.OnRoof);
                Assert.False(place.Flames);
                Assert.Equal(0.0, place.FlameSize);
                Assert.Equal(0, place.Side);
                Assert.Equal(share, place.HeightShare, 12);
            }
        }

        [Fact]
        public void Moderate_fire_has_no_roof_places()
        {
            for (int lot = 0; lot < 30; lot++)
            {
                IReadOnlyList<FlamePlace> places = FlamePlan.Plan(FireLevel.Moderate, 12, TwelveStoreys, lot);
                Assert.All(places, place => Assert.False(place.OnRoof));
            }
        }

        [Fact]
        public void Moderate_fire_has_flames_and_smoke_on_the_fire_floor_and_the_floor_above()
        {
            IReadOnlyList<FlamePlace> places = FlamePlan.Plan(FireLevel.Moderate, 6, TwelveStoreys, 5);
            int fireFloor = FlamePlan.FireFloor(12, 5);
            var floors = places.Select(p => (int)Math.Round(p.HeightShare * 12 - 0.5)).Distinct().OrderBy(f => f).ToList();

            Assert.Equal(new[] { fireFloor, fireFloor + 1 }, floors);
            Assert.Contains(places, p => p.Flames);
            Assert.Contains(places, p => !p.Flames);
        }

        [Fact]
        public void Moderate_flame_sizes_are_1_5_on_the_fire_floor_and_3_2_above()
        {
            IReadOnlyList<FlamePlace> places = FlamePlan.Plan(FireLevel.Moderate, 6, TwelveStoreys, 5);
            int fireFloor = FlamePlan.FireFloor(12, 5);

            foreach (FlamePlace place in places.Where(p => p.Flames))
            {
                int floor = (int)Math.Round(place.HeightShare * 12 - 0.5);
                double expected = floor == fireFloor ? 1.5 : 3.2;
                Assert.Equal(expected, place.FlameSize, 12);
            }
            foreach (FlamePlace place in places.Where(p => !p.Flames)) Assert.Equal(0.0, place.FlameSize);
        }

        [Fact]
        public void Large_fire_has_windows_from_the_fire_floor_up_then_the_roof_last()
        {
            IReadOnlyList<FlamePlace> places = FlamePlan.Plan(FireLevel.Large, 20, TwelveStoreys, 7);
            int fireFloor = FlamePlan.FireFloor(12, 7);

            int firstRoof = places.ToList().FindIndex(p => p.OnRoof);
            Assert.True(firstRoof > 0);
            for (int i = 0; i < places.Count; i++) Assert.Equal(i >= firstRoof, places[i].OnRoof);

            double previous = 0.0;
            for (int i = 0; i < firstRoof; i++)
            {
                Assert.True(places[i].HeightShare >= previous - 1e-12, "windows go up");
                previous = places[i].HeightShare;
                Assert.True(places[i].HeightShare >= (fireFloor + 0.5) / 12 - 1e-12, "no window below the fire floor");
            }
        }

        [Fact]
        public void Large_fire_has_flames_of_3_2_at_windows_and_5_on_the_roof()
        {
            IReadOnlyList<FlamePlace> places = FlamePlan.Plan(FireLevel.Large, 20, TwelveStoreys, 7);

            foreach (FlamePlace place in places.Where(p => p.Flames && !p.OnRoof)) Assert.Equal(3.2, place.FlameSize, 12);
            foreach (FlamePlace place in places.Where(p => p.Flames && p.OnRoof)) Assert.Equal(5.0, place.FlameSize, 12);
            Assert.Contains(places, p => p.OnRoof && p.Flames);
        }

        [Fact]
        public void Roof_places_are_at_the_top()
        {
            foreach (FlamePlace place in FlamePlan.Plan(FireLevel.Extreme, 20, TwelveStoreys, 2).Where(p => p.OnRoof))
            {
                Assert.Equal(1.0, place.HeightShare, 12);
            }
        }

        [Fact]
        public void Extreme_fire_has_more_roof_places_than_large()
        {
            int large = FlamePlan.Plan(FireLevel.Large, 20, TwelveStoreys, 7).Count(p => p.OnRoof);
            int extreme = FlamePlan.Plan(FireLevel.Extreme, 20, TwelveStoreys, 7).Count(p => p.OnRoof);

            Assert.True(extreme > large, $"extreme {extreme} should be above large {large}");
        }

        [Fact]
        public void Fire_floor_is_in_the_lower_three_quarters()
        {
            for (int lot = -50; lot < 200; lot++)
            {
                int floor = FlamePlan.FireFloor(8, lot);
                Assert.InRange(floor, 0, 5); // 8 floors: lower 3/4 is 6 floors
            }
        }

        [Fact]
        public void Fire_floor_is_the_same_for_the_same_lot()
        {
            Assert.Equal(FlamePlan.FireFloor(12, 42), FlamePlan.FireFloor(12, 42));
            IReadOnlyList<FlamePlace> first = FlamePlan.Plan(FireLevel.Large, 9, TwelveStoreys, 42);
            IReadOnlyList<FlamePlace> second = FlamePlan.Plan(FireLevel.Large, 9, TwelveStoreys, 42);
            Assert.Equal(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.Equal(first[i].HeightShare, second[i].HeightShare);
                Assert.Equal(first[i].Flames, second[i].Flames);
                Assert.Equal(first[i].Side, second[i].Side);
            }
        }

        [Fact]
        public void One_floor_building_has_all_windows_on_that_floor()
        {
            foreach (FlamePlace place in FlamePlan.Plan(FireLevel.Moderate, 6, 2.5, 4).Where(p => !p.OnRoof))
            {
                Assert.Equal(0.5, place.HeightShare, 12);
            }
            foreach (FlamePlace place in FlamePlan.Plan(FireLevel.Large, 6, 2.9, 4).Where(p => !p.OnRoof))
            {
                Assert.Equal(0.5, place.HeightShare, 12);
            }
        }

        [Fact]
        public void Height_zero_or_nan_counts_as_one_floor()
        {
            Assert.Equal(1, FlamePlan.Floors(0.0));
            Assert.Equal(1, FlamePlan.Floors(double.NaN));
            Assert.Equal(1, FlamePlan.Floors(-5.0));
            Assert.Equal(4, FlamePlan.Floors(FourFloors));
            Assert.Equal(1, FlamePlan.Floors(2.99));
        }

        [Fact]
        public void Side_groups_are_0_or_1_and_small_fires_use_side_0()
        {
            foreach (FlamePlace place in FlamePlan.Plan(FireLevel.Extreme, 20, TwelveStoreys, 9))
            {
                Assert.InRange(place.Side, 0, 1);
            }
            Assert.All(FlamePlan.Plan(FireLevel.Small, 0, TwelveStoreys, 9), place => Assert.Equal(0, place.Side));
        }

        [Fact]
        public void Every_place_is_valid_for_many_buildings_and_levels()
        {
            var random = new Random(7);
            for (int n = 0; n < 300; n++)
            {
                var level = (FireLevel)random.Next(0, 4);
                int roof = random.Next(0, 60);
                double height = random.NextDouble() * 90;
                int lot = random.Next(-1000, 1000);

                IReadOnlyList<FlamePlace> places = FlamePlan.Plan(level, roof, height, lot);

                Assert.Equal(FlamePlan.PlaceCount(level, roof), places.Count);
                foreach (FlamePlace place in places)
                {
                    Assert.InRange(place.HeightShare, 0.0, 1.0);
                    Assert.True(place.FlameSize >= 0.0);
                    if (!place.Flames) Assert.Equal(0.0, place.FlameSize);
                    if (place.OnRoof) Assert.Equal(1.0, place.HeightShare, 12);
                }
            }
        }
    }
}
