using System;

namespace FireDepartment.Core
{
    /// <summary>A figure of the crew: 1 of 7 stiff parts is moved by the pose; the figure stands at its place.</summary>
    public enum CrewPose { Stand, Panel, Hose, Watch }

    /// <summary>Which place a figure has at its truck.</summary>
    public enum CrewRole { Panel, Hose, LadderBase }

    /// <summary>Angles of the figure in degrees (arm and leg pitch: positive moves the part forward) and the body drop in metres.</summary>
    public readonly struct PoseAngles
    {
        public PoseAngles(double bodyPitch, double headYaw, double leftArm, double rightArm, double leftLeg, double rightLeg, double bodyDrop)
        {
            BodyPitch = bodyPitch;
            HeadYaw = headYaw;
            LeftArm = leftArm;
            RightArm = rightArm;
            LeftLeg = leftLeg;
            RightLeg = rightLeg;
            BodyDrop = bodyDrop;
        }

        public double BodyPitch { get; }
        public double HeadYaw { get; }
        public double LeftArm { get; }
        public double RightArm { get; }
        public double LeftLeg { get; }
        public double RightLeg { get; }

        /// <summary>How far the body is lowered, in metres.</summary>
        public double BodyDrop { get; }
    }

    /// <summary>
    /// A fire that trucks fight. <see cref="Id"/>: the lot index, the same for the fire for as long as it burns or stands.
    /// <see cref="OutAt"/>: game second when it went out; +infinity while it burns.
    /// </summary>
    public readonly struct CrewFire
    {
        public CrewFire(int id, double x, double y, double z, double outAt)
        {
            Id = id;
            X = x;
            Y = y;
            Z = z;
            OutAt = outAt;
        }

        public int Id { get; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double OutAt { get; }
    }

    /// <summary>
    /// A truck on a site. Position and <see cref="Heading"/> are in the world; <see cref="WallDistance"/>, <see cref="WallX"/> and
    /// <see cref="WallZ"/> are in the truck's coordinates (x right, z forward). <see cref="Fire"/> is the index of its fire in the fires array.
    /// <see cref="Id"/> does not change while the truck is on site. <see cref="OnSiteAt"/> and <see cref="LeaveAt"/> are game seconds
    /// (+infinity: never leaves).
    /// </summary>
    public readonly struct CrewTruck
    {
        public CrewTruck(int id, double x, double y, double z, double heading, bool ladder, int fire, int kerbSide,
            double onSiteAt, double leaveAt, double wallDistance, double wallX, double wallZ, int seed)
        {
            Id = id;
            X = x;
            Y = y;
            Z = z;
            Heading = heading;
            Ladder = ladder;
            Fire = fire;
            KerbSide = kerbSide;
            OnSiteAt = onSiteAt;
            LeaveAt = leaveAt;
            WallDistance = wallDistance;
            WallX = wallX;
            WallZ = wallZ;
            Seed = seed;
        }

        public int Id { get; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        /// <summary>World yaw of the truck in degrees; 0 = forward along +z, positive to the right.</summary>
        public double Heading { get; }

        /// <summary>True for a ladder truck (1 man at the base of the ladder); false for an engine (pump panel and hose man).</summary>
        public bool Ladder { get; }

        /// <summary>Index of the fire of this truck in the fires array.</summary>
        public int Fire { get; }

        /// <summary>
        /// Kerb side of the truck: +1 right, -1 left, 0 unknown or no free place. All figures stand on this side; with 0 the truck has no figures.
        /// Other values count by their sign.
        /// </summary>
        public int KerbSide { get; }

        public double OnSiteAt { get; }
        public double LeaveAt { get; }

        /// <summary>Flat distance in metres from the hose point to the wall; NaN or infinity: no wall.</summary>
        public double WallDistance { get; }

        /// <summary>Unit direction from the hose point toward the wall, in truck coordinates.</summary>
        public double WallX { get; }
        public double WallZ { get; }

        /// <summary>Seed of the slow head turn of the watching figures.</summary>
        public int Seed { get; }
    }

    /// <summary>One figure for this frame: its truck and role, place in the world, yaw in degrees and pose.</summary>
    public readonly struct CrewFigure
    {
        public CrewFigure(int truck, CrewRole role, double x, double y, double z, double yaw, PoseAngles pose)
        {
            Truck = truck;
            Role = role;
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            Pose = pose;
        }

        /// <summary>Index of the truck in the trucks array.</summary>
        public int Truck { get; }
        public CrewRole Role { get; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double Yaw { get; }
        public PoseAngles Pose { get; }
    }

    /// <summary>
    /// What <see cref="CrewScene.Figures"/> keeps from one frame to the next: the fires chosen and the trucks that had figures.
    /// The caller keeps one object for the whole time of a scene. Fixed arrays: no memory is made in a frame.
    /// </summary>
    public sealed class CrewMemory
    {
        internal readonly int[] FireIds = new int[CrewScene.NearFires];
        internal int FireCount;
        internal int[] TruckIds = new int[CrewScene.MaxFigures];
        internal int TruckCount;
        internal int[] NextTruckIds = new int[CrewScene.MaxFigures];
        internal int NextTruckCount;

        /// <summary>Forgets the fires and trucks: the next frame chooses as if none had figures before.</summary>
        public void Clear()
        {
            FireCount = 0;
            TruckCount = 0;
            NextTruckCount = 0;
        }

        internal bool HasFire(int id)
        {
            for (int i = 0; i < FireCount; i++)
            {
                if (FireIds[i] == id) return true;
            }
            return false;
        }

        internal bool HasTruck(int id)
        {
            for (int i = 0; i < TruckCount; i++)
            {
                if (TruckIds[i] == id) return true;
            }
            return false;
        }

        internal void AddNextTruck(int id)
        {
            if (NextTruckCount < NextTruckIds.Length) NextTruckIds[NextTruckCount++] = id;
        }

        // Stores the chosen fires (indexes into the fires of this frame, -1: none) and the trucks that got figures.
        internal void Remember(CrewFire[] fires, int first, int second)
        {
            FireCount = 0;
            if (first >= 0) FireIds[FireCount++] = fires[first].Id;
            if (second >= 0) FireIds[FireCount++] = fires[second].Id;

            int[] swap = TruckIds;
            TruckIds = NextTruckIds;
            NextTruckIds = swap;
            TruckCount = NextTruckCount;
            NextTruckCount = 0;
        }
    }

    /// <summary>
    /// The firefighters at the fire: where each man stands at a truck and how he is posed. Pure math, no allocation in a frame:
    /// the caller gives the buffers and the <see cref="CrewMemory"/>.
    /// </summary>
    public static class CrewScene
    {
        /// <summary>Most figures in one frame.</summary>
        public const int MaxFigures = 8;

        /// <summary>Most fires with figures in one frame: the nearest ones, kept while they stay the nearest.</summary>
        public const int NearFires = 2;

        /// <summary>A truck with no figures before gets them when the camera is nearer than this, in metres (flat distance).</summary>
        public const double NearDistance = 150.0;

        /// <summary>A truck that has figures keeps them until the camera is this far, in metres (flat distance).</summary>
        public const double KeepDistance = 165.0;

        /// <summary>A chosen fire stays chosen until another fire is nearer than this share of its distance (20 % nearer).</summary>
        public const double FireKeepShare = 0.8;

        /// <summary>Seconds to walk from the door point to the place, and back.</summary>
        public const double WalkSeconds = 1.5;

        /// <summary>A truck needs this many seconds on site for the walk out and the walk back. Shorter stays get no figures.</summary>
        public const double MinStaySeconds = 2.0 * WalkSeconds;

        /// <summary>Seconds for a change of pose.</summary>
        public const double PoseChangeSeconds = 0.5;

        /// <summary>Seconds for one full turn of the watching head.</summary>
        public const double WatchCycleSeconds = 8.0;

        /// <summary>Largest head yaw of the watching figure, in degrees.</summary>
        public const double WatchYaw = 40.0;

        // Truck coordinates, for kerb side k (x = k * distance): the places, the door point inside the body, and the hose man.
        private const double PlaceX = 1.85;
        private const double PumpZ = 2.0;
        private const double LadderZ = 0.0;
        private const double DoorX = 1.0;
        private const double HoseZ = 4.0;

        // Hose man: the wall must be on the kerb side, 4.5 to 25 m away sideways. He stands 2 m short of the wall's side
        // line, between 2.5 and 4 m from the middle of the truck.
        private const double HoseMinLateral = 4.5;
        private const double HoseMaxLateral = 25.0;
        private const double HoseClearance = 2.0;
        private const double HoseMinReach = 2.5;
        private const double HoseMaxReach = 4.0;

        // Leg angle of the walk: left +-20 degrees, right the opposite, two steps in WalkSeconds (one full swing).
        private const double GaitDegrees = 20.0;

        // Yaw of a figure in the truck's frame: facing the truck, and facing outward (the way it walks out).
        private const double FacingTruck = 90.0;

        private static readonly PoseAngles StandPose = new PoseAngles(0, 0, 0, 0, 0, 0, 0);
        private static readonly PoseAngles PanelPose = new PoseAngles(10, 0, 45, 60, 0, 0, 0);
        private static readonly PoseAngles HosePose = new PoseAngles(12, 0, 55, 35, 25, -20, 0.08);

        /// <summary>Angles of a pose. Only <see cref="CrewPose.Watch"/> depends on the time and the seed.</summary>
        public static PoseAngles PoseOf(CrewPose pose, double time, int seed)
        {
            switch (pose)
            {
                case CrewPose.Panel: return PanelPose;
                case CrewPose.Hose: return HosePose;
                case CrewPose.Watch:
                    double head = WatchYaw * Math.Sin(2.0 * Math.PI * time / WatchCycleSeconds + WatchPhase(seed));
                    return new PoseAngles(0, head, 0, 0, 0, 0, 0);
                default: return StandPose;
            }
        }

        /// <summary>Straight blend of two poses; <paramref name="t"/> from 0 (a) to 1 (b).</summary>
        public static PoseAngles Blend(PoseAngles a, PoseAngles b, double t)
        {
            return new PoseAngles(
                Lerp(a.BodyPitch, b.BodyPitch, t),
                Lerp(a.HeadYaw, b.HeadYaw, t),
                Lerp(a.LeftArm, b.LeftArm, t),
                Lerp(a.RightArm, b.RightArm, t),
                Lerp(a.LeftLeg, b.LeftLeg, t),
                Lerp(a.RightLeg, b.RightLeg, t),
                Lerp(a.BodyDrop, b.BodyDrop, t));
        }

        /// <summary>The pose at a time: from <paramref name="from"/> to <paramref name="to"/>, the change starting at <paramref name="changeAt"/>.</summary>
        public static PoseAngles PoseAt(CrewPose from, CrewPose to, double changeAt, double time, int seed)
        {
            return Blend(PoseOf(from, time, seed), PoseOf(to, time, seed), Clamp01((time - changeAt) / PoseChangeSeconds));
        }

        /// <summary>
        /// Writes the figures of this frame into <paramref name="output"/> and returns how many. At most <see cref="MaxFigures"/>
        /// (or the length of the buffer, when shorter). Fires: the <see cref="NearFires"/> chosen ones, nearest first. Trucks: in array order,
        /// with a kerb side, on site, nearer than <see cref="NearDistance"/> (or <see cref="KeepDistance"/> when they had figures before).
        /// Engine: panel man, then hose man. <paramref name="memory"/> is updated for the next frame.
        /// </summary>
        public static int Figures(CrewFire[] fires, int fireCount, CrewTruck[] trucks, int truckCount, double cameraX, double cameraZ,
            double time, CrewFigure[] output, CrewMemory memory)
        {
            if (memory == null) throw new ArgumentNullException(nameof(memory));
            int fireN = Math.Min(fireCount, fires.Length);
            int truckN = Math.Min(truckCount, trucks.Length);
            int limit = Math.Min(MaxFigures, output.Length);

            ChooseFires(fires, fireN, cameraX, cameraZ, memory, out int first, out int second);
            memory.NextTruckCount = 0;
            int count = 0;
            if (first >= 0) count = AddFire(fires, first, trucks, truckN, cameraX, cameraZ, time, output, count, limit, memory);
            if (second >= 0) count = AddFire(fires, second, trucks, truckN, cameraX, cameraZ, time, output, count, limit, memory);
            memory.Remember(fires, first, second);
            return count;
        }

        // The chosen fires: the ones of the last frame that no other fire beats by 20 %, then the nearest others. Nearest first.
        private static void ChooseFires(CrewFire[] fires, int n, double cameraX, double cameraZ, CrewMemory memory, out int first, out int second)
        {
            first = -1;
            second = -1;
            for (int m = 0; m < memory.FireCount; m++)
            {
                int index = IndexOfFire(fires, n, memory.FireIds[m]);
                if (index < 0 || BeatenByOther(fires, n, index, cameraX, cameraZ, memory)) continue;
                if (first < 0) first = index;
                else if (second < 0 && index != first) second = index;
            }
            if (first < 0) first = Nearest(fires, n, cameraX, cameraZ, -1, -1);
            if (second < 0) second = Nearest(fires, n, cameraX, cameraZ, first, -1);
            if (first >= 0 && second >= 0 && FireDistance(fires[second], cameraX, cameraZ) < FireDistance(fires[first], cameraX, cameraZ))
            {
                int swap = first;
                first = second;
                second = swap;
            }
        }

        // True when a fire that was not chosen before is nearer than the share of this fire's distance.
        private static bool BeatenByOther(CrewFire[] fires, int n, int index, double cameraX, double cameraZ, CrewMemory memory)
        {
            double limit = FireKeepShare * FireDistance(fires[index], cameraX, cameraZ);
            for (int g = 0; g < n; g++)
            {
                if (g == index || memory.HasFire(fires[g].Id)) continue;
                if (FireDistance(fires[g], cameraX, cameraZ) < limit) return true;
            }
            return false;
        }

        private static int IndexOfFire(CrewFire[] fires, int n, int id)
        {
            for (int i = 0; i < n; i++)
            {
                if (fires[i].Id == id) return i;
            }
            return -1;
        }

        // Index of the nearest fire other than the two given (-1: none to skip); -1 when there is none.
        private static int Nearest(CrewFire[] fires, int n, double x, double z, int skipA, int skipB)
        {
            int best = -1;
            double bestDistance = double.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (i == skipA || i == skipB) continue;
                double d = FireDistance(fires[i], x, z);
                if (best < 0 || d < bestDistance)
                {
                    best = i;
                    bestDistance = d;
                }
            }
            return best;
        }

        // Adds the figures of the trucks of one chosen fire, up to the limit. Returns the new count.
        private static int AddFire(CrewFire[] fires, int fire, CrewTruck[] trucks, int truckN, double cameraX, double cameraZ, double time,
            CrewFigure[] output, int count, int limit, CrewMemory memory)
        {
            for (int t = 0; t < truckN && count < limit; t++)
            {
                CrewTruck truck = trucks[t];
                if (truck.Fire != fire) continue;
                int k = Math.Sign(truck.KerbSide);
                if (k == 0) continue;
                if (time < truck.OnSiteAt || time >= truck.LeaveAt) continue;
                if (truck.LeaveAt - truck.OnSiteAt < MinStaySeconds) continue;

                double range = memory.HasTruck(truck.Id) ? KeepDistance : NearDistance;
                if (Flat(truck.X - cameraX, truck.Z - cameraZ) >= range) continue;

                double fireOut = fires[fire].OutAt;
                if (truck.Ladder)
                {
                    output[count++] = Figure(t, truck, k, CrewRole.LadderBase, PlaceX * k, LadderZ, -k * FacingTruck, fireOut, time);
                }
                else
                {
                    output[count++] = Figure(t, truck, k, CrewRole.Panel, PlaceX * k, PumpZ, -k * FacingTruck, fireOut, time);
                    if (count < limit && HoseSpot(truck, k, out double hoseX, out double hoseYaw))
                    {
                        output[count++] = Figure(t, truck, k, CrewRole.Hose, hoseX, HoseZ, hoseYaw, fireOut, time);
                    }
                }
                memory.AddNextTruck(truck.Id);
            }
            return count;
        }

        // The hose man's place for this truck: false when there is none (no wall, or not on the kerb side, or not 4.5 to 25 m away).
        private static bool HoseSpot(CrewTruck truck, int k, out double x, out double yaw)
        {
            x = 0.0;
            yaw = 0.0;
            if (double.IsNaN(truck.WallDistance) || double.IsInfinity(truck.WallDistance)) return false;
            double lateral = truck.WallDistance * truck.WallX * k;
            if (!(lateral >= HoseMinLateral && lateral <= HoseMaxLateral)) return false;

            double reach = Math.Min(HoseMaxReach, Math.Max(HoseMinReach, lateral - HoseClearance));
            x = k * reach;
            yaw = Degrees(Math.Atan2(truck.WallX, truck.WallZ));
            return true;
        }

        /// <summary>
        /// The figure at a time, from its walk out (<see cref="WalkSeconds"/> from the door point to the place, facing where it goes),
        /// its place (the pose of the role), and its walk back (from the place to the door point, facing the truck).
        /// The caller only asks for times from OnSiteAt to LeaveAt.
        /// </summary>
        private static CrewFigure Figure(int index, CrewTruck truck, int k, CrewRole role, double px, double pz, double placeYaw,
            double fireOut, double time)
        {
            double arrival = truck.OnSiteAt + WalkSeconds;
            double leaving = truck.LeaveAt - WalkSeconds;
            double door = k * DoorX;
            double lx;
            double yaw;
            PoseAngles pose;

            if (time >= leaving)
            {
                double s = Clamp01((time - leaving) / WalkSeconds);
                lx = Lerp(px, door, s);
                yaw = Turn(placeYaw, -k * FacingTruck, (time - leaving) / PoseChangeSeconds);
                pose = Blend(PlacePose(role, arrival, fireOut, time, truck.Seed), Walk(leaving, time), Clamp01((time - leaving) / PoseChangeSeconds));
            }
            else if (time < arrival)
            {
                double s = Clamp01((time - truck.OnSiteAt) / WalkSeconds);
                lx = Lerp(door, px, s);
                yaw = k * FacingTruck;
                pose = Walk(truck.OnSiteAt, time);
            }
            else
            {
                lx = px;
                yaw = Turn(k * FacingTruck, placeYaw, (time - arrival) / PoseChangeSeconds);
                pose = PlacePose(role, arrival, fireOut, time, truck.Seed);
            }
            return Place(index, truck, role, lx, pz, yaw, pose);
        }

        // A turn on the spot the short way, t from 0 to 1.
        private static double Turn(double from, double to, double t)
        {
            double difference = Math.IEEERemainder(to - from, 360.0);
            return from + difference * Clamp01(t);
        }

        // The pose at the place. The change from standing starts at the arrival.
        private static PoseAngles PlacePose(CrewRole role, double arrival, double fireOut, double time, int seed)
        {
            switch (role)
            {
                case CrewRole.Panel:
                    return PoseAt(CrewPose.Stand, CrewPose.Panel, arrival, time, seed);
                case CrewRole.Hose:
                    // The hose man sprays while the fire burns; once it is out he stands and watches.
                    if (!(fireOut > arrival)) return PoseAt(CrewPose.Stand, CrewPose.Watch, arrival, time, seed);
                    if (time < fireOut) return PoseAt(CrewPose.Stand, CrewPose.Hose, arrival, time, seed);
                    return Blend(PoseAt(CrewPose.Stand, CrewPose.Hose, arrival, fireOut, seed), PoseOf(CrewPose.Watch, time, seed),
                        Clamp01((time - fireOut) / PoseChangeSeconds));
                default:
                    return PoseAt(CrewPose.Stand, CrewPose.Watch, arrival, time, seed);
            }
        }

        // The walk: arms still, legs swing +-20 degrees in opposite directions; one full swing is two steps.
        private static PoseAngles Walk(double start, double time)
        {
            double leg = GaitDegrees * Math.Sin(2.0 * Math.PI * Clamp01((time - start) / WalkSeconds));
            return new PoseAngles(0, 0, 0, 0, leg, -leg, 0);
        }

        // Truck coordinates to the world: x right, z forward, rotated by the heading (degrees, positive to the right).
        private static CrewFigure Place(int index, CrewTruck truck, CrewRole role, double lx, double lz, double localYaw, PoseAngles pose)
        {
            double h = truck.Heading * Math.PI / 180.0;
            double c = Math.Cos(h);
            double s = Math.Sin(h);
            double wx = truck.X + lx * c + lz * s;
            double wz = truck.Z - lx * s + lz * c;
            return new CrewFigure(index, role, wx, truck.Y, wz, truck.Heading + localYaw, pose);
        }

        // Distance from the camera to a fire, flat.
        private static double FireDistance(CrewFire fire, double x, double z) => Flat(fire.X - x, fire.Z - z);

        // A fixed phase in [0, 2π) for a seed, so that the men do not turn in step.
        private static double WatchPhase(int seed)
        {
            uint h = unchecked((uint)seed * 2654435761u);
            return h / 4294967296.0 * 2.0 * Math.PI;
        }

        private static double Flat(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);

        private static double Degrees(double radians) => radians * 180.0 / Math.PI;

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private static double Clamp01(double v) => v <= 0.0 ? 0.0 : v >= 1.0 ? 1.0 : v;
    }
}
