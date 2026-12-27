using System;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class EffectsRulesTests
    {
        [Theory]
        [InlineData(EffectsQuality.Low, 1, 300.0, 200.0)]
        [InlineData(EffectsQuality.Normal, 3, 600.0, 600.0)]
        [InlineData(EffectsQuality.High, 3, 900.0, 900.0)]
        [InlineData((EffectsQuality)7, 3, 600.0, 600.0)] // a bad value of a settings file is Normal
        public void The_quality_gives_counts_and_distances(EffectsQuality quality, int fires, double lights, double ladder)
        {
            Assert.Equal(fires, EffectsRules.MaxLitFires(quality));
            Assert.Equal(lights, EffectsRules.FireLightMetres(quality));
            Assert.Equal(ladder, EffectsRules.LadderFarMetres(quality));
        }

        [Theory]
        [InlineData(EffectsQuality.Low, 1, 300.0)]
        [InlineData(EffectsQuality.Normal, 3, 600.0)]
        [InlineData(EffectsQuality.High, 3, 900.0)]
        public void The_light_budget_follows_the_quality_and_keeps_8_lights(EffectsQuality quality, int lit, double range)
        {
            FireLight[] fires = Enumerable.Range(0, 5).Select(i => new FireLight(10.0 * (i + 1), false)).ToArray();
            var chosen = new bool[5];
            Assert.Equal(lit, LightBudget.Assign(fires, 5, 0, chosen, EffectsRules.MaxLitFires(quality), EffectsRules.FireLightMetres(quality)));
            Assert.True(chosen[0]);
            Assert.Equal(1, LightBudget.Assign(new[] { new FireLight(range, false) }, 1, 0, chosen, 3, range));
            Assert.Equal(0, LightBudget.Assign(new[] { new FireLight(range + 1.0, false) }, 1, 0, chosen, 3, range));
            Assert.True(LightBudget.FireSlots(4, EffectsRules.MaxLitFires(quality)) * LightBudget.LightsPerFire + 4 <= LightBudget.TotalLights);
        }

        [Theory]
        [InlineData(199.0, false)]
        [InlineData(201.0, true)]
        [InlineData(double.NaN, true)]
        public void A_ladder_is_far_above_the_distance_of_the_quality(double metres, bool far)
        {
            Assert.Equal(far, LadderPose.IsFar(metres, EffectsRules.LadderFarMetres(EffectsQuality.Low)));
        }

        [Theory]
        [InlineData(FireLevel.Moderate, 3)]
        [InlineData(FireLevel.Moderate, 30)]
        [InlineData(FireLevel.Large, 3)]
        [InlineData(FireLevel.Large, 30)]
        [InlineData(FireLevel.Extreme, 3)]
        [InlineData(FireLevel.Extreme, 30)]
        public void Low_keeps_every_second_flame_place_and_roof_flames(FireLevel level, int roof)
        {
            var plan = FlamePlan.Plan(level, roof, 24.0, 5);
            bool[] used = EffectsRules.UsedPlaces(EffectsQuality.Low, plan);
            var places = plan.Select((place, i) => (place, used: used[i])).ToList();

            Assert.True(places.Where(p => !p.place.Flames).All(p => p.used));
            foreach (bool onRoof in new[] { false, true })
            {
                int flames = places.Count(p => p.place.Flames && p.place.OnRoof == onRoof);
                Assert.Equal((flames + 1) / 2, places.Count(p => p.used && p.place.Flames && p.place.OnRoof == onRoof));
            }
        }

        [Fact]
        public void A_small_plan_and_other_qualities_use_all_places()
        {
            var small = FlamePlan.Plan(FireLevel.Small, 4, 9.0, 1);
            Assert.True(EffectsRules.UsedPlaces(EffectsQuality.Low, small).All(used => used));
            var large = FlamePlan.Plan(FireLevel.Extreme, 30, 30.0, 1);
            Assert.True(EffectsRules.UsedPlaces(EffectsQuality.Normal, large).All(used => used));
            Assert.True(EffectsRules.UsedPlaces(EffectsQuality.High, large).All(used => used));
        }
    }
}
