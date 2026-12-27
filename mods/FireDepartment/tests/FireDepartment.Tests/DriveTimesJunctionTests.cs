using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DriveTimesJunctionTests
    {
        private static RoadPath Line(double length)
        {
            return new RoadPath(new[] { new RoadPoint(0, 0, 0), new RoadPoint(length, 0, 0) });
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
        public void Without_junctions_the_result_is_identical()
        {
            var random = new Random(4321);
            for (int n = 0; n < 30; n++)
            {
                RoadPath path = RandomPath(random);
                double seconds = 20 + random.NextDouble() * 280;
                DriveTimes plain = DriveTimes.Exact(path, seconds);
                DriveTimes none = DriveTimes.Exact(path, seconds, null);
                DriveTimes empty = DriveTimes.Exact(path, seconds, new List<(double From, double To)>());

                Assert.Equal(plain.Total, none.Total);
                Assert.Equal(plain.StartDistance, none.StartDistance);
                Assert.Equal(plain.Total, empty.Total);
                for (double s = 0; s <= seconds + 1; s += 0.5)
                {
                    Assert.Equal(plain.PlaceAt(s), none.PlaceAt(s));
                    Assert.Equal(plain.PlaceAt(s), empty.PlaceAt(s));
                }
            }
        }

        [Fact]
        public void With_a_junction_the_total_is_still_exactly_the_given_seconds()
        {
            var random = new Random(999);
            for (int n = 0; n < 100; n++)
            {
                RoadPath path = RandomPath(random);
                double seconds = 20 + random.NextDouble() * 280;
                var junctions = new List<(double From, double To)>();
                double from = random.NextDouble() * path.Length * 0.6;
                junctions.Add((from, from + 5 + random.NextDouble() * 30));
                junctions.Add((path.Length * 0.8, path.Length + 10)); // runs past the end

                DriveTimes times = DriveTimes.Exact(path, seconds, junctions);

                Near.Assert(seconds, times.Total, 1e-6);
                Near.Assert(path.Length, times.PlaceAt(seconds), 1e-6);
            }
        }

        // A straight road with a point every 5 metres, so the speed weights are sampled densely.
        private static RoadPath DenseLine(double length)
        {
            var points = new List<RoadPoint>();
            for (double x = 0; x < length; x += 5) points.Add(new RoadPoint(x, 0, 0));
            points.Add(new RoadPoint(length, 0, 0));
            return new RoadPath(points);
        }

        [Fact]
        public void Inside_a_junction_the_speed_is_about_half_of_outside()
        {
            RoadPath path = DenseLine(1000);
            var junctions = new List<(double From, double To)> { (400, 450) };

            DriveTimes times = DriveTimes.Exact(path, 60, junctions);

            double outside = times.SpeedAt(200);
            double inside = times.SpeedAt(425);
            Assert.True(inside < outside, $"inside {inside} should be below outside {outside}");
            Near.Assert(0.5, inside / outside, 0.05);
        }

        [Fact]
        public void A_junction_between_road_points_is_not_ignored()
        {
            // Two road points only: the junction has no point of its own in the middle of the segment.
            RoadPath path = Line(2000);
            DriveTimes plain = DriveTimes.Exact(path, 100);
            DriveTimes junction = DriveTimes.Exact(path, 100, new List<(double From, double To)> { (900, 950) });

            double largest = 0.0;
            for (double s = 0; s <= 100; s += 0.5) largest = Math.Max(largest, Math.Abs(plain.PlaceAt(s) - junction.PlaceAt(s)));
            Assert.True(largest > 1.0, $"the junction changed the drive by only {largest} m");
            Near.Assert(100, junction.Total, 1e-6);
            Near.Assert(path.Length, junction.PlaceAt(100), 1e-6);
        }

        [Fact]
        public void A_junction_end_next_to_a_road_point_keeps_the_length()
        {
            // Ends 0.1 m from a road point: no new point there, so the path keeps its length.
            RoadPath path = DenseLine(400);
            DriveTimes times = DriveTimes.Exact(path, 30, new List<(double From, double To)> { (100.1, 150.0) });

            Near.Assert(30, times.Total, 1e-6);
            Near.Assert(path.Length, times.PlaceAt(30), 1e-6);
        }

        [Fact]
        public void The_way_is_still_covered_in_full()
        {
            RoadPath path = Line(800);
            var junctions = new List<(double From, double To)> { (100, 130), (500, 520) };
            DriveTimes times = DriveTimes.Exact(path, 50, junctions);

            Near.Assert(0.0, times.StartDistance, 1e-9);
            Near.Assert(path.Length, times.PlaceAt(50), 1e-6);
            Near.Assert(50, times.TimeAt(path.Length), 1e-6);
        }

        [Fact]
        public void A_junction_before_the_start_of_a_long_drive_is_ignored()
        {
            RoadPath path = Line(1000);
            DriveTimes plain = DriveTimes.Exact(path, 20);
            Assert.True(plain.StartDistance > 300, "the test needs a drive that starts late");

            DriveTimes withEarlier = DriveTimes.Exact(path, 20, new List<(double From, double To)> { (10, 60), (100, 150) });

            Assert.Equal(plain.StartDistance, withEarlier.StartDistance);
            for (double s = 0; s <= 20; s += 0.5)
            {
                Assert.Equal(plain.PlaceAt(s), withEarlier.PlaceAt(s));
            }
        }

        [Fact]
        public void Junction_ends_must_not_be_backwards()
        {
            RoadPath path = Line(100);
            Assert.Throws<ArgumentException>(() => DriveTimes.Exact(path, 20, new List<(double From, double To)> { (50, 40) }));
        }

        // Highest speed of a drive, sampled every 0.1 m of the part that is driven.
        private static double TopSpeed(DriveTimes times, RoadPath path)
        {
            double top = 0.0;
            for (double d = times.StartDistance; d < path.Length; d += 0.1) top = Math.Max(top, times.SpeedAt(d));
            return top;
        }

        // The review's case: 1,500 m, a junction of 20 m each 150 m, a road point each 20 m.
        private static RoadPath ReviewRoad()
        {
            var points = new List<RoadPoint>();
            for (double x = 0; x <= 1500 + 1e-9; x += 20) points.Add(new RoadPoint(x, 0, 0));
            return new RoadPath(points);
        }

        private static List<(double From, double To)> ReviewJunctions()
        {
            var junctions = new List<(double From, double To)>();
            for (double from = 150; from + 20 < 1500; from += 150) junctions.Add((from, from + 20));
            return junctions;
        }

        [Theory]
        [InlineData(40)]
        [InlineData(52)]
        [InlineData(70)]
        [InlineData(120)]
        public void The_top_speed_with_junctions_is_not_above_110_km_h_or_the_top_without(double seconds)
        {
            RoadPath path = ReviewRoad();
            List<(double From, double To)> junctions = ReviewJunctions();

            DriveTimes plain = DriveTimes.Exact(path, seconds);
            DriveTimes with = DriveTimes.Exact(path, seconds, junctions);

            double limit = Math.Max(DriveTimes.MaxSpeed, TopSpeed(plain, path));
            double top = TopSpeed(with, path);
            Assert.True(top <= limit + 1e-6, $"top {top * 3.6} km/h with junctions, limit {limit * 3.6} km/h");
            Near.Assert(seconds, with.Total, 1e-6);
            Near.Assert(path.Length, with.PlaceAt(seconds), 1e-6);
        }

        [Theory]
        [InlineData(52)]
        [InlineData(70)]
        [InlineData(120)]
        public void The_junctions_still_slow_the_truck_on_the_review_road(double seconds)
        {
            RoadPath path = ReviewRoad();
            DriveTimes with = DriveTimes.Exact(path, seconds, ReviewJunctions());

            // Middle of the 3rd junction (450 to 470 m) against the middle of the straight between the 3rd and 4th (500 to 600 m).
            double inside = with.SpeedAt(460);
            double outside = with.SpeedAt(550);
            Assert.True(inside < outside, $"inside {inside} m/s, outside {outside} m/s");
        }

        [Fact]
        public void At_40_seconds_the_plain_top_is_already_above_the_limit_so_the_junctions_may_not_slow_the_drive()
        {
            // Without junctions the top is 113 km/h, above 110. Any slower junction makes another part faster, so the
            // smallest factor that holds the limit is 1: no junction effect. The top speed still holds the limit.
            RoadPath path = ReviewRoad();
            DriveTimes plain = DriveTimes.Exact(path, 40);
            DriveTimes with = DriveTimes.Exact(path, 40, ReviewJunctions());

            Assert.True(TopSpeed(plain, path) > DriveTimes.MaxSpeed, "the test needs a plain top above 110 km/h");
            Assert.True(TopSpeed(with, path) <= TopSpeed(plain, path) + 1e-6);
            Near.Assert(40, with.Total, 1e-6);
        }

        [Fact]
        public void Random_paths_keep_the_top_speed_at_or_below_the_limit()
        {
            var random = new Random(2468);
            for (int n = 0; n < 40; n++)
            {
                RoadPath path = RandomPath(random);
                double seconds = 20 + random.NextDouble() * 200;
                var junctions = new List<(double From, double To)>();
                for (double from = random.NextDouble() * 40; from < path.Length; from += 60 + random.NextDouble() * 120)
                {
                    junctions.Add((from, from + 5 + random.NextDouble() * 25));
                }

                DriveTimes plain = DriveTimes.Exact(path, seconds);
                DriveTimes with = DriveTimes.Exact(path, seconds, junctions);
                double limit = Math.Max(DriveTimes.MaxSpeed, TopSpeed(plain, path));
                Assert.True(TopSpeed(with, path) <= limit + 1e-6, $"case {n}: top above the limit");
                Near.Assert(seconds, with.Total, 1e-6);
            }
        }

        [Fact]
        public void A_path_with_only_two_points_still_slows_in_each_junction()
        {
            // Before the change the speed in a junction was the same as on the straight. Now a point 10 m before and after
            // each junction, and one between the two, give the junction its own weights.
            RoadPath path = Line(2000);
            DriveTimes times = DriveTimes.Exact(path, 100, new List<(double From, double To)> { (400, 450), (1200, 1250) });

            double straight = times.SpeedAt(800);
            Assert.True(times.SpeedAt(425) < 0.7 * straight, $"junction {times.SpeedAt(425)} m/s, straight {straight} m/s");
            Assert.True(times.SpeedAt(1225) < 0.7 * straight, $"junction {times.SpeedAt(1225)} m/s, straight {straight} m/s");
            Near.Assert(100, times.Total, 1e-6);
            Near.Assert(path.Length, times.PlaceAt(100), 1e-6);
        }

        [Fact]
        public void Null_path_is_refused_with_junctions()
        {
            Assert.Throws<ArgumentNullException>(() => DriveTimes.Exact(null, 20, new List<(double From, double To)> { (1, 2) }));
        }
    }
}
