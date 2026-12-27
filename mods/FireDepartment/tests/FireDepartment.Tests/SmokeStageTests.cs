using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SmokeStageTests
    {
        private const double Limit = 100.0;

        // A fire of 100 s limit, no crew covers it unless arrival is given.
        private static SmokeFacts Burning(double elapsed, double arrival = double.NaN, bool small = false, bool saved = false, bool lost = false)
        {
            return new SmokeFacts(elapsed, Limit, small, arrival, saved, lost);
        }

        [Fact]
        public void A_small_fire_has_thin_smoke_whatever_happens()
        {
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 4, Burning(90, 10, small: true)));
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 4, Burning(90, 10, small: true, saved: true)));
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 4, Burning(90, 10, small: true, lost: true)));
        }

        [Fact]
        public void Burning_without_water_is_thin_until_35_percent_of_the_limit_and_then_thick()
        {
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 4, Burning(0)));
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 4, Burning(34.9)));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 4, Burning(35.0)));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(3, 4, Burning(80)));
        }

        [Fact]
        public void Nobody_coming_the_smoke_is_the_burning_look_and_a_lost_building_ends_thick()
        {
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 4, Burning(60)));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 4, Burning(10, lost: true)));
        }

        [Fact]
        public void The_water_comes_3_seconds_after_the_arrival_and_not_before()
        {
            Assert.Equal(63.0, SmokeStage.WaterTime(60.0), 9);
            Assert.True(double.IsNaN(SmokeStage.WaterTime(double.NaN)));

            // Arrival at 60 s: before 63 s the smoke is the burning look (thick, the fire is past 35 s).
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 4, Burning(62.9, 60)));
        }

        [Fact]
        public void Water_turns_the_outlets_to_steam_one_by_one_in_the_order_of_their_number_over_20_seconds()
        {
            // Water at 63 s, 4 outlets: outlet k turns at 63 + 20 * (k + 1) / 4 = 68, 73, 78, 83 s.
            SmokeFacts facts = Burning(67.9, 60);
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 4, facts));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(1, 4, facts));

            facts = Burning(68.0, 60);
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(0, 4, facts));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(1, 4, facts));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(3, 4, facts));

            facts = Burning(78.0, 60);
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(2, 4, facts));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(3, 4, facts));

            facts = Burning(83.0, 60);
            for (int k = 0; k < 4; k++) Assert.Equal(SmokeLook.Steam, SmokeStage.Look(k, 4, facts));
        }

        [Fact]
        public void An_outlet_that_was_thin_when_the_water_came_turns_to_steam_from_thin()
        {
            // Crew at 10 s: water at 13 s, while the fire is still under 35 %: the outlets were thin.
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 2, Burning(12.9, 10)));
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(0, 2, Burning(13.0, 10)));
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(1, 2, Burning(22.9, 10)));
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(0, 2, Burning(23.0, 10)));
            Assert.Equal(SmokeLook.Thin, SmokeStage.Look(1, 2, Burning(23.0, 10))); // outlet 1 turns at 33 s
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(1, 2, Burning(33.0, 10)));
        }

        [Fact]
        public void A_saved_fire_is_steam_on_every_outlet()
        {
            for (int k = 0; k < 6; k++)
            {
                Assert.Equal(SmokeLook.Steam, SmokeStage.Look(k, 6, Burning(5, 2, saved: true)));
            }
        }

        [Fact]
        public void A_crew_too_late_turns_the_smoke_to_steam_but_a_lost_building_ends_thick()
        {
            // Arrival at 90 s: water at 93 s. At 100 s outlet 0 has turned (98 s), the others not yet.
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(0, 4, Burning(100, 90)));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(3, 4, Burning(100, 90)));

            // The building is lost at 100 s: every outlet is thick, the steam is gone.
            for (int k = 0; k < 4; k++)
            {
                Assert.Equal(SmokeLook.Thick, SmokeStage.Look(k, 4, Burning(100, 90, lost: true)));
            }
        }

        [Fact]
        public void A_lost_building_stays_thick_after_it_was_steam()
        {
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(0, 4, Burning(70, 60)));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 4, Burning(70, 60, lost: true)));
        }

        [Fact]
        public void Outlet_numbers_outside_the_range_do_not_break_the_look()
        {
            SmokeFacts facts = Burning(90, 60);
            Assert.Equal(SmokeLook.Steam, SmokeStage.Look(9, 4, facts));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(0, 0, facts));
            Assert.Equal(SmokeLook.Thick, SmokeStage.Look(-1, 4, Burning(70, 60)));
        }
    }
}
