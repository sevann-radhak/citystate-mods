using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Where a vehicle of a trip is now.</summary>
    public enum VehiclePhase { Waiting, Driving, OnSite, Returning, Gone }

    /// <summary>One vehicle of a trip: phase, the path it is on, and the metres on that path.</summary>
    public readonly struct VehicleState
    {
        internal VehicleState(VehicleType type, VehiclePhase phase, RoadPath path, double distance)
        {
            Type = type;
            Phase = phase;
            Path = path;
            Distance = distance;
        }

        public VehicleType Type { get; }
        public VehiclePhase Phase { get; }

        /// <summary>Path the vehicle is on; null when it has none.</summary>
        public RoadPath Path { get; }

        /// <summary>Metres on <see cref="Path"/>.</summary>
        public double Distance { get; }
    }

    /// <summary>
    /// The vehicles of one fire: they drive to the fire in a row, stay until the fire is out and go home.
    /// Times are game seconds since the fire started. Nothing here knows the game.
    /// </summary>
    public sealed class Trip
    {
        // Vehicle k starts and leaves this many seconds x k after vehicle 0.
        private const double DelaySeconds = 3.0;

        // Space between two vehicles: half of both lengths plus this many metres.
        private const double RowSpaceMetres = 2.0;

        // A vehicle on site leaves this long after the later of: fire out, its own arrival.
        private const double StaySeconds = 5.0;

        // Straight metres before the curve to the way home: the front axle is ahead of the middle, so the truck does not snap into the curve.
        private const double LeadInMetres = 3.0;

        // Shortest drive to the fire.
        private const double MinArrivalSeconds = 1.0;

        private sealed class Slot
        {
            public VehicleType Type;
            public double Gap;                      // metres to the vehicle before (0 for the first)
            public bool Removed;                    // gone for good: no route, left out, no way home, home done
            public double PlaceThere;               // metres on the way there; kept once it stops
            public double ArrivedAt = double.NaN;   // clock when it stopped on site; NaN before
            public double LeaveAt = double.NaN;     // clock when it starts the way home; NaN before
            public RoadPath HomePath;               // the way home of this vehicle
            public DriveTimes HomeTimes;
            public double HomePlace;                // metres on HomePath
            public VehiclePhase Phase;
            public RoadPath Path;
            public double Distance;

            public void Show(VehiclePhase phase, RoadPath path, double distance)
            {
                Phase = phase;
                Path = path;
                Distance = distance;
            }
        }

        private readonly Slot[] slots;
        private readonly double arrival;
        private double clock;
        private double fireEnd = double.NaN;

        private RoadPath there;
        private DriveTimes thereTimes;
        private bool thereSet;

        private RoadPath home;
        private IReadOnlyList<double> homeSpeeds;
        private bool homeSet;
        private bool homeFailed;

        /// <summary>Trip for vehicles at the clock <paramref name="elapsed"/>, arriving at <paramref name="arrival"/>.</summary>
        public Trip(IReadOnlyList<VehicleType> vehicles, double elapsed, double arrival)
        {
            if (vehicles == null) throw new ArgumentNullException(nameof(vehicles));

            clock = Clean(elapsed);
            double seconds = Clean(arrival);
            this.arrival = seconds < MinArrivalSeconds ? MinArrivalSeconds : seconds;

            slots = new Slot[vehicles.Count];
            for (int k = 0; k < slots.Length; k++)
            {
                var slot = new Slot { Type = vehicles[k] };
                if (k > 0) slot.Gap = (vehicles[k - 1].Length + vehicles[k].Length) / 2.0 + RowSpaceMetres;
                slots[k] = slot;
            }
        }

        /// <summary>Number of vehicles.</summary>
        public int Count => slots.Length;

        /// <summary>Game seconds of this trip.</summary>
        public double Elapsed => clock;

        /// <summary>True when all vehicles are gone.</summary>
        public bool IsOver
        {
            get
            {
                foreach (Slot slot in slots)
                {
                    if (slot.Phase != VehiclePhase.Gone) return false;
                }
                return true;
            }
        }

        /// <summary>True when a vehicle wants to leave and the way home is not set yet.</summary>
        public bool NeedsWayHome
        {
            get
            {
                if (homeSet || homeFailed || double.IsNaN(fireEnd)) return false;
                foreach (Slot slot in slots)
                {
                    if (!slot.Removed && !double.IsNaN(slot.ArrivedAt)) return true;
                }
                return false;
            }
        }

        /// <summary>Delay of vehicle <paramref name="index"/> in seconds.</summary>
        public static double Delay(int index) => index * DelaySeconds;

        /// <summary>Phase, path and distance of vehicle <paramref name="index"/>.</summary>
        public VehicleState Vehicle(int index)
        {
            Slot slot = slots[index];
            return new VehicleState(slot.Type, slot.Phase, slot.Path, slot.Distance);
        }

        /// <summary>Adds game seconds. Bad seconds (NaN, infinite, negative) count as 0.</summary>
        public void Advance(double seconds, bool burning)
        {
            double step = Clean(seconds);
            clock += step;
            if (!burning && double.IsNaN(fireEnd)) fireEnd = clock;
            Update(step);
        }

        /// <summary>Route to the fire. Null: no route, all vehicles are gone.</summary>
        public void SetWayThere(RoadPath path)
        {
            if (path == null)
            {
                foreach (Slot slot in slots) slot.Removed = true;
                thereSet = false;
                Update(0.0);
                return;
            }

            there = path;
            thereTimes = DriveTimes.Exact(path, arrival);
            thereSet = true;

            // The row: vehicle 0 stops at the end, each next one a gap behind. Vehicles without a place are left out.
            double stop = path.Length;
            bool fits = true;
            for (int k = 0; k < slots.Length; k++)
            {
                if (k > 0) stop -= slots[k].Gap;
                if (stop < 0) fits = false;
                if (!fits) slots[k].Removed = true;
            }
            Update(0.0);
        }

        /// <summary>Way home from the fire. Null: no route, the vehicles that want to leave are removed.</summary>
        public void SetWayHome(RoadPath path, IReadOnlyList<double> speeds)
        {
            if (path == null)
            {
                homeFailed = true;
                Update(0.0);
                return;
            }
            if (speeds == null || speeds.Count != path.Count)
            {
                throw new ArgumentException("One speed for each point of the way home.", nameof(speeds));
            }

            home = path;
            homeSpeeds = speeds;
            homeSet = true;
            Update(0.0);
        }

        private static double Clean(double seconds)
        {
            return double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0 ? 0.0 : seconds;
        }

        // Phases of all vehicles at the current clock, in row order. step: seconds of the Advance that
        // caused this update; a vehicle on the way home moves at most DriveTimes.MaxSpeed x step.
        private void Update(double step)
        {
            for (int k = 0; k < slots.Length; k++)
            {
                Slot slot = slots[k];
                Slot prev = k > 0 ? slots[k - 1] : null;

                if (slot.Removed)
                {
                    slot.Show(VehiclePhase.Gone, null, 0.0);
                    continue;
                }
                if (!thereSet)
                {
                    slot.Show(VehiclePhase.Waiting, null, 0.0);
                    continue;
                }

                if (double.IsNaN(slot.ArrivedAt)) PlaceOnWayThere(k, slot, prev);
                else slot.Show(VehiclePhase.OnSite, there, slot.PlaceThere);

                if (!double.IsNaN(slot.ArrivedAt) && double.IsNaN(slot.LeaveAt)) PlanLeave(slot, prev);

                if (slot.Removed)
                {
                    slot.Show(VehiclePhase.Gone, null, 0.0);
                    continue;
                }
                if (!double.IsNaN(slot.LeaveAt)) PlaceOnWayHome(slot, prev, step);
            }
        }

        private void PlaceOnWayThere(int k, Slot slot, Slot prev)
        {
            double own = clock - Delay(k);
            if (own < 0.0)
            {
                slot.Show(VehiclePhase.Waiting, there, 0.0);
                return;
            }

            // Keep the gap to the vehicle before, also when that one has left or is gone.
            double limit = prev == null ? double.PositiveInfinity : prev.PlaceThere - slot.Gap;
            double place = Math.Min(thereTimes.PlaceAt(own), limit);
            if (place < 0.0)
            {
                slot.PlaceThere = 0.0;
                slot.Show(VehiclePhase.Waiting, there, 0.0);
                return;
            }

            slot.PlaceThere = place;
            if (own >= thereTimes.Total)
            {
                slot.ArrivedAt = clock;
                slot.Show(VehiclePhase.OnSite, there, place);
            }
            else
            {
                slot.Show(VehiclePhase.Driving, there, place);
            }
        }

        private void PlanLeave(Slot slot, Slot prev)
        {
            if (double.IsNaN(fireEnd) || (!homeSet && !homeFailed)) return;

            // Leave 3 s after the vehicle before, which leaves first.
            double after = 0.0;
            if (prev != null)
            {
                if (!double.IsNaN(prev.LeaveAt)) after = prev.LeaveAt + DelaySeconds;
                else if (!prev.Removed) return;
            }

            double want = Math.Max(fireEnd, slot.ArrivedAt) + StaySeconds;
            if (homeFailed)
            {
                // No way home: the vehicle is removed when it wants to leave.
                if (clock >= want) slot.Removed = true;
                return;
            }

            slot.LeaveAt = Math.Max(want, after);

            // From the place on site to the way home: straight on, or a U-turn when the way starts on the other side of the road.
            RoadPoint at = there.At(slot.PlaceThere);
            RoadPoint direction = there.At(slot.PlaceThere + 0.5) - there.At(slot.PlaceThere - 0.5);
            RoadPath joined = RoadPath.Follow(there, slot.PlaceThere, home, out double curveLength);
            double reach = 0.0;
            if (joined == null) joined = RoadPath.Join(at, direction, LeadInMetres, home, out reach, out curveLength);
            slot.HomePath = joined;
            slot.HomeTimes = DriveTimes.Free(joined, JoinSpeeds(joined, home, homeSpeeds, reach, curveLength));
            slot.HomePlace = 0.0;
        }

        private void PlaceOnWayHome(Slot slot, Slot prev, double step)
        {
            double drive = clock - slot.LeaveAt;
            if (drive < 0.0)
            {
                slot.Show(VehiclePhase.OnSite, there, slot.PlaceThere);
                return;
            }

            // Same gap rule as on the way there, counted in metres to the end of the route.
            // No limit once the vehicle before is gone.
            double own = slot.HomeTimes.PlaceAt(drive);
            double limit = double.PositiveInfinity;
            if (prev != null && !prev.Removed)
            {
                limit = slot.HomePath.Length - ((prev.HomePath.Length - prev.HomePlace) + slot.Gap);
            }

            // Never faster than the top speed of a drive, per step.
            double fastest = slot.HomePlace + DriveTimes.MaxSpeed * step;
            slot.HomePlace = Math.Max(0.0, Math.Min(Math.Min(own, limit), fastest));

            if (slot.HomePlace >= slot.HomePath.Length)
            {
                slot.Removed = true;
                slot.Show(VehiclePhase.Gone, null, 0.0);
                return;
            }
            slot.Show(VehiclePhase.Returning, slot.HomePath, slot.HomePlace);
        }

        // Speed of each point of the joined path: a distance below the curve has the speed of the route
        // at the reach; further on, the speed of the route point at or before the matching route distance.
        private static double[] JoinSpeeds(RoadPath joined, RoadPath route, IReadOnlyList<double> speeds, double reach, double curveLength)
        {
            var result = new double[joined.Count];
            for (int j = 0; j < joined.Count; j++)
            {
                double distance = joined.DistanceOf(j);
                double routeDistance = distance < curveLength ? reach : reach + (distance - curveLength);
                result[j] = speeds[IndexAtOrBefore(route, routeDistance)];
            }
            return result;
        }

        // Index of the last point of the route at or before a distance (the last point for larger distances).
        private static int IndexAtOrBefore(RoadPath route, double distance)
        {
            int low = 0;
            int high = route.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (route.DistanceOf(middle) <= distance) low = middle;
                else high = middle - 1;
            }
            return low;
        }
    }
}
