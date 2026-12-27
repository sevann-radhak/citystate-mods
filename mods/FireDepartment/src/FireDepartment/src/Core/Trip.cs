using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// Where a vehicle of a trip is now. Ready: the vehicle stands in its garage and the crew gets ready.
    /// A vehicle without a garage waits.
    /// </summary>
    public enum VehiclePhase { Waiting, Ready, Driving, OnSite, Returning, Gone }

    /// <summary>One vehicle of a trip: phase, the path it is on, and the metres on that path.</summary>
    public readonly struct VehicleState
    {
        internal VehicleState(VehicleType type, VehiclePhase phase, RoadPath path, double distance, double routeStart)
        {
            Type = type;
            Phase = phase;
            Path = path;
            Distance = distance;
            RouteStart = routeStart;
        }

        public VehicleType Type { get; }
        public VehiclePhase Phase { get; }

        /// <summary>Path the vehicle is on; null when it has none.</summary>
        public RoadPath Path { get; }

        /// <summary>Metres on <see cref="Path"/>.</summary>
        public double Distance { get; }

        /// <summary>Metres on <see cref="Path"/> where the route begins: a way home starts with the way from the place at the fire. It can be negative.</summary>
        public double RouteStart { get; }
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
        private const double RowSpaceMetres = TruckRow.Space;

        // A vehicle on site leaves this long after the later of: fire out, its own arrival.
        private const double StaySeconds = 5.0;

        // Straight metres before the curve to the way home: the front axle is ahead of the middle, so the truck does not snap into the curve.
        private const double LeadInMetres = 3.0;

        // A drive to a near fire has at least this mean speed (m/s), plus some seconds to start and stop. Before it the crew gets ready.
        private const double LeastMeanSpeed = 8.0;
        private const double StartAndStop = 4.0;
        private const double GetReady = 4.0;

        // Way out of a garage: straight metres first, so that the rear leaves the door; and no curve tighter than this radius (metres).
        private const double LeadOut = 4.0;
        private const double LeastRadius = 5.5;

        // Shortest drive to the fire.
        private const double MinArrivalSeconds = 1.0;

        // Road mode: least space between two vehicles is half of both lengths plus this, used only when the way is too short for the row.
        private const double EmergencySpace = 0.5;

        // Road mode: a drive shorter than this metres is no drive: the vehicle stands.
        private const double MinRoadMetres = 0.5;

        private sealed class Slot
        {
            public VehicleType Type;
            public double Gap;                      // metres to the vehicle before (0 for the first)
            public double Extra;                    // more metres on the way there: no vehicle stands in a junction
            public bool Removed;                    // gone for good: no route, left out, no way home, home done
            public double PlaceThere;               // metres on the way there; kept once it stops
            public double ArrivedAt = double.NaN;   // clock when it stopped on site; NaN before
            public double LeaveAt = double.NaN;     // clock when it starts the way home; NaN before
            public RoadPath HomePath;               // the way home of this vehicle
            public DriveTimes HomeTimes;
            public double HomePlace;                // metres on HomePath
            public double HomeSpeed;                // metres per second on HomePath
            public double HomeStart;                // metres on HomePath where the route home begins
            public double Ahead = double.PositiveInfinity; // free metres before it, on the way home
            public double AheadSpeed;
            public VehiclePhase Phase;
            public RoadPath Path;
            public double Distance;
            public double RoadStart;                // road mode: metres on the way there where the vehicle is at the start
            public double RoadStop;                 // road mode: metres on the way there where the vehicle stops
            public double RoadRow;                  // road mode: metres to the stop of the vehicle before
            public bool HasPlace;                   // SetGarage was called: the vehicle has a place in a garage
            public RoadPoint GaragePlace;           // middle of the parked vehicle
            public RoadPoint GarageDirection;       // out of the garage
            public bool Garaged;                    // the way out of the garage is used
            public RoadPath Way;                    // the way there of this vehicle: the garage way, or the shared way
            public DriveTimes Times;                // times on Way
            public double Shift;                    // metres on Way where the route begins; it can be negative
            public double Start;                    // place on the route where a garaged vehicle starts: minus Shift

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
        private double extraStay;               // seconds more for the last vehicle on site: see ExtraStaySeconds
        private double departureGap = DelaySeconds; // seconds between two vehicles that leave: see DepartureGapSeconds
        private bool extraEnded;                // EndExtraStay was called

        private RoadPath there;
        private DriveTimes thereTimes;
        private double ready;       // seconds before the first vehicle leaves
        private bool thereSet;

        private RoadPath home;
        private IReadOnlyList<double> homeSpeeds;
        private bool homeSet;
        private bool homeFailed;

        private double rowStart;
        private bool onRoad;                                     // the vehicles are on the road already: see StartOnRoad
        private double roadArrived = double.NaN;                 // clock when all vehicles stopped on site in road mode; NaN before

        /// <summary>
        /// Trip for vehicles at the clock <paramref name="elapsed"/>, arriving at <paramref name="arrival"/>. The first vehicle stops
        /// <paramref name="rowStart"/> metres before the end of the route: the place of an earlier crew.
        /// </summary>
        public Trip(IReadOnlyList<VehicleType> vehicles, double elapsed, double arrival, double rowStart = 0.0)
        {
            this.rowStart = rowStart;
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

        /// <summary>
        /// Seconds more that the last vehicle stays on site after the fire is out and the usual stay (5 s). Default 0: the last vehicle
        /// leaves like the others. Bad values count as 0.
        /// </summary>
        public double ExtraStaySeconds
        {
            get => extraStay;
            set => extraStay = Clean(value);
        }

        /// <summary>
        /// Seconds between two vehicles that leave for the way home, the first leaves first. Default 3 s. Bad values count as 0.
        /// It does not change the way there.
        /// </summary>
        public double DepartureGapSeconds
        {
            get => departureGap;
            set => departureGap = Clean(value);
        }

        /// <summary>
        /// The last vehicle leaves at the usual time now: its extra stay ends. A vehicle that has already started its way home is not
        /// changed. Without a last vehicle it does nothing.
        /// </summary>
        public void EndExtraStay()
        {
            extraEnded = true;
            if (slots.Length > 0)
            {
                int last = slots.Length - 1;
                Slot slot = slots[last];
                if (!slot.Removed && !double.IsNaN(slot.LeaveAt) && clock < slot.LeaveAt)
                {
                    slot.LeaveAt = Math.Max(WantLeave(slot, true), After(last > 0 ? slots[last - 1] : null));
                }
            }
            Update(0.0);
        }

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

        /// <summary>Metres on the way to the fire where the middle of a vehicle stops.</summary>
        public double StopOf(int index)
        {
            if (there == null) return 0.0;
            if (onRoad) return slots[index].RoadStop;
            double stop = there.Length - rowStart;
            for (int k = 1; k <= index; k++) stop -= slots[k].Gap + slots[k].Extra;
            return stop;
        }

        /// <summary>Metres from the end of the route to the middle of the last vehicle of the row.</summary>
        public double RowLength
        {
            get
            {
                if (onRoad && there != null && slots.Length > 0) return there.Length - slots[slots.Length - 1].RoadStop;
                double length = rowStart;
                foreach (Slot slot in slots) length += slot.Gap + slot.Extra;
                return length;
            }
        }

        /// <summary>Seconds until a vehicle leaves its station; infinity without a route.</summary>
        public double SecondsToLeave(int index)
        {
            if (!thereSet) return double.PositiveInfinity;

            // Road mode: the vehicles are on the road already, none waits to leave.
            if (onRoad) return 0.0 - clock;
            return ready + Delay(index) - clock;
        }

        /// <summary>
        /// Seconds until vehicle <paramref name="index"/> starts its way home (its leave time minus the clock), never below 0.
        /// Infinity when no way home is planned for it yet (the fire burns, or the way home is not set) or the vehicle is removed.
        /// </summary>
        public double SecondsToGoHome(int index)
        {
            Slot slot = slots[index];
            if (slot.Removed || double.IsNaN(slot.LeaveAt)) return double.PositiveInfinity;
            return Math.Max(0.0, slot.LeaveAt - clock);
        }

        /// <summary>Delay of vehicle <paramref name="index"/> in seconds.</summary>
        public static double Delay(int index) => index * DelaySeconds;

        /// <summary>Phase, path and distance of vehicle <paramref name="index"/>.</summary>
        public VehicleState Vehicle(int index)
        {
            Slot slot = slots[index];
            return new VehicleState(slot.Type, slot.Phase, slot.Path, slot.Distance, RouteStartOf(slot));
        }

        // Metres on the way where the route begins: on the way home, the start of the way home; on the way there, the shift of the garage way.
        private static double RouteStartOf(Slot slot)
        {
            if (slot.Phase == VehiclePhase.Returning) return slot.HomeStart;
            return slot.Garaged && slot.Phase != VehiclePhase.Gone ? slot.Shift : 0.0;
        }

        /// <summary>
        /// What is before a vehicle on its way home: free metres and the speed of the car there (0: it stands, or a red light). Infinity: nothing.
        /// It holds until the next call. The way to the fire does not wait: its time is the time of the fire.
        /// </summary>
        public void SetAhead(int index, double metres, double speed)
        {
            slots[index].Ahead = metres;
            slots[index].AheadSpeed = speed;
        }

        /// <summary>Adds game seconds. Bad seconds (NaN, infinite, negative) count as 0.</summary>
        public void Advance(double seconds, bool burning)
        {
            double step = Clean(seconds);
            clock += step;
            if (!burning && double.IsNaN(fireEnd)) fireEnd = clock;
            Update(step);
        }

        /// <summary>
        /// Puts vehicle <paramref name="index"/> in a garage before the way there is set: <paramref name="place"/> is the middle of the parked
        /// vehicle, <paramref name="direction"/> the way out of the garage. The vehicle is <see cref="VehiclePhase.Ready"/> from now on.
        /// </summary>
        public void SetGarage(int index, RoadPoint place, RoadPoint direction)
        {
            if (onRoad) throw new InvalidOperationException("Garages are not used in road mode.");
            if (thereSet || there != null) throw new InvalidOperationException("Call SetGarage before SetWayThere.");
            if (!(direction.Norm > 0)) throw new ArgumentException("The direction must not be zero.", nameof(direction));

            Slot slot = slots[index];
            slot.HasPlace = true;
            slot.GaragePlace = place;
            slot.GarageDirection = direction;
            Update(0.0);
        }

        /// <summary>True when vehicle <paramref name="index"/> drives out of its garage: its own way, see <see cref="SetWayThere"/>.</summary>
        public bool HasGarageWay(int index) => slots[index].Garaged;

        /// <summary>
        /// Route to the fire. Null: no route, all vehicles are gone. <paramref name="stops"/>: the places of <see cref="TruckRow"/>; null: a plain row.
        /// <paramref name="junctions"/> (optional): first and last metre of each junction, in metres of <paramref name="path"/> from its start.
        /// The arrival time is the same with or without them; a vehicle drives more slowly inside a junction. Null: none.
        /// </summary>
        public void SetWayThere(RoadPath path, IReadOnlyList<double> stops = null, IReadOnlyList<(double From, double To)> junctions = null)
        {
            if (path != null && stops != null)
            {
                rowStart = path.Length - stops[0];
                for (int k = 1; k < slots.Length; k++) slots[k].Extra = Math.Max(0.0, stops[k - 1] - stops[k] - slots[k].Gap);
            }
            if (path == null)
            {
                foreach (Slot slot in slots) slot.Removed = true;
                thereSet = false;
                Update(0.0);
                return;
            }

            if (onRoad)
            {
                SetWayThereOnRoad(path, junctions);
                return;
            }

            if (rowStart > 0.0 && path.Length <= rowStart + 1.0)
            {
                SetWayThere(null); // no road left behind the first crew
                return;
            }
            there = path;

            // The row: vehicle 0 stops at the end, each next one a gap behind. Vehicles without a place are left out.
            double stop = path.Length - rowStart;
            bool fits = true;
            for (int k = 0; k < slots.Length; k++)
            {
                if (k > 0) stop -= slots[k].Gap + slots[k].Extra;
                if (stop < 0) fits = false;
                if (!fits) slots[k].Removed = true;
            }

            // A vehicle with a place in a garage gets its own way out, when that way is clear.
            for (int k = 0; k < slots.Length; k++)
            {
                Slot slot = slots[k];
                slot.Garaged = false;
                slot.Way = path;
                slot.Shift = 0.0;
                slot.Start = 0.0;
                if (slot.Removed || !slot.HasPlace) continue;

                RoadPath way = RoadPath.Join(slot.GaragePlace, slot.GarageDirection, LeadOut, path, out double reach, out double curve);

                // The end of the curve must be before the stop of the vehicle less its length, and the curve must not be too tight.
                if (reach > StopOf(k) - slot.Type.Length) continue;
                if (SmallestRadius(way, curve) < LeastRadius) continue;

                slot.Way = way;
                slot.Shift = curve - reach;
                slot.Garaged = true;
            }

            // The drive is the same for all vehicles; the longest way out of a garage makes it longer.
            double longest = 0.0;
            foreach (Slot slot in slots)
            {
                if (slot.Garaged) longest = Math.Max(longest, slot.Shift);
            }
            double drive = Math.Min(Math.Max(arrival - GetReady, 0.8 * arrival), (path.Length - rowStart + longest) / LeastMeanSpeed + StartAndStop);
            ready = arrival - drive;
            thereTimes = DriveTimes.Exact(rowStart > 0.0 ? Until(path, path.Length - rowStart) : path, drive, junctions);
            thereSet = true;

            foreach (Slot slot in slots)
            {
                if (!slot.Garaged)
                {
                    slot.Times = thereTimes;
                    continue;
                }

                // A way that would have to start on the road is not used: the vehicle drives on the shared way.
                // The junctions are in metres of the route: on this way the route begins Shift metres later.
                slot.Times = DriveTimes.Exact(Until(slot.Way, path.Length - rowStart + slot.Shift), drive, CutJunctions(junctions, -slot.Shift));
                if (slot.Times.StartDistance > 0.0)
                {
                    slot.Garaged = false;
                    slot.Way = path;
                    slot.Shift = 0.0;
                    slot.Times = thereTimes;
                    continue;
                }
                slot.Start = -slot.Shift;
                slot.PlaceThere = slot.Start;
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

        /// <summary>
        /// The vehicles are on the road already: <paramref name="places"/> are the metres on the way there where the middle of each vehicle is
        /// now, the first vehicle the furthest. Call it before <see cref="SetWayThere"/>. Then there is no ready time, no delay between the
        /// vehicles on the way there and no waiting once the way is set.
        /// </summary>
        public void StartOnRoad(IReadOnlyList<double> places)
        {
            if (places == null) throw new ArgumentNullException(nameof(places));
            if (places.Count != slots.Length) throw new ArgumentException("One place for each vehicle.", nameof(places));
            if (thereSet || there != null) throw new InvalidOperationException("Call StartOnRoad before SetWayThere.");
            foreach (Slot slot in slots)
            {
                if (slot.HasPlace) throw new InvalidOperationException("Call StartOnRoad before SetGarage.");
            }

            double before = double.PositiveInfinity;
            for (int k = 0; k < slots.Length; k++)
            {
                // No vehicle is ahead of the one before it.
                double place = Math.Min(Clean(places[k]), before);
                slots[k].RoadStart = place;
                slots[k].PlaceThere = place;
                before = place;
            }
            onRoad = true;
        }

        /// <summary>The vehicle leaves this trip now without a way home: it is given to another trip.</summary>
        public void Release(int index)
        {
            slots[index].Removed = true;
            Update(0.0);
        }

        // Road mode: the way there from the places of the vehicles. Vehicle 0 drives in the exact arrival time; the others stop in the row.
        private void SetWayThereOnRoad(RoadPath path, IReadOnlyList<(double From, double To)> junctions)
        {
            there = path;
            foreach (Slot slot in slots) slot.Way = path;
            thereSet = true;
            if (slots.Length == 0) return;

            // Vehicle 0 stops rowStart metres before the end. A way that is too short: it stops where it is.
            double from = slots[0].RoadStart;
            double stopFront = Math.Max(path.Length - rowStart, from);
            double length = stopFront - from;
            thereTimes = length >= MinRoadMetres
                ? DriveTimes.Exact(Until(RoadPath.Cut(path, from), length), arrival, CutJunctions(junctions, from))
                : null;
            slots[0].RoadStop = stopFront;

            double stopPrev = stopFront;
            for (int k = 1; k < slots.Length; k++)
            {
                Slot slot = slots[k];
                Slot prev = slots[k - 1];
                double stop = stopPrev - (slot.Gap + slot.Extra);
                if (stop < slot.RoadStart)
                {
                    // Too short for the row: the vehicle stands where it is. When even the least space does not fit there,
                    // it keeps the distance it started with.
                    stop = slot.RoadStart;
                    double least = (prev.Type.Length + slot.Type.Length) / 2.0 + EmergencySpace;
                    if (stopPrev - stop < least) stop = stopPrev - (prev.RoadStart - slot.RoadStart);
                }
                slot.RoadStop = stop;
                slot.RoadRow = stopPrev - stop;
                stopPrev = stop;
            }
            Update(0.0);
        }

        // The junctions on a path cut at a distance: the metres are taken from that distance. A junction that ends at or before it is left out.
        private static IReadOnlyList<(double From, double To)> CutJunctions(IReadOnlyList<(double From, double To)> junctions, double from)
        {
            if (junctions == null) return null;
            var cut = new List<(double From, double To)>(junctions.Count);
            foreach (var junction in junctions)
            {
                if (!(junction.From <= junction.To)) throw new ArgumentException("Each junction ends after it starts.", nameof(junctions));
                double to = junction.To - from;
                if (to <= 0.0) continue;
                cut.Add((Math.Max(0.0, junction.From - from), to));
            }
            return cut;
        }

        // Road mode: where vehicle 0 is now, in metres on the way there.
        private double FrontPlace()
        {
            Slot front = slots[0];
            if (clock >= arrival) return front.RoadStop;

            // A drive too short for a timed path goes on at a steady speed.
            if (thereTimes == null) return front.RoadStart + (front.RoadStop - front.RoadStart) * (clock / arrival);

            // The drive of the part starts at the place of the vehicle; the start offset of the drive is taken away again.
            double place = front.RoadStart + thereTimes.PlaceAt(clock) - thereTimes.StartDistance;
            return Math.Clamp(place, front.RoadStart, front.RoadStop);
        }

        // Road mode: the place of every vehicle, also the removed ones, so that the others keep their gaps. Vehicle k keeps a gap to the
        // one before that goes from its start gap to its row gap, in proportion to the way vehicle 0 has driven. No vehicle drives back.
        private void PlaceAlongRoad()
        {
            if (double.IsNaN(roadArrived) && clock >= arrival) roadArrived = clock;
            bool done = !double.IsNaN(roadArrived);

            double front = FrontPlace();
            double length = slots[0].RoadStop - slots[0].RoadStart;
            double progress = length > 0.0 ? Math.Clamp((front - slots[0].RoadStart) / length, 0.0, 1.0) : 1.0;

            for (int k = 0; k < slots.Length; k++)
            {
                Slot slot = slots[k];
                double target;
                if (done) target = slot.RoadStop;
                else if (k == 0) target = front;
                else
                {
                    Slot prev = slots[k - 1];
                    double startGap = prev.RoadStart - slot.RoadStart;
                    double gap = startGap + (slot.RoadRow - startGap) * progress;
                    target = Math.Min(prev.PlaceThere - gap, slot.RoadStop);
                }
                slot.PlaceThere = Math.Max(slot.PlaceThere, target);
            }
        }

        // Road mode: a vehicle that has arrived stays on site; before that it drives.
        private void ShowOnRoad(Slot slot)
        {
            if (double.IsNaN(slot.ArrivedAt) && !double.IsNaN(roadArrived)) slot.ArrivedAt = roadArrived;
            slot.Show(double.IsNaN(slot.ArrivedAt) ? VehiclePhase.Driving : VehiclePhase.OnSite, there, slot.PlaceThere);
        }

        // The path up to a distance.
        private static RoadPath Until(RoadPath path, double distance)
        {
            var points = new List<RoadPoint>();
            for (int i = 0; i < path.Count && path.DistanceOf(i) < distance - 0.5; i++) points.Add(path.PointOf(i));
            points.Add(path.At(distance));
            return new RoadPath(points);
        }

        // Metres on the way of a vehicle for a place on the route: a garaged vehicle adds the shift of its way.
        private static double DistanceOnWay(Slot slot, double place) => slot.Garaged ? place + slot.Shift : place;

        // Smallest radius in metres of a way, at the points before a distance on it.
        private static double SmallestRadius(RoadPath way, double distance)
        {
            double smallest = double.PositiveInfinity;
            for (int i = 0; i < way.Count && way.DistanceOf(i) < distance; i++)
            {
                smallest = Math.Min(smallest, way.Radius(i));
            }
            return smallest;
        }

        private static double Clean(double seconds)
        {
            return double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0 ? 0.0 : seconds;
        }

        // Phases of all vehicles at the current clock, in row order. step: seconds of the Advance that caused this update.
        private void Update(double step)
        {
            if (onRoad && thereSet && slots.Length > 0) PlaceAlongRoad();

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
                    slot.Show(slot.HasPlace ? VehiclePhase.Ready : VehiclePhase.Waiting, null, 0.0);
                    continue;
                }

                if (onRoad) ShowOnRoad(slot);
                else if (double.IsNaN(slot.ArrivedAt)) PlaceOnWayThere(k, slot, prev);
                else slot.Show(VehiclePhase.OnSite, slot.Way, DistanceOnWay(slot, slot.PlaceThere));

                if (!double.IsNaN(slot.ArrivedAt) && double.IsNaN(slot.LeaveAt)) PlanLeave(slot, prev, k == slots.Length - 1);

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
            double own = clock - ready - Delay(k);
            if (own < 0.0)
            {
                slot.Show(slot.Garaged ? VehiclePhase.Ready : VehiclePhase.Waiting, slot.Way, 0.0);
                return;
            }

            // Keep the gap to the vehicle before, also when that one has left or is gone.
            double limit = prev == null ? double.PositiveInfinity : prev.PlaceThere - slot.Gap - slot.Extra;
            double place = Math.Min(slot.Times.PlaceAt(own) - slot.Shift, limit);
            if (slot.Garaged)
            {
                // Out of the garage: never before the start of its way, and never back.
                place = Math.Max(place, Math.Max(slot.Start, slot.PlaceThere));
                slot.PlaceThere = place;
                if (place <= slot.Start)
                {
                    slot.Show(VehiclePhase.Ready, slot.Way, 0.0);
                    return;
                }
            }
            else if (place < 0.0)
            {
                slot.PlaceThere = 0.0;
                slot.Show(VehiclePhase.Waiting, slot.Way, 0.0);
                return;
            }

            slot.PlaceThere = place;
            if (own >= slot.Times.Total)
            {
                slot.ArrivedAt = clock;
                slot.Show(VehiclePhase.OnSite, slot.Way, DistanceOnWay(slot, place));
            }
            else
            {
                slot.Show(VehiclePhase.Driving, slot.Way, DistanceOnWay(slot, place));
            }
        }

        // When the vehicle wants to leave: the usual stay after the later of fire out and its arrival, plus the extra stay of the last vehicle.
        private double WantLeave(Slot slot, bool last)
        {
            double extra = last && !extraEnded ? extraStay : 0.0;
            return Math.Max(fireEnd, slot.ArrivedAt) + StaySeconds + extra;
        }

        // The earliest the vehicle leaves: the gap after the vehicle before, which leaves first. Nothing before the first.
        private double After(Slot prev)
        {
            if (prev == null || double.IsNaN(prev.LeaveAt)) return 0.0;
            return prev.LeaveAt + departureGap;
        }

        private void PlanLeave(Slot slot, Slot prev, bool last)
        {
            if (double.IsNaN(fireEnd) || (!homeSet && !homeFailed)) return;

            // Wait for the vehicle before, which leaves first.
            if (prev != null && double.IsNaN(prev.LeaveAt) && !prev.Removed) return;
            double after = After(prev);

            double want = WantLeave(slot, last);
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
            slot.HomeStart = curveLength - reach;
            slot.HomePlace = 0.0;
            slot.HomeSpeed = 0.0;
        }

        private void PlaceOnWayHome(Slot slot, Slot prev, double step)
        {
            double drive = clock - slot.LeaveAt;
            if (drive < 0.0)
            {
                slot.Show(VehiclePhase.OnSite, slot.Way, DistanceOnWay(slot, slot.PlaceThere));
                return;
            }

            // It drives like the other cars: behind the vehicle before it, behind a car, and up to a red light.
            double ahead = slot.Ahead, aheadSpeed = slot.AheadSpeed;
            if (prev != null && !prev.Removed)
            {
                // In metres to the end of the route: both ways home end there.
                double gap = slot.HomePath.Length - slot.HomePlace - (prev.HomePath.Length - prev.HomePlace) - slot.Gap + RowSpaceMetres;
                if (gap < ahead)
                {
                    ahead = Math.Max(0.0, gap);
                    aheadSpeed = prev.HomeSpeed;
                }
            }
            Following.Drive(ref slot.HomePlace, ref slot.HomeSpeed, slot.HomeTimes.SpeedAt, ahead, aheadSpeed, Math.Min(step, drive));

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
