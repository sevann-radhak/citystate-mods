using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DriveTimesTests
    {
        private static RoadPath Line(double length)
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(length, 0, 0) });
        }

        private static double[] Speeds(int count, double speed)
        {
            var result = new double[count];
            for (int i = 0; i < count; i++) result[i] = speed;
            return result;
        }

        // Random path with segments of 5 to 30 m in any direction.
        private static RoadPath RandomPath(Random random)
        {
            var points = new List<RoadPoint> { new RoadPoint(0, 0, 0) };
            int segments = random.Next(2, 30);
            for (int i = 0; i < segments; i++)
            {
                RoadPoint last = points[points.Count - 1];
                double angle = random.NextDouble() * Math.PI * 2;
                double length = 5 + random.NextDouble() * 25;
                points.Add(new RoadPoint(last.X + Math.Cos(angle) * length, 0, last.Z + Math.Sin(angle) * length));
            }
            return new RoadPath(points);
        }

        [Fact]
        public void PlaceAt_never_goes_back()
        {
            var path = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(10, 0, 0), new RoadPoint(10, 0, 10), new RoadPoint(30, 0, 10) });
            DriveTimes times = DriveTimes.Exact(path, 20);
            double previous = times.PlaceAt(-1);
            for (double s = 0; s <= 25; s += 0.25)
            {
                double now = times.PlaceAt(s);
                Assert.True(now >= previous - 1e-12, $"{now} is behind {previous} at {s} s");
                previous = now;
            }
        }

        [Fact]
        public void Exact_ends_at_the_exact_second_for_100_random_paths()
        {
            var random = new Random(12345);
            for (int n = 0; n < 100; n++)
            {
                RoadPath path = RandomPath(random);
                double seconds = 20 + random.NextDouble() * 280;
                DriveTimes times = DriveTimes.Exact(path, seconds);
                Near.Assert(seconds, times.Total, 1e-6);
                Near.Assert(path.Length, times.PlaceAt(seconds), 1e-6);
            }
        }

        [Fact]
        public void Faster_than_110_km_h_starts_later_and_averages_110_km_h()
        {
            RoadPath path = Line(1000);
            DriveTimes times = DriveTimes.Exact(path, 20);
            Assert.True(times.StartDistance > 0);
            Near.Assert(times.StartDistance, times.PlaceAt(0), 1e-9);
            Near.Assert(DriveTimes.MaxSpeed, (path.Length - times.StartDistance) / times.Total, 1e-6);
        }

        [Fact]
        public void Slower_than_110_km_h_starts_at_0()
        {
            DriveTimes times = DriveTimes.Exact(Line(100), 100);
            Near.Assert(0.0, times.StartDistance, 1e-9);
        }

        [Fact]
        public void A_tight_curve_is_slower_than_a_straight_line()
        {
            var straight = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(10, 0, 0), new RoadPoint(20, 0, 0) });
            var corner = new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(10, 0, 0), new RoadPoint(10, 0, 10) });
            double straightTotal = DriveTimes.Free(straight, Speeds(straight.Count, 10)).Total;
            double cornerTotal = DriveTimes.Free(corner, Speeds(corner.Count, 10)).Total;
            Assert.True(cornerTotal > straightTotal, $"corner {cornerTotal} s, straight {straightTotal} s");
        }

        [Fact]
        public void Free_takes_the_speeds_and_has_no_fixed_end()
        {
            RoadPath path = Line(100);
            DriveTimes times = DriveTimes.Free(path, Speeds(path.Count, 10));
            Assert.True(times.Total > 10.0);
            Near.Assert(0.0, times.StartDistance, 1e-9);
        }

        [Fact]
        public void Free_with_a_speed_of_0_is_an_argument_exception()
        {
            RoadPath path = Line(100);
            Assert.Throws<ArgumentException>(() => DriveTimes.Free(path, Speeds(path.Count, 0)));
        }

        [Fact]
        public void TimeAt_is_the_inverse_of_PlaceAt()
        {
            RoadPath path = Line(200);
            DriveTimes times = DriveTimes.Exact(path, 40);
            for (double s = 1; s < 40; s += 3)
            {
                Near.Assert(s, times.TimeAt(times.PlaceAt(s)), 1e-6);
            }
        }
    }
}
