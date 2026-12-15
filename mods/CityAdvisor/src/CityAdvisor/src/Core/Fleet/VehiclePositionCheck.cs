using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>A road as a polyline on its centre line, with half its width.</summary>
    public sealed class RoadShape
    {
        public RoadShape(IReadOnlyList<MapPoint> points, float halfWidth)
        {
            Points = points ?? Array.Empty<MapPoint>();
            HalfWidth = Math.Max(0f, halfWidth);
        }

        public IReadOnlyList<MapPoint> Points { get; }

        public float HalfWidth { get; }
    }

    /// <summary>
    /// Checks that the vehicle places read from the game (TrafficAgent.lanePosition) are on the roads: the ground
    /// distance from each vehicle on the road to the edge of the nearest road. Only vehicles with a written place
    /// count: a place of (0, 0, z) or a value that is not finite is an agent the game has not placed yet. Pure logic.
    /// </summary>
    public static class VehiclePositionCheck
    {
        /// <summary>Median metres beyond a road edge that still pass: junction corners and lot entrances.</summary>
        public const float MaxMedianMeters = 6f;

        /// <summary>Valid vehicles on the road needed for a result. With fewer, the check does not decide.</summary>
        public const int MinSamples = 5;

        /// <summary>At most this many vehicles are measured.</summary>
        public const int MaxSamples = 24;

        /// <summary>Seconds between two checks after a failed one: the markers come back when a check passes.</summary>
        public const float RetrySeconds = 30f;

        private const float Unwritten = 0.01f;

        /// <summary>
        /// False for a place the game has not written: a value that is not finite, or x and y both 0 (the agent
        /// slot keeps its first value until the traffic job places the vehicle).
        /// </summary>
        public static bool IsValidPosition(float x, float y, float z)
        {
            if (!Finite(x) || !Finite(y) || !Finite(z))
            {
                return false;
            }

            return !(Math.Abs(x) < Unwritten && Math.Abs(y) < Unwritten);
        }

        /// <summary>True when the vehicle counts for the check: it exists, is on the road and has a valid place.</summary>
        public static bool Counts(VehicleSnapshot v)
        {
            return v.Exists && v.OnRoad && IsValidPosition(v.X, v.Y, v.Z);
        }

        /// <summary>The vehicles that count for the check (see <see cref="Counts"/>).</summary>
        public static int Samples(IEnumerable<VehicleSnapshot> vehicles)
        {
            return (vehicles ?? Enumerable.Empty<VehicleSnapshot>()).Count(Counts);
        }

        /// <summary>True when there are enough valid vehicles on the road to decide now.</summary>
        public static bool Ready(int samples)
        {
            return samples >= MinSamples;
        }

        /// <summary>
        /// The median distance beyond the road edge of the valid vehicles on the road. Null without roads or with
        /// fewer than <see cref="MinSamples"/> valid vehicles.
        /// </summary>
        public static float? MedianOffRoad(IEnumerable<VehicleSnapshot> vehicles, IReadOnlyList<RoadShape> roads)
        {
            if (roads == null || roads.Count == 0)
            {
                return null;
            }

            List<float> distances = (vehicles ?? Enumerable.Empty<VehicleSnapshot>())
                .Where(Counts)
                .Take(MaxSamples)
                .Select(v => OffRoad(new MapPoint(v.X, v.Y, v.Z), roads))
                .ToList();
            if (distances.Count < MinSamples)
            {
                return null;
            }

            distances.Sort();
            int mid = distances.Count / 2;
            return distances.Count % 2 == 1 ? distances[mid] : (distances[mid - 1] + distances[mid]) / 2f;
        }

        /// <summary>True, false, or null when there is nothing to check.</summary>
        public static bool? Passes(float? median)
        {
            return median.HasValue ? median.Value <= MaxMedianMeters : (bool?)null;
        }

        /// <summary>Metres from a point to the edge of the nearest road; 0 on a road.</summary>
        public static float OffRoad(MapPoint p, IReadOnlyList<RoadShape> roads)
        {
            float best = float.MaxValue;
            foreach (RoadShape road in roads)
            {
                if (road == null || road.Points.Count == 0)
                {
                    continue;
                }

                float d = VehicleCheck.DistanceToRoute(p, road.Points) - road.HalfWidth;
                best = Math.Min(best, Math.Max(0f, d));
                if (best <= 0f)
                {
                    return 0f;
                }
            }
            return best;
        }

        private static bool Finite(float f)
        {
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }
    }

    /// <summary>The result of the position check: not decided yet, passed, or failed (markers hidden).</summary>
    public enum PositionCheckState
    {
        Unknown,
        Passed,
        Failed,
    }

    /// <summary>
    /// When the position check runs and what it decided. Not decided: the markers show and the check runs at each
    /// read. Passed: no more checks. Failed: the markers hide and the check runs again every
    /// <see cref="VehiclePositionCheck.RetrySeconds"/>; a pass shows them again. Pure logic.
    /// </summary>
    public sealed class PositionCheckGate
    {
        private float failedAt;

        public PositionCheckState State { get; private set; } = PositionCheckState.Unknown;

        /// <summary>True unless the last decision was a failure.</summary>
        public bool ShowMarkers => State != PositionCheckState.Failed;

        /// <summary>True when the check should run at this read.</summary>
        public bool Due(float now)
        {
            switch (State)
            {
                case PositionCheckState.Unknown: return true;
                case PositionCheckState.Failed: return now - failedAt >= VehiclePositionCheck.RetrySeconds;
                default: return false;
            }
        }

        /// <summary>
        /// Takes a check result. A null median (too few valid vehicles) decides nothing; after a failure it waits for
        /// the next retry. Returns true when the state changed.
        /// </summary>
        public bool Take(float? median, float now)
        {
            bool? passes = VehiclePositionCheck.Passes(median);
            if (!passes.HasValue)
            {
                if (State == PositionCheckState.Failed)
                {
                    failedAt = now;
                }
                return false;
            }

            return Set(passes.Value ? PositionCheckState.Passed : PositionCheckState.Failed, now);
        }

        /// <summary>A failure without a median (no roads, read error): hidden, then retried.</summary>
        public bool Fail(float now)
        {
            return Set(PositionCheckState.Failed, now);
        }

        /// <summary>A new city: not decided.</summary>
        public void Reset()
        {
            State = PositionCheckState.Unknown;
            failedAt = 0f;
        }

        private bool Set(PositionCheckState next, float now)
        {
            if (next == PositionCheckState.Failed)
            {
                failedAt = now;
            }
            bool changed = next != State;
            State = next;
            return changed;
        }
    }
}
