using System;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The Show distance: the top of every monument is inside the picture.</summary>
    public class ShowViewTests
    {
        // Values of the game: the look-at point is 1.8 m over the ground.
        private const float Look = 1.8f;
        private const float Tilt = ShowView.TiltDegrees;

        private static float DistanceOf(MonumentModel row, float fieldOfView)
        {
            float width = Math.Max(row.MaxX - row.MinX, row.MaxZ - row.MinZ);
            return ShowView.Distance(row.Height, width, Look, fieldOfView, Tilt);
        }

        [Theory]
        [InlineData(15f)]
        [InlineData(24f)]
        [InlineData(30f)]
        [InlineData(60f)]
        [InlineData(100f)]
        public void The_top_of_every_monument_is_in_the_picture(float fieldOfView)
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                float angle = ShowView.AngleOf(row.Height - Look, DistanceOf(row, fieldOfView), Tilt);
                Assert.True(angle <= fieldOfView * (0.5f - ShowView.TopMargin) + 0.001f, row.Id + " top at " + angle);
            }
        }

        [Fact]
        public void The_failed_view_of_the_game_round_is_seen_as_cut()
        {
            // Measured: distance 143, tilt 20, field of view 24. About 32 m of the tower were in the picture.
            Assert.True(ShowView.AngleOf(31f - Look, 143f, Tilt) < 12f);
            Assert.True(ShowView.AngleOf(33f - Look, 143f, Tilt) > 12f);
            Assert.True(ShowView.AngleOf(57.23f - Look, 143f, Tilt) > 12f);
        }

        [Fact]
        public void High_monuments_go_farther_and_low_ones_stay()
        {
            Assert.InRange(DistanceOf(MonumentModel.Find("pisa"), 24f), 290f, 305f);
            Assert.True(DistanceOf(MonumentModel.Find("lighthouse"), 24f) > 260f);
            foreach (string id in new[] { "moai", "stonehenge" })
            {
                MonumentModel row = MonumentModel.Find(id);
                float width = Math.Max(row.MaxX - row.MinX, row.MaxZ - row.MinZ);
                Assert.Equal(ShowView.SizeDistance(row.Height, width), DistanceOf(row, 24f), 3);
            }
        }

        [Theory]
        [InlineData(4.7046f, 24f)]
        [InlineData(-4.7046f, 24f)]
        [InlineData(1.7321f, 60f)]
        [InlineData(0f, ShowView.FallbackFieldOfView)]
        [InlineData(float.NaN, ShowView.FallbackFieldOfView)]
        [InlineData(100f, ShowView.FallbackFieldOfView)]
        public void The_field_of_view_comes_from_the_projection(float m11, float expected)
        {
            Assert.Equal(expected, ShowView.FieldOfView(m11), 1);
        }
    }
}
