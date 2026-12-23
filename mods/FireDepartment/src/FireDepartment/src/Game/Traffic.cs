using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>How a fire truck is in the traffic now.</summary>
    internal enum TruckRole { Hidden, Emergency, Standing, Normal }

    /// <summary>A fire truck, as the traffic sees it.</summary>
    internal sealed class RoadTruck
    {
        internal TruckRole Role;
        internal Route Route;
        internal double Place;       // middle of the truck, metres on the path of the route
        internal double Speed;       // metres per second
        internal double Length;
        internal double Standing;    // seconds at this place, at the fire
        internal double RowFront;    // front of the first truck and rear of the last one, when all stand at the fire
        internal double RowRear;
        internal double SecondsLeft; // until it is at the fire
        internal double WaitedInAll; // seconds of this way home that it stood
        internal double Slow;        // seconds that it drives slower than a walker
        internal double Waited;      // seconds that it stands on its way home
        internal bool Blocked;       // what stands before it is a truck at another fire
        internal bool Leaving;       // not on the road yet: it leaves its station in some seconds
        internal double FreeUntil = double.NegativeInfinity;

        /// <summary>Free metres before the truck and the speed of what is there. Written here, for a truck on its way home.</summary>
        internal double Ahead = double.PositiveInfinity;
        internal double AheadSpeed;

        internal double Front => Place + Length / 2.0;
        internal double Rear => Place - Length / 2.0;
    }

    /// <summary>
    /// The cars of the game and the fire trucks. Before a truck with a siren the cars go to the side and slow down, and no car drives into
    /// the next junction. Cars wait behind a truck, and drive around the trucks at a fire. A truck on its way home drives like the other cars.
    /// No car is added or removed, and nothing of this is saved. It runs only at the moment that the game gives for its traffic data.
    /// </summary>
    internal sealed class Traffic
    {
        /// <summary>The road at the station gets free this many seconds before a truck leaves.</summary>
        internal const double StartSeconds = 4.0;

        /// <summary>The same for a fire near the station: the whole short way gets free, and a queue needs time to drive off.</summary>
        internal const double NearStartSeconds = 15.0;

        /// <summary>A way to a fire up to this many metres is a short one.</summary>
        internal const double NearMetres = 200.0;

        // A car that wants to come out of a lot sees a truck this far in time and metres.
        private const double SeenSeconds = 3.0;
        private const double SeenMetres = 3.0;
        private const double SeenSide = 3.0;

        // The cars before a truck with a siren: so many seconds of its drive, in these limits (metres). Oncoming cars: farther.
        private const double LookSeconds = 5.0;
        private const double LookLeast = 35.0;
        private const double LookMost = 90.0;
        private const double LookOncoming = 1.6;

        // Cars that let a truck pass: speed (m/s), braking (m/s2), and how fast a car goes aside (m/s).
        private const double SlowSpeed = 5.0;
        private const double Braking = 3.5;
        private const double HardBraking = 7.0;
        private const float SlideSpeed = 1.2f;
        private const double SlowMetres = 50.0;

        // The game counts a car below 0.01 m/s as standing.
        private const double Stand = 0.005;

        // A car this near to the side of the truck is in its lane.
        private const double SameLane = 2.2;

        // Space between a truck and the car behind it. At a fire: more, to have the place to drive around.
        private const double SpaceBehind = 2.0;
        private const double SpaceAtFire = 7.0;
        private const double LookBehind = 45.0;

        // The lane at the fire is closed this many seconds before the trucks are there, this far behind their places.
        private const double CloseLaneSeconds = 40.0;
        private const double CloseLaneMetres = 22.0;

        // Around the trucks at a fire: metres to the side, speed, first car after some seconds, free metres on the other lane.
        private const double PassSpace = 0.9;    // between the truck and the car
        private const double PassLane = 3.1;     // middle of the cars that pass, for the look at the other lane
        private const double PassSpeed = 4.0;
        private const double PassAfter = 6.0;
        private const double PassOncoming = 45.0;
        private const double NeighbourLane = 4.2;
        private const double PassRoom = 9.0; // free metres in the lane after the trucks

        // Junction: closed for the others this many seconds before the truck is there.
        private const double JunctionSeconds = 5.0;
        private const double OwnSideSeconds = 3.0;
        private const double LineLook = 25.0;
        private const int HoldTicks = 20;

        // The game takes a car that stands for 120 s out of the traffic: where no car can drive around, the lane opens before.
        private const double ClosedSeconds = 95.0;
        private const double OpenSeconds = 10.0;

        // A truck on its way home looks this far, and stops this far before the line. After a long wait it drives on.
        private const double HomeLook = 50.0;
        private const double LineMetres = 1.0;
        private const double MostWaiting = 60.0;    // in all: then it drives home without waiting, so that a jam ends
        private const double TruckWait = 8.0;       // behind a truck that stands at another fire: it goes past it
        private const double BesideWait = 3.0;
        private const double FreeMetres = 25.0;

        private const byte OnFoot = 1;
        private const byte TrafficLight = 2;

        private struct Moved
        {
            public float Random;        // the same car?
            public Vector2Int Start;    // on the same road?
            public float Offset, Speed; // as the game has set them
            public int Seen;
            public bool Passing;        // on its way around trucks at a fire
        }

        // A car near a truck, in metres on the route of the truck.
        private struct Near
        {
            public int Index;
            public double Low, High;    // ends of the car
            public double Side, Lane;   // metres to the right of the middle of the road; NaN in a junction
            public bool SameWay;
            public double Width, Speed;
            public double Middle => (Low + High) / 2.0;
        }

        private readonly Dictionary<int, Moved> moved = new Dictionary<int, Moved>();
        private readonly List<int> gone = new List<int>();
        private readonly List<Near> near = new List<Near>();
        private readonly List<RoadTruck> trucks;
        private NativeParallelMultiHashMap<int, int> cars;
        private float seconds;
        private int frame;

        /// <summary>The traffic of the open city; null without one.</summary>
        internal static Traffic Current;

        internal Traffic(List<RoadTruck> trucks) => this.trucks = trucks;

        /// <summary>Cars that do something for a truck now.</summary>
        internal int MovedCars => moved.Count;

        /// <summary>
        /// True when a truck is at the place where a car wants to come out of a lot or to cross a lane: the game sees only its own cars.
        /// <paramref name="percent"/>: place of the car on the lane that ends at <paramref name="end"/>.
        /// </summary>
        internal bool IsTaken(Vector2Int end, double percent, double length)
        {
            if (trucks.Count == 0) return false;
            int node = TrafficManager.GetAllNodesIndex(end.x, end.y);
            foreach (RoadTruck truck in trucks)
            {
                if (truck.Role == TruckRole.Hidden || truck.Route == null) continue;
                double side = SideAt(truck.Route, truck.Place);
                foreach (RouteLeg leg in truck.Route.Legs)
                {
                    if (!leg.OnRoad || leg.Start.x != end.x || leg.To - leg.From < 0.1) continue;
                    if (leg.To < truck.Rear || leg.From > truck.Front + truck.Speed * SeenSeconds) continue;
                    foreach (RoadLane lane in leg.Lanes)
                    {
                        if (lane.End != node || (!double.IsNaN(side) && Math.Abs(lane.Side - side) > SeenSide)) continue;
                        double axle = leg.At(lane.SameWay ? percent : 1.0 - percent);
                        double low = lane.SameWay ? axle : axle - length, high = low + length;
                        if (high > truck.Rear - SeenMetres && low < truck.Front + SeenMetres + truck.Speed * SeenSeconds) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Handler of SGModAPI.TrafficUpdated.</summary>
        internal void Update()
        {
            if (trucks.Count == 0 && moved.Count == 0) return;
            seconds = Time.deltaTime;
            if (seconds <= 0f) return;

            frame++;
            cars = TrafficManager._.GetTrafficData();
            foreach (RoadTruck truck in trucks)
            {
                if (truck.Route == null) continue;
                switch (truck.Role)
                {
                    case TruckRole.Emergency:
                        ClearTheWay(truck);
                        break;
                    case TruckRole.Standing:
                        AroundTheFire(truck);
                        break;
                    case TruckRole.Normal:
                        DriveHome(truck);
                        break;
                }
            }
            Release();
        }

        // ---------- the cars near a truck ----------

        // The cars with a part between two places on the route. The first and the last road are used in both directions beyond the route.
        private void Collect(Route route, double from, double to)
        {
            near.Clear();
            List<RouteLeg> legs = route.Legs;
            for (int i = 0; i < legs.Count; i++)
            {
                RouteLeg leg = legs[i];
                if (i > 0 && leg.From > to) break;
                if (i < legs.Count - 1 && leg.To < from) continue;
                if (leg.To - leg.From < 0.1) continue;
                if (leg.OnRoad)
                {
                    foreach (RoadLane lane in leg.Lanes) CollectLane(leg, lane, from, to);
                }
                else
                {
                    CollectJunction(leg, from, to);
                }
            }
        }

        private void CollectLane(RouteLeg leg, RoadLane lane, double from, double to)
        {
            foreach (int index in cars.GetValuesForKey(lane.End))
            {
                TrafficAgent car = TrafficManager.allAgents[index];
                if (!Drives(car) || car.start.x != leg.Start.x || car.destination.x != leg.Start.x) continue;

                double axle = leg.At(lane.SameWay ? car.percentTraveled : 1.0 - car.percentTraveled);
                Body(car, out double behind, out double before, out double width);
                double low = axle - (lane.SameWay ? behind : before), high = axle + (lane.SameWay ? before : behind);
                if (low > to || high < from) continue;
                near.Add(new Near
                {
                    Index = index,
                    Low = low,
                    High = high,
                    Lane = lane.Side,
                    Side = lane.Side + (lane.SameWay ? car.offset : -car.offset),
                    SameWay = lane.SameWay,
                    Width = width,
                    Speed = car.speed,
                });
            }
        }

        private void CollectJunction(RouteLeg leg, double from, double to)
        {
            foreach (int index in cars.GetValuesForKey(TrafficManager.GetAllNodesIndex(leg.End.x, leg.End.y)))
            {
                TrafficAgent car = TrafficManager.allAgents[index];
                if (!Drives(car) || car.destination != leg.End || car.start.x == leg.End.x) continue;
                double axle = leg.To - (1.0 - car.percentTraveled) * car.distance;
                Body(car, out double behind, out double before, out double width);
                double low = axle - behind, high = axle + before;
                if (low > to || high < from) continue;
                near.Add(new Near
                {
                    Index = index,
                    Low = low,
                    High = high,
                    Lane = double.NaN,
                    Side = double.NaN,
                    SameWay = true,
                    Width = width,
                    Speed = car.speed,
                });
            }
        }

        private static bool Drives(in TrafficAgent car) =>
            car.commute != OnFoot
            && (car.state == AgentState.Active || car.state == AgentState.AtRedLight || car.state == AgentState.AtTransitStop);

        // The place of a car in the game is its rear axle. A bus has metres of body behind it.
        private static void Body(in TrafficAgent car, out double behind, out double before, out double width)
        {
            float3 centre = TrafficManager.boxCenters[car.agentTypeIndex], half = TrafficManager.boxExtents[car.agentTypeIndex];
            behind = Math.Max(0.0, half.z - centre.z);
            before = half.z > 0.5f ? half.z + centre.z : car.vehicleLength;
            width = Math.Clamp(2.0 * half.x, 1.6, 2.6);
        }

        private static RouteLeg LegAt(Route route, double place)
        {
            List<RouteLeg> legs = route.Legs;
            for (int i = 0; i < legs.Count - 1; i++)
            {
                if (place < legs[i].To) return legs[i];
            }
            return legs[legs.Count - 1];
        }

        // Metres of the truck to the right of the middle of the road at a place. NaN in a junction.
        private static double SideAt(Route route, double place)
        {
            RouteLeg leg = LegAt(route, place);
            return leg.OnRoad ? leg.Lane + route.ShiftAt(place) : double.NaN;
        }

        private static bool InLane(double carSide, double truckSide) =>
            double.IsNaN(carSide) || double.IsNaN(truckSide) || Math.Abs(carSide - truckSide) < SameLane;

        // Where a car goes to let a truck pass. The truck can be in the middle of the lane of the car (at the station and at the fire):
        // then a car of the outer lane goes to the edge of the road.
        private static double Clear(Route route, in Near car, double middle)
        {
            bool edge = car.SameWay && Math.Abs(car.Lane - middle) < 1.0;
            if (edge)
            {
                RouteLeg leg = LegAt(route, car.Middle);
                if (!leg.OnRoad) edge = false;
                else
                {
                    foreach (RoadLane lane in leg.Lanes)
                    {
                        if (lane.Side > car.Lane + 1.0) edge = false;
                    }
                }
            }
            if (!edge) return Corridor.Clear(car.Side, car.Lane, middle, car.Width);
            return Corridor.Clear(Math.Max(car.Side, middle + 0.5), Math.Max(car.Lane, middle), middle, car.Width, Corridor.MostOnEdge);
        }

        // ---------- a truck with a siren ----------

        private void ClearTheWay(RoadTruck truck)
        {
            double look = Math.Clamp(truck.Speed * LookSeconds, LookLeast, LookMost);
            double front = truck.Front, rear = truck.Rear;
            double side = SideAt(truck.Route, truck.Place);
            double closed = truck.SecondsLeft < CloseLaneSeconds ? truck.RowRear - CloseLaneMetres : double.PositiveInfinity;

            Collect(truck.Route, rear - LookBehind, front + look * LookOncoming);
            foreach (Near car in near)
            {
                if (car.High <= rear)
                {
                    if (car.SameWay && InLane(car.Side, side)) Hold(car.Index, Following.SafeSpeed(rear - SpaceBehind - car.High, truck.Speed), HardBraking);
                    continue;
                }
                if (double.IsNaN(car.Side) || (car.SameWay && car.Low > front + look)) continue;

                double middle = SideAt(truck.Route, Math.Max(car.Middle, truck.Place));
                if (double.IsNaN(middle) || Math.Abs(car.Side - middle) > (Corridor.TruckWidth + car.Width) / 2.0 + 1.0) continue;
                GoTo(car, Clear(truck.Route, car, middle));

                // The cars that are already at the place of the fire drive on.
                bool leaves = car.SameWay && (car.Low > closed || truck.Leaving);
                if (!leaves && car.Middle > truck.Place && car.Low < front + SlowMetres) Hold(car.Index, SlowSpeed, Braking);
            }

            if (closed < double.PositiveInfinity) CloseLane(truck.Route, closed);

            foreach (RouteLeg leg in truck.Route.Legs)
            {
                if (leg.OnRoad || leg.To <= rear) continue;
                if (leg.From > front + look) break;
                double wait = (leg.From - front) / Math.Max(truck.Speed, 3.0);
                if (wait < JunctionSeconds) CloseJunction(leg, wait < OwnSideSeconds);
            }
        }

        // The lane before the place of the fire gets empty: the cars behind this place wait, the others drive on.
        private void CloseLane(Route route, double place)
        {
            if (place < 0.0) return;
            double side = LegAt(route, route.Path.Length).Lane;
            Collect(route, place - LookBehind, place);
            foreach (Near car in near)
            {
                if (car.SameWay && car.High <= place && InLane(car.Lane, side)) Hold(car.Index, Following.SafeSpeed(place - car.High, 0.0), Braking);
            }
        }

        // ---------- trucks at a fire ----------

        private void AroundTheFire(RoadTruck truck)
        {
            Route route = truck.Route;
            double side = SideAt(route, truck.Place);
            double way = double.IsNaN(side) ? double.NaN : PassingSide(LegAt(route, truck.Place), side);
            Collect(route, truck.Rear - LookBehind, truck.RowFront + PassOncoming);

            // The next car: the first one that waits behind this truck.
            int next = -1;
            double nextHigh = double.NegativeInfinity;
            foreach (Near car in near)
            {
                if (double.IsNaN(car.Side) || !Waits(car, truck, side) || car.High <= nextHigh) continue;
                nextHigh = car.High;
                next = car.Index;
            }
            bool open = double.IsNaN(way)
                ? truck.Standing % (ClosedSeconds + OpenSeconds) >= ClosedSeconds
                : truck.Standing > PassAfter && nextHigh > truck.Rear - SpaceAtFire - 3.0 && IsFree(way, side, truck, next);

            foreach (Near car in near)
            {
                if (IsPassing(car.Index))
                {
                    if (car.Low <= truck.RowFront + 1.0) Pass(car, truck, side, way); // else back to its lane
                }
                else if (IsInRow(car, truck, side))
                {
                    // It came between the trucks before they stood: it does not wait there, it drives out.
                    if (double.IsNaN(way) || double.IsNaN(car.Side)) continue;
                    Pass(car, truck, side, way);
                    SetPassing(car.Index);
                }
                else if (Waits(car, truck, side))
                {
                    if (open && double.IsNaN(way)) continue;
                    if (open && car.Index == next)
                    {
                        Pass(car, truck, side, way);
                        SetPassing(car.Index);
                    }
                    else
                    {
                        Hold(car.Index, Following.SafeSpeed(truck.Rear - SpaceAtFire - car.High, 0.0), HardBraking);
                    }
                }
                else if (IsBeside(car, truck) || (!car.SameWay && !double.IsNaN(car.Side) && car.High > truck.Rear - 6.0 && car.Low < truck.Front + 15.0))
                {
                    GoTo(car, Clear(route, car, side)); // it was there before the truck: it does not go back into it
                }
            }
        }

        // First to the side, then forward. way: -1 to the left, 1 to the right.
        private void Pass(in Near car, RoadTruck truck, double side, double way)
        {
            double to = side + way * ((Corridor.TruckWidth + car.Width) / 2.0 + PassSpace);
            GoTo(car, to);
            bool aside = Math.Abs(car.Side - to) < PassSpace || car.High > truck.Rear;
            Hold(car.Index, aside ? PassSpeed : Math.Min(PassSpeed, Following.SafeSpeed(truck.Rear - 1.0 - car.High, 0.0)), Braking);
        }

        private static bool IsBeside(in Near car, RoadTruck truck) =>
            car.SameWay && !double.IsNaN(car.Side) && car.High > truck.Rear && car.Low < truck.Front + 1.0;

        private static bool IsInRow(in Near car, RoadTruck truck, double side) =>
            car.SameWay && car.High > truck.RowRear + 0.5 && car.Low < truck.RowFront + 1.0 && InLane(car.Side, side);

        private bool Waits(in Near car, RoadTruck truck, double side) =>
            car.SameWay && !IsInRow(car, truck, side) && car.High <= truck.Rear + 0.5 && InLane(car.Side, side) && !IsPassing(car.Index);

        // The side where the cars drive around: the lane to the left (-1), else the lane to the right (1). NaN: there is none.
        private static double PassingSide(RouteLeg leg, double side)
        {
            bool right = false;
            foreach (RoadLane lane in leg.Lanes)
            {
                double metres = lane.Side - side;
                if (metres < -1.0 && metres > -NeighbourLane) return -1.0;
                if (metres > 1.0 && metres < NeighbourLane) right = true;
            }
            return right ? 1.0 : double.NaN;
        }

        private bool IsFree(double way, double side, RoadTruck truck, int self)
        {
            double lane = side + way * PassLane;
            foreach (Near car in near)
            {
                if (car.Index == self || double.IsNaN(car.Side)) continue;

                // A row of standing cars after the trucks: no place to come back.
                if (car.SameWay && car.Speed < 1.0 && Math.Abs(car.Side - side) < SameLane && car.High > truck.RowFront && car.Low < truck.RowFront + PassRoom) return false;
                if (Math.Abs(car.Side - lane) > SameLane) continue;
                if (car.SameWay)
                {
                    if (car.High > truck.Rear - SpaceAtFire - 10.0 && car.Low < truck.RowFront + 6.0) return false;
                }
                else if (car.High > truck.Rear - SpaceAtFire && (car.Low < truck.RowFront + 6.0 || car.Speed > 0.5)) return false;
            }
            return true;
        }

        // ---------- a truck on its way home ----------

        private void DriveHome(RoadTruck truck)
        {
            double front = truck.Front, rear = truck.Rear;
            double side = SideAt(truck.Route, truck.Place);
            truck.Ahead = double.PositiveInfinity;
            truck.AheadSpeed = 0.0;
            truck.Blocked = false;
            if (truck.WaitedInAll > MostWaiting) return; // the cars beside and behind it get free too

            Collect(truck.Route, rear - LookBehind, front + HomeLook);
            foreach (Near car in near)
            {
                if (!car.SameWay) continue;
                if (car.High > rear && car.Low < front + 1.0 && !double.IsNaN(side) && IsPassing(car.Index))
                {
                    // The trucks leave the fire while a car drives around them.
                    double way = PassingSide(LegAt(truck.Route, truck.Place), side);
                    if (double.IsNaN(way)) Hold(car.Index, PassSpeed, Braking);
                    else Pass(car, truck, side, way);
                    continue;
                }
                if (IsBeside(car, truck) && !double.IsNaN(side) && !InLane(car.Side, side))
                {
                    // A car that went aside: a truck that drives leaves first. Beside a truck that waits, it drives on.
                    GoTo(car, Clear(truck.Route, car, side));
                    if (car.Middle < truck.Front && truck.Slow < BesideWait && Math.Abs(car.Lane - side) < SameLane) Hold(car.Index, 0.0, Braking);
                    continue;
                }
                if (car.Middle > truck.Place)
                {
                    if (InLane(car.Side, SideAt(truck.Route, Math.Max(car.Low, truck.Place)))) See(truck, car.Low - front, car.Speed);
                }
                else if (InLane(car.Side, side) && !IsPassing(car.Index))
                {
                    Hold(car.Index, Following.SafeSpeed(rear - SpaceBehind - car.High, truck.Speed), HardBraking);
                }
            }

            foreach (RouteLeg leg in truck.Route.Legs)
            {
                if (leg.To <= front) continue;
                if (leg.From > front + HomeLook) break;
                SeeTrucks(truck, leg);
                if (leg.OnRoad && leg.To - front < HomeLook && IsRed(TrafficManager.GetAllNodesIndex(leg.End.x, leg.End.y)))
                {
                    See(truck, leg.To - LineMetres - front, 0.0);
                }
            }

            truck.Waited = truck.Speed < 0.1 ? truck.Waited + seconds : 0.0;
            if (truck.Speed < 0.1) truck.WaitedInAll += seconds;
            truck.Slow = truck.Speed < 1.0 ? truck.Slow + seconds : 0.0;
            if (truck.Blocked && truck.Waited > TruckWait) truck.FreeUntil = truck.Place + FreeMetres;
            if (truck.Place < truck.FreeUntil) truck.Ahead = double.PositiveInfinity;
        }

        // Trucks of other fires in the same lane.
        private void SeeTrucks(RoadTruck truck, RouteLeg leg)
        {
            bool before = true;
            foreach (RoadTruck other in trucks)
            {
                if (other == truck)
                {
                    before = false;
                    continue;
                }
                if (other.Route == null || other.Route == truck.Route || other.Role == TruckRole.Hidden || other.Role == TruckRole.Emergency) continue;
                RouteLeg at = LegAt(other.Route, other.Place);
                if (at.Start != leg.Start || at.End != leg.End || at.To - at.From < 0.1) continue;
                double place = leg.At(at.ShareAt(other.Place));
                if (place < truck.Place || (place == truck.Place && !before)) continue;
                double metres = place - other.Length / 2.0 - truck.Front;
                if (other.Role == TruckRole.Standing && metres < truck.Ahead) truck.Blocked = true;
                See(truck, metres, other.Role == TruckRole.Normal ? other.Speed : 0.0);
            }
        }

        private static void See(RoadTruck truck, double metres, double speed)
        {
            if (metres >= truck.Ahead) return;
            truck.Ahead = Math.Max(0.0, metres);
            truck.AheadSpeed = speed;
        }

        private static bool IsRed(int node)
        {
            NodeRule rule = TrafficManager.nodeRules[node];
            return rule.control == TrafficLight
                   && TrafficManager.LightCode(TrafficManager.signals[rule.junction], rule.phase, false, TrafficManager.gameTick, out _) != 0;
        }

        // ---------- what a car does ----------

        // The values of the game for this car are kept, to give them back.
        private bool Take(int index, in TrafficAgent car)
        {
            bool known = moved.TryGetValue(index, out Moved was) && was.Random == car.random && was.Start == car.start;
            if (!known) was = new Moved { Random = car.random, Start = car.start, Offset = car.nextOffset, Speed = car.maxSpeed };
            bool first = !known || was.Seen != frame;
            was.Seen = frame;
            moved[index] = was;
            return first;
        }

        // Goes softly to a place beside its lane, also when it stands: the game moves only driving cars to the side.
        private void GoTo(in Near near, double side)
        {
            if (double.IsNaN(side) || double.IsNaN(near.Lane)) return; // in a junction there is no lane
            TrafficAgent car = TrafficManager.allAgents[near.Index];
            if (Take(near.Index, car)) car.maxSpeed = moved[near.Index].Speed;
            car.nextOffset = (float)(near.SameWay ? side - near.Lane : near.Lane - side);
            float step = Mathf.Clamp(car.nextOffset - car.offset, -SlideSpeed * seconds, SlideSpeed * seconds);
            car.offset += step;
            car.lanePosition += (float3)(car.rotation * Vector3.right) * step;
            TrafficManager.allAgents[near.Index] = car;
        }

        // Not faster than this. More than one truck can ask in the same frame: the lowest speed counts.
        private void Hold(int index, double speed, double braking)
        {
            TrafficAgent car = TrafficManager.allAgents[index];
            float most = Take(index, car) ? moved[index].Speed : car.maxSpeed;
            double least = Math.Max(Stand, Math.Max(speed, car.speed - braking * seconds));
            car.maxSpeed = Math.Min(most, (float)least);
            TrafficManager.allAgents[index] = car;
        }

        private bool IsPassing(int index)
        {
            if (!moved.TryGetValue(index, out Moved was) || !was.Passing) return false;
            TrafficAgent car = TrafficManager.allAgents[index];
            return was.Random == car.random && was.Start == car.start;
        }

        private void SetPassing(int index)
        {
            Moved was = moved[index];
            was.Passing = true;
            moved[index] = was;
        }

        // The cars that no truck needs any more get the values of the game back. On a new road the game has already set new values.
        private void Release()
        {
            if (moved.Count == 0) return;
            gone.Clear();
            foreach (KeyValuePair<int, Moved> entry in moved)
            {
                if (entry.Value.Seen == frame) continue;
                gone.Add(entry.Key);
                if (entry.Key >= TrafficManager.allAgents.Length) continue;
                TrafficAgent car = TrafficManager.allAgents[entry.Key];
                if (car.random != entry.Value.Random || car.start != entry.Value.Start) continue;
                car.nextOffset = entry.Value.Offset;
                car.maxSpeed = entry.Value.Speed;
                TrafficManager.allAgents[entry.Key] = car;
            }
            foreach (int index in gone) moved.Remove(index);
        }

        // ---------- junctions that are closed for a moment ----------

        private void CloseJunction(RouteLeg leg, bool ownSide)
        {
            int junction = TrafficManager.nodeRules[TrafficManager.GetAllNodesIndex(leg.Start.x, leg.Start.y)].junction;
            RoadIntersection[] all = RoadManager.allIntersections;
            RoadIntersection crossing = junction >= 0 && junction < all.Length ? all[junction] : null;
            if (crossing == null) return;

            foreach (Vector2Int branch in crossing.splinesBranch)
            {
                bool own = branch.x == leg.Start.x && branch.y == (leg.Start.y >= 10 ? 1 : 0);
                if (own && !ownSide) continue;
                for (int lane = 0; lane < 10; lane++)
                {
                    int index = TrafficManager.GetAllNodesIndex(branch.x, branch.y * 10 + lane);
                    TrafficNode node = TrafficManager.allNodes[index];
                    if (node.exists && node.commute != OnFoot && node.Arrives)
                    {
                        Close(index);
                        if (!own) HoldAtLine(index);
                    }
                }
            }
        }

        // The request does not stop a car in the last metres before the line. A car that is too fast to stop drives on.
        private void HoldAtLine(int node)
        {
            foreach (int index in cars.GetValuesForKey(node))
            {
                TrafficAgent car = TrafficManager.allAgents[index];
                if (!Drives(car) || car.start.x != car.destination.x) continue;
                Body(car, out _, out double before, out _);
                double left = (1.0 - car.percentTraveled) * car.distance - before;
                if (left < -0.5 || left > LineLook || car.speed * car.speed > 2.0 * HardBraking * (left + 1.0)) continue;
                Hold(index, Following.SafeSpeed(left, 0.0), HardBraking);
            }
        }

        // The game has the same request for a car that leaves a parking place. It ends by itself.
        private static void Close(int node) =>
            TrafficManager.mergeRequests[node] = new MergeRequest { percent = 1f, untilTick = TrafficManager.gameTick + HoldTicks };
    }
}
