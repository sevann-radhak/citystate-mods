using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class LightBudgetTests
    {
        private static int Assign(FireLight[] fires, int truckLights, out bool[] lit)
        {
            lit = new bool[fires.Length];
            return LightBudget.Assign(fires, fires.Length, truckLights, lit);
        }

        private static FireLight[] Unlit(params double[] distances)
        {
            var fires = new FireLight[distances.Length];
            for (int i = 0; i < fires.Length; i++) fires[i] = new FireLight(distances[i], false);
            return fires;
        }

        [Fact]
        public void Four_truck_lights_leave_room_for_two_fires()
        {
            Assert.Equal(2, LightBudget.FireSlots(4));
            Assert.Equal(2, LightBudget.FireSlots(7)); // more than 4 truck lights count as 4
        }

        [Fact]
        public void Two_or_no_truck_lights_leave_room_for_three_fires()
        {
            Assert.Equal(3, LightBudget.FireSlots(2));
            Assert.Equal(3, LightBudget.FireSlots(0));
            Assert.Equal(3, LightBudget.FireSlots(-3));
        }

        [Fact]
        public void The_budget_is_8_lights_in_all()
        {
            Assert.Equal(8, LightBudget.TotalLights);
            Assert.Equal(4, LightBudget.MaxTruckLights);
            Assert.Equal(2, LightBudget.LightsPerFire);
            Assert.Equal(3, LightBudget.MaxFires);
            Assert.Equal(600.0, LightBudget.RangeMetres);
        }

        [Fact]
        public void The_nearest_fires_get_the_lights_with_four_truck_lights()
        {
            int lit = Assign(Unlit(300, 100, 200, 50), 4, out bool[] flags);

            Assert.Equal(2, lit);
            Assert.Equal(new[] { false, true, false, true }, flags);
        }

        [Fact]
        public void At_most_three_fires_get_lights()
        {
            int lit = Assign(Unlit(10, 20, 30, 40, 50), 0, out bool[] flags);

            Assert.Equal(3, lit);
            Assert.Equal(new[] { true, true, true, false, false }, flags);
        }

        [Fact]
        public void Fires_above_600_metres_get_no_lights_even_with_free_slots()
        {
            int lit = Assign(Unlit(601, 900, 600.0), 0, out bool[] flags);

            Assert.Equal(1, lit);
            Assert.Equal(new[] { false, false, true }, flags);
        }

        [Fact]
        public void Bad_distances_get_no_lights()
        {
            int lit = Assign(Unlit(double.NaN, 150), 0, out bool[] flags);

            Assert.Equal(1, lit);
            Assert.Equal(new[] { false, true }, flags);
        }

        [Fact]
        public void A_lit_fire_keeps_its_lights_against_a_fire_that_is_not_20_percent_nearer()
        {
            // Two slots. The lit fire at 100 m counts as 80 m. Unlit fires at 90 m and 85 m: the 85 m fire takes a slot, the 90 m does not
            // beat the lit fire, so without the rule the 100 m fire would be out.
            var fires = new[] { new FireLight(100, true), new FireLight(90, false), new FireLight(85, false) };
            int lit = Assign(fires, 4, out bool[] flags);

            Assert.Equal(2, lit);
            Assert.Equal(new[] { true, false, true }, flags);
        }

        [Fact]
        public void A_fire_20_percent_nearer_takes_the_place_of_a_lit_fire()
        {
            // Three slots. The lit fire at 100 m counts as 80 m. A fire at 79 m is more than 20 % nearer and takes a slot before it;
            // the 90 m fire is left out.
            var fires = new[] { new FireLight(100, true), new FireLight(90, false), new FireLight(85, false), new FireLight(79, false) };
            int lit = Assign(fires, 2, out bool[] flags);

            Assert.Equal(3, lit);
            Assert.Equal(new[] { true, false, true, true }, flags);
        }

        [Fact]
        public void Out_of_range_a_lit_fire_loses_its_lights()
        {
            var fires = new[] { new FireLight(700, true), new FireLight(400, false) };
            int lit = Assign(fires, 4, out bool[] flags);

            Assert.Equal(1, lit);
            Assert.Equal(new[] { false, true }, flags);
        }

        [Fact]
        public void Only_count_fires_are_looked_at_and_the_other_flags_are_not_touched()
        {
            var fires = Unlit(100, 200, 300);
            var flags = new[] { false, false, true, true };
            int lit = LightBudget.Assign(fires, 2, 4, flags);

            Assert.Equal(2, lit);
            Assert.Equal(new[] { true, true, true, true }, flags);
        }

        [Fact]
        public void A_count_bigger_than_the_arrays_is_an_error_and_null_is_an_error()
        {
            var fires = Unlit(100);
            Assert.Throws<ArgumentOutOfRangeException>(() => LightBudget.Assign(fires, 2, 0, new bool[2]));
            Assert.Throws<ArgumentNullException>(() => LightBudget.Assign(null, 0, 0, new bool[1]));
            Assert.Throws<ArgumentNullException>(() => LightBudget.Assign(fires, 1, 0, null));
        }

        [Fact]
        public void Never_more_than_8_real_lights_whatever_the_truck_and_fire_counts()
        {
            for (int trucks = 0; trucks <= 8; trucks++)
            {
                for (int count = 0; count <= 12; count++)
                {
                    var fires = new FireLight[count];
                    for (int i = 0; i < count; i++) fires[i] = new FireLight(10.0 + 37.0 * i, i % 3 == 0);

                    var flags = new bool[count];
                    int lit = LightBudget.Assign(fires, count, trucks, flags);

                    int lights = Math.Min(LightBudget.MaxTruckLights, trucks) + lit * LightBudget.LightsPerFire;
                    Assert.True(lights <= LightBudget.TotalLights, $"{lights} lights with {trucks} trucks and {count} fires");
                    Assert.True(lit <= LightBudget.MaxFires);
                }
            }
        }
    }
}
