using System;
using System.IO;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class BlastShapeTests
    {
        private const int Dust = 48, Glow = 56, Flash = 60, Dark = 61, Burning = 62;

        private static readonly BlastFacts Factory = new BlastFacts { Size = ExplosionSize.Large, Quality = EffectsQuality.Normal, Height = 10, HalfBuilding = 18, WindX = 1, WindZ = -1 };

        private static BlastSquare[] At(double seconds, BlastFacts facts, bool far = false)
        {
            var room = new BlastSquare[BlastShape.MaxSquares];
            int count = BlastShape.Fill(room, facts, seconds, far, 0.6, 0.6, 0.529);
            return room.Take(count).ToArray();
        }

        private static BlastSquare[] At(double seconds) => At(seconds, Factory);

        private static bool IsFire(BlastSquare s) => s.Cell < 32;
        private static bool IsSmoke(BlastSquare s) => s.Cell >= 32 && s.Cell < Dust;
        private static bool IsDust(BlastSquare s) => s.Cell >= Dust && s.Cell < Glow;
        private static int Age(BlastSquare s) => s.Cell % 16; // of the fire: 0 white, 15 soot

        [Fact]
        public void The_budget_is_not_larger_than_before()
        {
            Assert.True(BlastShape.MaxSquares <= 26 * 16, BlastShape.MaxSquares + " squares; candidate 4 had 26 places with 16 particles each");
            for (double t = 0; t < BlastShape.EndSeconds; t += 0.02) Assert.True(At(t).Length <= BlastShape.MaxSquares);
        }

        [Fact]
        public void The_layers_have_room_for_their_squares()
        {
            for (double t = 0; t < BlastShape.EndSeconds; t += 0.02)
            {
                BlastSquare[] all = At(t);
                Assert.True(all.Count(s => s.Layer == BlastLayer.Back) <= BlastShape.DustSquares + BlastShape.SmokeSquares);
                Assert.True(all.Count(s => s.Layer == BlastLayer.Fire) <= BlastShape.FireSquares + BlastShape.GlowSquares + BlastShape.DebrisSquares);
                Assert.True(all.Count(s => s.Layer == BlastLayer.Front) <= BlastShape.StemSquares + BlastShape.DebrisSquares);
            }
        }

        [Fact]
        public void The_bursts_go_off_one_after_the_other()
        {
            int before = 0;
            foreach (double t in new[] { 0.05, 0.15, 0.3, 0.5, 0.72 })
            {
                int now = At(t).Count(IsFire);
                Assert.True(now > before, now + " at " + t);
                before = now;
            }
            Assert.Equal(BlastShape.Bursts * BlastShape.LobesPerBurst, before);
        }

        [Fact]
        public void White_only_at_the_first_moment()
        {
            Assert.Contains(At(0.05), s => s.Cell == Flash);
            Assert.DoesNotContain(At(0.2), s => s.Cell == Flash);
            Assert.DoesNotContain(At(0.8), s => IsFire(s) && Age(s) == 0);
            Assert.True(BlastShape.FireLight(0) > BlastShape.FireLight(0.2));
            for (double t = 0.2; t < 3; t += 0.1) Assert.Equal(BlastShape.FireLight(0.2), BlastShape.FireLight(t), 6);
        }

        [Fact]
        public void The_fire_is_seen_for_one_and_a_half_to_two_seconds()
        {
            // The last ages are soot: age 11 of 16 and later has little light.
            Assert.True(At(1.5).Count(s => IsFire(s) && Age(s) < 11) >= 15);
            Assert.True(At(2.0).Count(s => IsFire(s) && Age(s) < 11) <= 2);
            Assert.DoesNotContain(At(BlastShape.FireEnd), IsFire);
        }

        [Fact]
        public void The_fire_has_hot_and_dark_lobes_of_different_size_at_one_moment()
        {
            BlastSquare[] fire = At(0.9).Where(IsFire).ToArray();
            Assert.True(fire.Max(Age) - fire.Min(Age) >= 5);
            Assert.True(fire.Max(s => s.Half) > 1.8f * fire.Min(s => s.Half));
        }

        [Fact]
        public void The_smoke_rises_opens_at_the_top_and_goes_away()
        {
            BlastFacts calm = Factory;
            calm.WindX = calm.WindZ = 0;
            double Top(double t) => At(t, calm).Where(IsSmoke).Max(s => s.Y);
            double Wide(double t) => At(t, calm).Where(IsSmoke).Max(s => Math.Sqrt(s.X * s.X + s.Z * s.Z));
            Assert.True(Top(1.5) > Top(0.6) && Top(4) > Top(1.5) && Top(8) > Top(4));
            Assert.True(Wide(4) > 1.4 * Wide(1));
            // The column is narrower than its top.
            BlastSquare[] smoke = At(4, calm).Where(IsSmoke).ToArray();
            double middle = (smoke.Min(s => s.Y) + smoke.Max(s => s.Y)) / 2;
            Assert.True(smoke.Where(s => s.Y < middle).Max(s => Math.Abs(s.X)) < 0.6 * smoke.Where(s => s.Y > middle).Max(s => Math.Abs(s.X)));
            Assert.Equal(1.0, BlastShape.SmokeOpacity(4), 6);
            Assert.True(BlastShape.SmokeOpacity(12.3) < 0.01);
            Assert.Equal(0.0, BlastShape.SmokeOpacity(12.4));
        }

        [Fact]
        public void The_fire_lights_the_smoke_only_at_the_start()
        {
            Assert.Contains(At(1.0), s => s.Cell >= Glow && s.Cell < Flash);
            Assert.DoesNotContain(At(2.0), s => s.Cell >= Glow && s.Cell < Flash);
        }

        [Theory]
        [InlineData(0.3)]
        [InlineData(1.5)]
        [InlineData(4.0)]
        public void The_dust_is_one_closed_low_ring_outside_the_walls(double seconds)
        {
            BlastSquare[] dust = At(seconds).Where(IsDust).ToArray();
            Assert.Equal(BlastShape.DustSquares, dust.Length);
            double[] angles = dust.Select(s => Math.Atan2(s.Z, s.X)).OrderBy(a => a).ToArray();
            for (int i = 0; i < angles.Length; i++)
            {
                double gap = i == 0 ? angles[0] + 2 * Math.PI - angles[angles.Length - 1] : angles[i] - angles[i - 1];
                double radius = dust.Max(s => Math.Sqrt(s.X * s.X + s.Z * s.Z));
                // What is seen in a square is about two thirds of it: neighbours still touch.
                Assert.True(gap * radius < 2 * 0.66 * dust.Min(s => s.Half), "a gap of " + gap * radius + " m");
            }
            Assert.All(dust, s => Assert.True(Math.Sqrt(s.X * s.X + s.Z * s.Z) > Factory.HalfBuilding && s.Y < 4 && s.OnGround));
        }

        [Fact]
        public void The_debris_flies_and_falls()
        {
            Assert.Contains(At(0.4), s => s.Cell == Burning);
            Assert.Contains(At(2.0), s => s.Cell == Dark);
            Assert.DoesNotContain(At(7.0), s => s.Cell == Burning || s.Cell == Dark);
        }

        [Fact]
        public void A_medium_one_is_smaller_without_dust_and_debris()
        {
            BlastFacts medium = Factory;
            medium.Size = ExplosionSize.Medium;
            Assert.DoesNotContain(At(1, medium), s => IsDust(s) || s.Cell == Dark || s.Cell == Burning);
            Assert.Equal(At(1).Where(IsFire).Max(s => s.Half) * 0.55f, At(1, medium).Where(IsFire).Max(s => s.Half), 3);
        }

        [Fact]
        public void A_small_one_has_no_picture()
        {
            BlastFacts small = Factory;
            small.Size = ExplosionSize.Small;
            Assert.Empty(At(1, small));
        }

        [Fact]
        public void Low_quality_has_half_and_no_dust()
        {
            BlastFacts low = Factory;
            low.Quality = EffectsQuality.Low;
            for (double t = 0.1; t < 12; t += 0.3) Assert.True(At(t, low).Length <= 0.6 * At(t).Length + 1);
            Assert.DoesNotContain(At(1, low), s => IsDust(s) || s.Cell == Dark || s.Cell == Burning);
            Assert.Contains(At(1, low), IsFire);
        }

        [Fact]
        public void Far_away_only_the_smoke()
        {
            Assert.NotEmpty(At(1, Factory, true));
            Assert.All(At(1, Factory, true), s => Assert.True(IsSmoke(s)));
        }

        [Theory]
        [InlineData(-1.0)]
        [InlineData(double.NaN)]
        [InlineData(12.4)]
        [InlineData(100.0)]
        public void Nothing_outside_the_time(double seconds)
        {
            Assert.True(BlastShape.Over(seconds));
            Assert.Empty(At(seconds));
        }

        [Fact]
        public void Numbers_are_usable_over_the_whole_time_also_with_bad_facts()
        {
            var bad = new BlastFacts { Size = ExplosionSize.Large, Quality = EffectsQuality.High, Height = double.NaN, HalfBuilding = double.NaN, WindX = double.NaN, WindZ = double.PositiveInfinity };
            foreach (BlastFacts facts in new[] { Factory, bad })
            {
                for (double t = 0; t < BlastShape.EndSeconds; t += 0.02)
                {
                    foreach (BlastSquare s in At(t, facts))
                    {
                        Assert.True(float.IsFinite(s.X) && float.IsFinite(s.Y) && float.IsFinite(s.Z) && float.IsFinite(s.Turn), "at " + t);
                        Assert.True(s.Half > 0f && s.Half < 30f && s.Pull >= 0f && s.Cell >= 0 && s.Cell < 63, "at " + t);
                        Assert.True(Math.Abs(s.X) + s.Half < 90 && Math.Abs(s.Z) + s.Half < 90 && s.Y + s.Half < 90, "outside the box of the mesh at " + t);
                    }
                }
            }
        }

        [Fact]
        public void The_layers_come_in_order_and_far_squares_first()
        {
            BlastSquare[] all = At(1.2);
            for (int i = 1; i < all.Length; i++) Assert.True(all[i].Layer >= all[i - 1].Layer);
            BlastSquare[] back = all.Where(s => s.Layer == BlastLayer.Back).ToArray();
            double Near(BlastSquare s) => 0.6 * s.X + 0.6 * s.Y + 0.529 * s.Z;
            for (int i = 1; i < back.Length; i++) Assert.True(Near(back[i]) >= Near(back[i - 1]) - 0.01);
        }

        [Fact]
        public void The_same_explosion_gives_the_same_picture()
        {
            BlastSquare[] first = At(1.1);
            At(5);
            Assert.Equal(first, At(1.1));
        }

        [Fact]
        public void Room_for_too_few_squares_is_an_error()
        {
            Assert.Throws<ArgumentNullException>(() => BlastShape.Fill(null, Factory, 1, false, 0, 1, 0));
            Assert.Throws<ArgumentException>(() => BlastShape.Fill(new BlastSquare[3], Factory, 1, false, 0, 1, 0));
        }

        [Fact]
        public void Asking_allocates_nothing()
        {
            var room = new BlastSquare[BlastShape.MaxSquares];
            BlastShape.Fill(room, Factory, 1, false, 0, 1, 0);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 600; i++) BlastShape.Fill(room, Factory, i * 0.02, false, 0.6, 0.6, 0.529);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        [Fact]
        public void The_picture_is_there_with_the_size_that_the_cells_need()
        {
            byte[] file = File.ReadAllBytes(Path.Combine(PublishedFilesTests.ModFolder(), "Images", "blast.png"));
            int Number(int at) => file[at] << 24 | file[at + 1] << 16 | file[at + 2] << 8 | file[at + 3];
            Assert.Equal(2048, Number(16)); // width and height in the header of a PNG
            Assert.Equal(2048, Number(20));
            Assert.Equal(6, file[25]); // colour with opacity
        }
    }
}
