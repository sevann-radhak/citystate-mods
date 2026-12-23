using System;
using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class LightBarTests
    {
        // Sample step of the tests: 5 ms.
        private const double Step = 0.005;

        private static double CycleOf(bool onSite) => onSite ? 1.5 : 1.0;

        // The left (or right) side on for each sample, from the start time on.
        private static bool[] OnSamples(bool onSite, bool leftSide, double from, int count)
        {
            var on = new bool[count];
            for (int i = 0; i < count; i++)
            {
                LightBar.At(from + i * Step, onSite, out Beam left, out Beam right);
                on[i] = (leftSide ? left : right) != Beam.Off;
            }
            return on;
        }

        // Flashes and the shortest dark time in one cycle of samples. Starts at a dark sample that follows a lit one.
        private static void CountCycle(bool[] on, out int flashes, out int shortestDark)
        {
            int n = on.Length;
            int start = Enumerable.Range(0, n).First(i => !on[i] && on[(i - 1 + n) % n]);
            flashes = 0;
            shortestDark = int.MaxValue;
            int dark = 0;
            for (int k = 0; k < n; k++)
            {
                if (!on[(start + k) % n]) dark++;
                else if (dark > 0)
                {
                    flashes++;
                    shortestDark = Math.Min(shortestDark, dark);
                    dark = 0;
                }
            }
        }

        [Fact]
        public void Both_sides_are_never_on_together()
        {
            foreach (bool onSite in new[] { false, true })
            {
                for (int i = 0; i < 6000; i++)
                {
                    LightBar.At(i * Step, onSite, out Beam left, out Beam right);
                    Assert.False(left != Beam.Off && right != Beam.Off, $"both on at {i * Step} s, at fire {onSite}");
                }
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Each_side_flashes_two_times_in_one_cycle_with_a_dark_time_between(bool onSite)
        {
            int count = (int)Math.Round(CycleOf(onSite) / Step);
            foreach (bool leftSide in new[] { true, false })
            {
                CountCycle(OnSamples(onSite, leftSide, 0.0, count), out int flashes, out int shortestDark);
                Assert.Equal(2, flashes);
                Assert.True(shortestDark * Step >= 0.05, $"dark time {shortestDark * Step} s is too short");
            }
        }

        [Fact]
        public void Colours_change_with_the_next_cycle()
        {
            LightBar.At(0.05, false, out Beam left, out Beam right);
            Assert.Equal(Beam.First, left);
            Assert.Equal(Beam.Off, right);

            LightBar.At(0.55, false, out left, out right);
            Assert.Equal(Beam.Off, left);
            Assert.Equal(Beam.Second, right);

            LightBar.At(1.05, false, out left, out right);
            Assert.Equal(Beam.Second, left);
            Assert.Equal(Beam.Off, right);

            LightBar.At(1.55, false, out left, out right);
            Assert.Equal(Beam.Off, left);
            Assert.Equal(Beam.First, right);

            LightBar.At(0.05, true, out left, out right);
            Assert.Equal(Beam.First, left);

            LightBar.At(1.55, true, out left, out right);
            Assert.Equal(Beam.Second, left);
        }

        [Fact]
        public void The_cycle_at_the_fire_is_1_5_seconds_and_on_the_road_1_second()
        {
            int samples = 3000; // 15 s
            // Off the sample grid: no sample on an edge of a flash, where the floating point of the two times could differ.
            for (int i = 0; i < samples - 300; i++)
            {
                double t = i * Step + 0.0017; // off every edge of a flash
                Assert.Equal(OnOff(t, false), OnOff(t + 1.0, false));
                Assert.Equal(OnOff(t, true), OnOff(t + 1.5, true));
            }

            bool differsAtFire = false;
            for (int i = 0; i < 600 && !differsAtFire; i++)
            {
                double t = i * Step + 0.0017; // off every edge of a flash
                differsAtFire = OnOff(t, true) != OnOff(t + 1.0, true);
            }
            Assert.True(differsAtFire, "the pattern at the fire repeats after 1 second");
        }

        // Both sides on or off at one time: the pattern of on and off without the colours.
        private static (bool, bool) OnOff(double seconds, bool onSite)
        {
            LightBar.At(seconds, onSite, out Beam left, out Beam right);
            return (left != Beam.Off, right != Beam.Off);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void No_side_has_more_than_3_flashes_in_any_one_second(bool onSite)
        {
            int count = 4000; // 20 s
            foreach (bool leftSide in new[] { true, false })
            {
                bool[] on = OnSamples(onSite, leftSide, 0.0, count);
                var starts = new List<double>();
                for (int i = 1; i < count; i++)
                {
                    if (on[i] && !on[i - 1]) starts.Add(i * Step);
                }

                foreach (double first in starts)
                {
                    int inSecond = starts.Count(s => s >= first && s < first + 1.0);
                    Assert.True(inSecond <= 3, $"{inSecond} flashes from {first} s in one second");
                }
            }
        }
    }
}
