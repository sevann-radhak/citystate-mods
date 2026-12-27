using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class AftermathTests
    {
        private static VehicleType Engine => Vehicles.All[0];

        private static VehicleType Ladder => Vehicles.All[1];

        [Fact]
        public void The_extra_stay_follows_the_fire_level()
        {
            Assert.Equal(0.0, Aftermath.ExtraStaySeconds(FireLevel.Small, false, false, false));
            Assert.Equal(10.0, Aftermath.ExtraStaySeconds(FireLevel.Moderate, false, false, false));
            Assert.Equal(25.0, Aftermath.ExtraStaySeconds(FireLevel.Large, false, false, false));
            Assert.Equal(40.0, Aftermath.ExtraStaySeconds(FireLevel.Extreme, false, false, false));
        }

        [Fact]
        public void No_aftermath_for_a_small_fire_a_lost_building_a_drill_or_trucks_off()
        {
            Assert.False(Aftermath.Applies(FireLevel.Small, false, false, false));
            Assert.False(Aftermath.Applies(FireLevel.Extreme, true, false, false));
            Assert.False(Aftermath.Applies(FireLevel.Extreme, false, true, false));
            Assert.False(Aftermath.Applies(FireLevel.Extreme, false, false, true));
            Assert.True(Aftermath.Applies(FireLevel.Moderate, false, false, false));

            Assert.Equal(0.0, Aftermath.ExtraStaySeconds(FireLevel.Extreme, true, false, false));
            Assert.Equal(0.0, Aftermath.ExtraStaySeconds(FireLevel.Extreme, false, true, false));
            Assert.Equal(0.0, Aftermath.ExtraStaySeconds(FireLevel.Extreme, false, false, true));
            Assert.Equal(0.0, Aftermath.SteamSeconds(FireLevel.Extreme, true, false, false));
            Assert.Equal(0.0, Aftermath.SteamSeconds(FireLevel.Extreme, false, true, false));
            Assert.Equal(0.0, Aftermath.SteamSeconds(FireLevel.Extreme, false, false, true));
        }

        [Fact]
        public void The_others_leave_5_seconds_apart_with_an_aftermath_and_3_without()
        {
            Assert.Equal(5.0, Aftermath.DepartureGapSeconds(true));
            Assert.Equal(3.0, Aftermath.DepartureGapSeconds(false));
            Assert.Equal(3.0, Aftermath.NormalGapSeconds);
        }

        [Fact]
        public void The_steam_lasts_the_stay_of_the_last_truck_plus_10_seconds()
        {
            // Stay: 5 s plus the extra. Moderate 15 + 10, large 30 + 10, extreme 45 + 10.
            Assert.Equal(25.0, Aftermath.SteamSeconds(FireLevel.Moderate, false, false, false), 9);
            Assert.Equal(40.0, Aftermath.SteamSeconds(FireLevel.Large, false, false, false), 9);
            Assert.Equal(55.0, Aftermath.SteamSeconds(FireLevel.Extreme, false, false, false), 9);
        }

        [Fact]
        public void The_usual_stay_is_5_seconds_as_in_the_trip()
        {
            Assert.Equal(5.0, Aftermath.StaySeconds);
        }

        [Fact]
        public void The_crew_that_stays_is_the_one_with_the_largest_row_start()
        {
            Assert.Equal(1, Aftermath.StayerCrew(new List<double> { 0.0, 12.0, 5.0 }));
            Assert.Equal(2, Aftermath.StayerCrew(new List<double> { 3.0, 0.0, 7.5 }));
            Assert.Equal(0, Aftermath.StayerCrew(new List<double> { 4.0 }));
        }

        [Fact]
        public void On_a_tie_the_later_crew_stays()
        {
            Assert.Equal(1, Aftermath.StayerCrew(new List<double> { 3.0, 3.0 }));
            Assert.Equal(2, Aftermath.StayerCrew(new List<double> { 0.0, 9.0, 9.0 }));
        }

        [Fact]
        public void An_empty_list_of_crews_has_no_stayer_and_null_is_an_error()
        {
            Assert.Equal(-1, Aftermath.StayerCrew(new List<double>()));
            Assert.Throws<ArgumentNullException>(() => Aftermath.StayerCrew(null));
        }

        [Fact]
        public void The_crew_lists_its_ladder_truck_last_so_the_trip_keeps_it()
        {
            // Trip keeps its last vehicle as the one that stays, so the ladder truck must come last in the row.
            IReadOnlyList<VehicleType> crew = Vehicles.For(new FireCall(BuildingKind.Home, 2, 2, 1));
            Assert.Equal(3, crew.Count);
            Assert.Same(Ladder, crew[crew.Count - 1]);

            IReadOnlyList<VehicleType> two = Vehicles.For(new FireCall(BuildingKind.Home, 2, 1, 2));
            Assert.Same(Ladder, two[two.Count - 1]);
            Assert.Same(Engine, two[0]);

            IReadOnlyList<VehicleType> engines = Vehicles.For(new FireCall(BuildingKind.Home, 2, 2, 0));
            Assert.Same(Engine, engines[engines.Count - 1]);
        }

        [Fact]
        public void The_stay_ends_at_once_on_a_new_alert_or_when_the_station_or_the_building_is_gone()
        {
            Assert.True(Aftermath.EndsStayNow(true, false, false));
            Assert.True(Aftermath.EndsStayNow(false, true, false));
            Assert.True(Aftermath.EndsStayNow(false, false, true));
            Assert.False(Aftermath.EndsStayNow(false, false, false));
        }
    }
}
