using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class LadderPoseTests
    {
        private const double Stowed = 10.0;
        private const double Step = 0.01;

        // Ladder straight ahead (+z) at a wall 20 m away, building 20 m high: the tip goes to 15 m high and 17 m out.
        private static LadderOutput Ahead(LadderPose pose) => pose.Solve(20.0, 0.0, 1.0, 20.0, Stowed);

        // Runs the ladder on site with the fire burning for this many seconds, in small steps.
        private static void Burn(ref LadderPose pose, double seconds)
        {
            for (double t = 0; t < seconds - 1e-9; t += Step) pose.Step(Step, true, false);
        }

        [Fact]
        public void A_new_ladder_is_stowed_and_lies_on_the_truck()
        {
            var pose = new LadderPose();
            LadderOutput output = Ahead(pose);

            Assert.Equal(LadderPhase.Stowed, pose.Phase);
            Assert.Equal(0.0, pose.Position);
            Near.Assert(0.0, output.Turn, 1e-9);
            Near.Assert(0.0, output.Raise, 1e-9);
            Near.Assert(Stowed, output.Length, 1e-9);
            Near.Assert(0.0, output.TipY, 1e-9);
            Near.Assert(Stowed, output.TipZ, 1e-9);
            Assert.False(output.Spraying);
        }

        [Fact]
        public void The_ladder_rises_in_6_seconds_on_site_while_the_fire_burns()
        {
            var pose = new LadderPose();
            pose.Step(5.5, true, false);
            Assert.Equal(LadderPhase.Raising, pose.Phase);

            pose.Step(0.6, true, false); // 6.1 s
            Assert.Equal(LadderPhase.Up, pose.Phase);
            Near.Assert(1.0, pose.Position, 1e-9);
        }

        [Fact]
        public void The_turn_comes_first_then_the_raise()
        {
            var pose = new LadderPose();
            LadderOutput ahead = pose.Solve(20.0, 1.0, 0.0, 20.0, Stowed); // wall to the right: heading 90 degrees
            Assert.Equal(0.0, ahead.Turn, 9);

            pose.Step(1.0, true, false); // first sixth of the time: half of the first third
            LadderOutput half = pose.Solve(20.0, 1.0, 0.0, 20.0, Stowed);
            Near.Assert(45.0, half.Turn, 1e-6);
            Near.Assert(0.0, half.Raise, 1e-6);
            Near.Assert(Stowed, half.Length, 1e-6);

            pose.Step(1.0, true, false); // 2 s: the first third is done, the turn is full
            LadderOutput turned = pose.Solve(20.0, 1.0, 0.0, 20.0, Stowed);
            Near.Assert(90.0, turned.Turn, 1e-6);
            Near.Assert(0.0, turned.Raise, 1e-6);

            pose.Step(4.0, true, false); // up
            LadderOutput up = pose.Solve(20.0, 1.0, 0.0, 20.0, Stowed);
            Near.Assert(90.0, up.Turn, 1e-6);
            Assert.True(up.Raise > 40.0);
        }

        [Fact]
        public void Up_the_tip_is_three_metres_before_the_wall_at_0_75_of_the_building_height()
        {
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            LadderOutput output = Ahead(pose);

            // 20 m high building: tip at 15 m high, 3 m before the wall at 20 m, so 17 m out.
            Near.Assert(15.0, output.TipY, 1e-6);
            Near.Assert(17.0, output.TipZ, 1e-6);
            Near.Assert(0.0, output.TipX, 1e-6);
            Near.Assert(Math.Atan2(15.0, 17.0) * 180.0 / Math.PI, output.Raise, 1e-6);
            Near.Assert(Math.Sqrt(17.0 * 17.0 + 15.0 * 15.0), output.Length, 1e-6);
            Assert.True(output.Spraying);
        }

        [Fact]
        public void The_angle_is_capped_at_75_degrees_and_the_tip_stays_out_of_the_wall()
        {
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            LadderOutput output = pose.Solve(8.0, 0.0, 1.0, 60.0, Stowed); // wanted: 5 m out, 45 m high

            Near.Assert(75.0, output.Raise, 1e-6);
            Assert.True(output.TipZ <= 5.0 + 1e-6, $"tip {output.TipZ} m out: inside the wall margin");
            Assert.True(output.Length <= 30.0 + 1e-9);
            Assert.True(output.Length >= Stowed - 1e-9);
        }

        [Fact]
        public void The_length_is_never_more_than_30_metres_and_never_less_than_stowed()
        {
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            LadderOutput tall = pose.Solve(20.0, 0.0, 1.0, 200.0, Stowed);
            Near.Assert(30.0, tall.Length, 1e-9);
            Near.Assert(75.0, tall.Raise, 1e-9);

            LadderOutput none = pose.Solve(20.0, 0.0, 1.0, 0.0, Stowed); // no building above the pivot: lies as far as it can
            Assert.True(none.Length >= Stowed - 1e-9);
            Near.Assert(0.0, none.TipY, 1e-9);
        }

        [Fact]
        public void Bad_numbers_do_not_break_the_pose()
        {
            var pose = new LadderPose();
            pose.Step(double.NaN, true, false);
            pose.Step(double.PositiveInfinity, true, false);
            Assert.Equal(0.0, pose.Position, 9); // no time passed: no movement
            Assert.Equal(LadderPhase.Raising, pose.Phase); // on site and the fire burns: the rise starts
            Assert.Equal(0.0, pose.SecondsOnSite, 9);

            LadderOutput output = pose.Solve(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            Assert.False(double.IsNaN(output.Length));
            Assert.False(double.IsNaN(output.TipZ));
            Assert.False(double.IsNaN(output.Turn));
        }

        [Fact]
        public void Only_in_the_state_Up_the_water_comes_from_the_tip()
        {
            var pose = new LadderPose();
            Assert.False(Ahead(pose).Spraying);

            Burn(ref pose, 3.0);
            Assert.Equal(LadderPhase.Raising, pose.Phase);
            Assert.False(Ahead(pose).Spraying);

            Burn(ref pose, 3.5);
            Assert.Equal(LadderPhase.Up, pose.Phase);
            Assert.True(Ahead(pose).Spraying);

            pose.Step(0.5, true, true);
            Assert.Equal(LadderPhase.Lowering, pose.Phase);
            Assert.False(Ahead(pose).Spraying);
        }

        [Fact]
        public void Fire_out_while_rising_lowers_from_where_the_ladder_is()
        {
            var pose = new LadderPose();
            Burn(ref pose, 3.0);
            double before = pose.Position;
            LadderOutput stopped = Ahead(pose);

            pose.Step(0.0, true, true); // the fire goes out now
            Assert.Equal(LadderPhase.Lowering, pose.Phase);
            LadderOutput after = Ahead(pose);

            Near.Assert(stopped.Turn, after.Turn, 1e-9);
            Near.Assert(stopped.Raise, after.Raise, 1e-9);
            Near.Assert(stopped.Length, after.Length, 1e-9);
            Near.Assert(stopped.TipY, after.TipY, 1e-9);
            Near.Assert(stopped.TipZ, after.TipZ, 1e-9);
            Near.Assert(before, pose.Position, 1e-9);
        }

        [Fact]
        public void Fire_out_at_every_moment_of_the_rise_gives_no_jump_and_no_rise_back_while_it_lowers()
        {
            for (double at = 0.0; at <= 6.0 + 1e-9; at += 0.05)
            {
                var pose = new LadderPose();
                Burn(ref pose, at);
                LadderOutput before = Ahead(pose);

                pose.Step(0.0, true, true);
                LadderOutput after = Ahead(pose);
                Near.Assert(before.Raise, after.Raise, 1e-9);
                Near.Assert(before.Turn, after.Turn, 1e-9);
                Near.Assert(before.Length, after.Length, 1e-9);
                Near.Assert(before.TipZ, after.TipZ, 1e-9);
                Near.Assert(before.TipY, after.TipY, 1e-9);

                double raise = after.Raise;
                for (double t = 0; t < 6.0; t += Step)
                {
                    pose.Step(Step, true, true);
                    LadderOutput now = Ahead(pose);
                    Assert.True(now.Raise <= raise + 1e-9, $"raise went up while lowering, at {at} s");
                    raise = now.Raise;
                }
                Assert.Equal(LadderPhase.Stowed, pose.Phase);
            }
        }

        [Fact]
        public void Stepping_in_small_steps_the_pose_never_jumps_in_angle_length_turn_or_tip()
        {
            // Rise, the fire goes out at 3.2 s, the fire comes back at 4.5 s, then out for good. Every change is small.
            var pose = new LadderPose();
            LadderOutput previous = pose.Solve(20.0, 1.0, 1.0, 20.0, Stowed);
            double clock = 0.0;
            while (clock < 12.0)
            {
                bool fire = clock < 3.2 || (clock >= 4.5 && clock < 7.0);
                pose.Step(Step, true, !fire);
                clock += Step;

                LadderOutput now = pose.Solve(20.0, 1.0, 1.0, 20.0, Stowed);
                Assert.True(Math.Abs(now.Turn - previous.Turn) <= 1.5, $"turn jumped at {clock} s");
                Assert.True(Math.Abs(now.Raise - previous.Raise) <= 0.5, $"raise jumped at {clock} s");
                Assert.True(Math.Abs(now.Length - previous.Length) <= 0.2, $"length jumped at {clock} s");
                Assert.True(Math.Abs(now.TipY - previous.TipY) <= 0.5, $"tip height jumped at {clock} s");
                Assert.True(Math.Abs(now.TipZ - previous.TipZ) <= 0.5, $"tip distance jumped at {clock} s");
                Assert.True(Math.Abs(now.TipX - previous.TipX) <= 0.5, $"tip side jumped at {clock} s");
                previous = now;
            }
            Assert.Equal(LadderPhase.Stowed, pose.Phase);
        }

        [Fact]
        public void Lowering_takes_5_seconds_from_up()
        {
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            Assert.Equal(LadderPhase.Up, pose.Phase);

            pose.Step(4.9, true, true);
            Assert.Equal(LadderPhase.Lowering, pose.Phase);

            pose.Step(0.2, true, true); // 5.1 s
            Assert.Equal(LadderPhase.Stowed, pose.Phase);
            Near.Assert(0.0, pose.Position, 1e-9);
        }

        [Fact]
        public void When_the_fire_comes_back_while_lowering_the_ladder_rises_from_there()
        {
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            pose.Step(2.0, true, true);
            double at = pose.Position;

            pose.Step(0.0, true, false);
            Assert.Equal(LadderPhase.Raising, pose.Phase);
            Near.Assert(at, pose.Position, 1e-9);
        }

        [Fact]
        public void Off_the_site_the_ladder_lowers_and_the_time_on_site_starts_again()
        {
            var pose = new LadderPose();
            Burn(ref pose, 2.0);
            Near.Assert(2.0, pose.SecondsOnSite, 1e-6);

            pose.Step(1.0, false, false); // the truck leaves: not on site
            Assert.Equal(LadderPhase.Lowering, pose.Phase);
            Assert.Equal(0.0, pose.SecondsOnSite, 9);

            pose.Step(10.0, false, false);
            Assert.Equal(LadderPhase.Stowed, pose.Phase);
        }

        [Fact]
        public void A_stowed_ladder_that_cannot_reach_in_front_of_a_low_wall_stays_stowed_and_never_sprays()
        {
            // Review case: wall 2 m, building 20 m high, stowed 10 m. At 75 degrees the stowed length still reaches 2.6 m: past wall - 0.5 m.
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            LadderOutput output = pose.Solve(2.0, 0.0, 1.0, 20.0, Stowed);

            Assert.Equal(LadderPhase.Up, pose.Phase);
            Assert.False(output.Fits);
            Assert.False(output.Spraying);
            Near.Assert(0.0, output.Turn, 1e-9);
            Near.Assert(0.0, output.Raise, 1e-9);
            Near.Assert(Stowed, output.Length, 1e-9);
            Near.Assert(0.0, output.TipY, 1e-9);
        }

        [Fact]
        public void A_stowed_ladder_raises_steeper_until_it_fits_in_front_of_a_low_wall()
        {
            // Review case: wall 8 m, building 2 m high, stowed 10 m. The 10 m must come 3 m short of the wall: 60 degrees, tip at 5 m out.
            var pose = new LadderPose();
            pose.Step(6.0, true, false);
            LadderOutput output = pose.Solve(8.0, 0.0, 1.0, 2.0, Stowed);

            Assert.True(output.Fits);
            Near.Assert(60.0, output.Raise, 1e-6);
            Near.Assert(5.0, output.TipZ, 1e-6);
            Assert.True(output.Spraying);
        }

        [Fact]
        public void The_tip_never_passes_the_wall_at_the_top_of_the_rise_in_the_grid()
        {
            // Grid of walls, building heights, stowed lengths and directions; the ladder rises in 0.01 steps of position.
            // Where Fits: the tip is at most the wall distance from the pivot, except while the stowed length itself is longer than
            // the wall distance (then the length is the stowed one). When the stowed length is within the wall, the tip is always within it.
            int fits = 0, stays = 0;
            foreach (double stowed in new[] { 6.94, Stowed })
            foreach (double dirZ in new[] { 1.0, 0.8 })
            for (double wall = 0.5; wall <= 40.0 + 1e-9; wall += 0.5)
            for (double height = 0.0; height <= 60.0 + 1e-9; height += 2.0)
            {
                double dirX = dirZ < 1.0 ? 0.6 : 0.0;
                var pose = new LadderPose();
                for (int step = 0; step <= 100; step++)
                {
                    LadderOutput output = pose.Solve(wall, dirX, dirZ, height, stowed);
                    if (!output.Fits)
                    {
                        stays++;
                        Assert.False(output.Spraying);
                        Near.Assert(0.0, output.Raise, 1e-9);
                        Near.Assert(stowed, output.Length, 1e-9);
                    }
                    else
                    {
                        fits++;
                        double flat = Math.Sqrt(output.TipX * output.TipX + output.TipZ * output.TipZ);
                        if (stowed <= wall) Assert.True(flat <= wall + 1e-9, $"tip {flat} m past the wall {wall} m (height {height}, stowed {stowed})");
                        if (flat > wall + 1e-9)
                        {
                            Assert.True(stowed > wall, $"tip {flat} m past the wall {wall} m (height {height}, stowed {stowed})");
                            Near.Assert(stowed, output.Length, 1e-9);
                        }
                        // As soon as the ladder turns toward the wall, the tip is within it: also when the stowed ladder is longer than the wall.
                        if (Math.Abs(output.Turn) > 1e-9) Assert.True(flat <= wall + 1e-9, $"turning, tip {flat} m past the wall {wall} m (height {height}, stowed {stowed})");
                        if (output.Spraying) Assert.True(flat <= wall + 1e-9, $"sprays past the wall {wall} m");
                    }

                    if (step < 100) pose.Step(0.06, true, false);
                }
                Assert.Equal(LadderPhase.Up, pose.Phase);
            }
            Assert.True(fits > 0 && stays > 0, "the grid must have fitting and staying cases");
        }

        [Fact]
        public void Where_the_ladder_fits_the_rise_is_continuous_over_the_grid()
        {
            foreach (double stowed in new[] { 6.94, Stowed })
            for (double wall = 1.0; wall <= 40.0 + 1e-9; wall += 1.0)
            for (double height = 4.0; height <= 60.0 + 1e-9; height += 4.0)
            {
                var pose = new LadderPose();
                LadderOutput previous = pose.Solve(wall, 0.6, 0.8, height, stowed);
                for (int step = 0; step < 600; step++)
                {
                    pose.Step(0.01, true, false); // the same small step as the test above
                    LadderOutput now = pose.Solve(wall, 0.6, 0.8, height, stowed);
                    if (previous.Fits && now.Fits)
                    {
                        Assert.True(Math.Abs(now.Turn - previous.Turn) <= 0.5, $"turn jumped at wall {wall}, height {height}");
                        Assert.True(Math.Abs(now.Raise - previous.Raise) <= 0.5, $"raise jumped at wall {wall}, height {height}");
                        // Measured largest step: 0.35 m length and 0.36 m tip height, in the last moments of a steep rise (length = target / cos).
                        Assert.True(Math.Abs(now.Length - previous.Length) <= 0.5, $"length jumped at wall {wall}, height {height}");
                        Assert.True(Math.Abs(now.TipY - previous.TipY) <= 0.5, $"tip height jumped at wall {wall}, height {height}");
                    }
                    previous = now;
                }
            }
        }

        // The ladder never goes further toward the wall than it already is when stowed, while it rises and while it lowers.
        [Fact]
        public void Rising_and_lowering_the_tip_never_goes_further_into_the_wall_than_the_stowed_ladder()
        {
            foreach (double stowed in new[] { 6.94, Stowed })
            foreach (double heading in new[] { 0.0, 30.0, 60.0, 90.0, 135.0, -90.0 })
            for (double wall = 0.5; wall <= 20.0 + 1e-9; wall += 0.25)
            for (double height = 0.0; height <= 40.0 + 1e-9; height += 4.0)
            {
                double h = heading * Math.PI / 180.0, wx = Math.Sin(h), wz = Math.Cos(h);
                double limit = Math.Max(wall, stowed * wz) + 1e-9; // the stowed ladder points forward
                var pose = new LadderPose();
                for (int step = 0; step < 200; step++)
                {
                    pose.Step(0.06, step < 120, false);
                    LadderOutput output = pose.Solve(wall, wx, wz, height, stowed);
                    double toWall = output.TipX * wx + output.TipZ * wz;
                    Assert.True(toWall <= limit, $"{pose.Phase}: tip {toWall} m toward a wall at {wall} m (heading {heading}, height {height}, stowed {stowed})");
                }
            }
        }

        [Fact]
        public void Far_away_the_ladder_is_always_drawn_stowed()
        {
            Assert.False(LadderPose.IsFar(0.0));
            Assert.False(LadderPose.IsFar(150.0));
            Assert.False(LadderPose.IsFar(600.0));
            Assert.True(LadderPose.IsFar(600.5));
            Assert.True(LadderPose.IsFar(double.NaN));
        }
    }
}
