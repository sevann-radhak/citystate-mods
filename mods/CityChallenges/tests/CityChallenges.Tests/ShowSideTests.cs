using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The free side for "Show": the directions, the camera place, the own box, the best side, and a wall in front.</summary>
    public class ShowSideTests
    {
        private const float Tilt = 20f;
        private const float Distance = 100f;

        [Fact]
        public void Turns_of_0_are_the_front_then_the_offsets_in_order()
        {
            float[] turns = ShowSide.Turns(0);

            Assert.Equal(new float[] { 0, 30, 330, 60, 300, 90, 270, 120, 240, 150, 210, 180 }, turns);
            Assert.All(turns, t => Assert.True(t >= 0f && t < 360f));
        }

        [Fact]
        public void Turns_of_350_wrap_below_360()
        {
            float[] turns = ShowSide.Turns(350);

            Assert.Equal(new float[] { 350, 20, 320, 50, 290, 80, 260, 110, 230, 140, 200, 170 }, turns);
            Assert.All(turns, t => Assert.True(t >= 0f && t < 360f));
        }

        [Fact]
        public void With_rotation_0_the_camera_is_on_the_minus_Z_side_and_above()
        {
            ShowPoint place = ShowSide.CameraAt(new ShowPoint(0, 0, 0), 0, Tilt, Distance);

            Assert.True(place.Z < 0f);
            Assert.True(place.Y > 0f);
            Assert.True(System.Math.Abs(place.X) < 1e-3f);
        }

        [Fact]
        public void With_rotation_90_the_camera_is_on_the_minus_X_side()
        {
            ShowPoint place = ShowSide.CameraAt(new ShowPoint(0, 0, 0), 90, Tilt, Distance);

            Assert.True(place.X < 0f);
            Assert.True(System.Math.Abs(place.Z) < 1e-3f);
        }

        [Fact]
        public void Best_is_the_first_full_direction()
        {
            Assert.Equal(2, ShowSide.Best(new List<int> { 3, 4, 5, 5, 5 }));
        }

        [Fact]
        public void Best_with_none_full_is_the_first_with_the_most()
        {
            Assert.Equal(1, ShowSide.Best(new List<int> { 2, 4, 1, 4 }));
        }

        [Fact]
        public void Best_with_a_tie_is_the_first_and_all_zero_is_0()
        {
            Assert.Equal(0, ShowSide.Best(new List<int> { 3, 3, 3 }));
            Assert.Equal(0, ShowSide.Best(new List<int> { 0, 0, 0, 0 }));
        }

        [Fact]
        public void Own_box_of_the_Palm_House_at_yaw_0_and_90()
        {
            // 76 x 38 m: x from -38 to 38, z from -19 to 19.
            const double minX = -38, maxX = 38, minZ = -19, maxZ = 19;

            // Yaw 0: 30 m along local X is the model's own; 30 m along local Z is not.
            Assert.True(ShowSide.IsOwn(30, 0, 0, minX, maxX, minZ, maxZ, ShowSide.OwnMargin));
            Assert.False(ShowSide.IsOwn(0, 30, 0, minX, maxX, minZ, maxZ, ShowSide.OwnMargin));

            // Yaw 90: the local X axis is world Z. 30 m along world Z is own; 30 m along world X is not.
            Assert.True(ShowSide.IsOwn(0, 30, 90, minX, maxX, minZ, maxZ, ShowSide.OwnMargin));
            Assert.False(ShowSide.IsOwn(30, 0, 90, minX, maxX, minZ, maxZ, ShowSide.OwnMargin));
        }

        /// <summary>A wall plane at z = -40 from x -200 to 200 and y 0 to 200. A line is blocked when it crosses the plane.</summary>
        private static bool BlockedByWall(ShowPoint from, ShowPoint to)
        {
            const float wallZ = -40f;
            if (!((from.Z < wallZ && to.Z > wallZ) || (from.Z > wallZ && to.Z < wallZ))) return false;
            double t = (wallZ - from.Z) / (to.Z - from.Z);
            double x = from.X + (to.X - from.X) * t;
            double y = from.Y + (to.Y - from.Y) * t;
            return x >= -200 && x <= 200 && y >= 0 && y <= 200;
        }

        [Fact]
        public void A_wall_in_front_gives_another_side_than_the_front()
        {
            var clear = new List<int>();
            foreach (float turn in ShowSide.Turns(0))
            {
                ShowPoint place = ShowSide.CameraAt(new ShowPoint(0, 0, 0), turn, Tilt, Distance);
                int count = 0;
                foreach (ShowPoint target in ShowSide.Targets(0, 0, 0, 40, 60, turn))
                {
                    if (!BlockedByWall(place, target)) count++;
                }
                clear.Add(count);
            }

            int best = ShowSide.Best(clear);
            Assert.Equal(0, clear[0]);
            Assert.NotEqual(0, best);
            Assert.Equal(5, clear[best]);
            Assert.Equal(90f, ShowSide.Turns(0)[best]);
        }

        [Fact]
        public void Targets_are_five_points_with_the_middle_first()
        {
            ShowPoint[] targets = ShowSide.Targets(10, 0, 20, 40, 60, 0);

            Assert.Equal(5, targets.Length);
            Assert.Equal(10f, targets[0].X);
            Assert.Equal(20f, targets[0].Z);
            Assert.Equal(14f, targets[0].Y, 3);
        }
    }
}
