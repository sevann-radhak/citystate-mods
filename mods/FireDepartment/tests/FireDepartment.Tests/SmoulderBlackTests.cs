using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SmoulderBlackTests
    {
        private const double Limit = 60.0;

        [Fact]
        public void Black_starts_at_sixty_percent_of_the_limit_without_a_crew()
        {
            Assert.False(FireScene.SmoulderIsBlack(0.6 * Limit - 0.001, Limit, double.NaN));
            Assert.True(FireScene.SmoulderIsBlack(0.6 * Limit, Limit, double.NaN));
            Assert.True(FireScene.SmoulderIsBlack(Limit, Limit, double.NaN));
        }

        [Fact]
        public void A_crew_before_sixty_percent_keeps_the_smoulder_grey()
        {
            double arrival = 0.5 * Limit;
            Assert.False(FireScene.SmoulderIsBlack(0.5 * Limit, Limit, arrival));
            Assert.False(FireScene.SmoulderIsBlack(Limit, Limit, arrival));
        }

        [Fact]
        public void A_crew_after_sixty_percent_does_not_undo_the_black()
        {
            double arrival = 0.9 * Limit;
            Assert.True(FireScene.SmoulderIsBlack(0.6 * Limit, Limit, arrival));
            Assert.True(FireScene.SmoulderIsBlack(0.95 * Limit, Limit, arrival));
            Assert.False(FireScene.SmoulderIsBlack(0.59 * Limit, Limit, arrival));
        }

        [Fact]
        public void No_limit_is_never_black_and_nan_time_is_never_black()
        {
            Assert.False(FireScene.SmoulderIsBlack(10.0, 0.0, double.NaN));
            Assert.False(FireScene.SmoulderIsBlack(double.NaN, Limit, double.NaN));
        }

        [Fact]
        public void Black_matches_the_flames_of_the_scene_within_one_step()
        {
            var scenes = SmoulderScenes(200);
            Assert.Equal(200, scenes.Count);
            const int steps = 100; // 1 % of the limit each step
            int checkedSteps = 0;
            foreach (FireScene scene in scenes)
            {
                for (int k = 0; k <= steps + 20; k++)
                {
                    double share = k / (double)steps;
                    double elapsed = share * Limit;
                    double intensity = Math.Min(1.0, 0.25 + 0.75 * share);
                    scene.OpenCounts(intensity, out _, out int flames);
                    bool black = FireScene.SmoulderIsBlack(elapsed, Limit, double.NaN);
                    if (black != (flames > 0))
                    {
                        // Allowed only at the step of 60 %, where the flame count rounds up one step later.
                        Assert.True(Math.Abs(share - 0.6) < 1.0 / steps + 1e-9, $"Mismatch at share {share}");
                    }
                    checkedSteps++;
                }
            }
            Assert.True(checkedSteps > 0);
        }

        private static List<FireScene> SmoulderScenes(int wanted)
        {
            var found = new List<FireScene>();
            for (int lot = 0; lot < 2000 && found.Count < wanted; lot++)
            {
                foreach (int floors in new[] { 2, 3, 4, 5, 9 })
                {
                    var facts = new SceneFacts(BuildingKind.Home, false, FireLevel.Moderate, lot % 30, floors * FlamePlan.FloorMetres, lot, 6, Limit);
                    FireScene scene = FireScene.Of(facts);
                    if (scene.Character == FireCharacter.Smoulder && found.Count < wanted) found.Add(scene);
                }
            }
            return found;
        }
    }
}
