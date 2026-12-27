using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class CrewSceneTests
    {
        private const double Inf = double.PositiveInfinity;
        private const double NoWall = double.NaN;
        private const double Step = 0.05;

        // Places of the spec, in truck coordinates for kerb side +1, indexed by CrewRole (Panel, Hose, LadderBase).
        private static readonly double[] PlaceZ = { 2.0, 4.0, 0.0 };

        private static CrewTruck Engine(int id, double x, double z, double heading, int fire, int kerb = 1, double onSite = 0.0, double leave = Inf,
            double wall = 10.0, double wallX = 0.0, double wallZ = 1.0, int seed = 1) =>
            new CrewTruck(id, x, 0.0, z, heading, false, fire, kerb, onSite, leave, wall, wallX, wallZ, seed);

        private static CrewTruck Ladder(int id, double x, double z, double heading, int fire, int kerb = 1, double onSite = 0.0, double leave = Inf,
            int seed = 1) =>
            new CrewTruck(id, x, 0.0, z, heading, true, fire, kerb, onSite, leave, NoWall, 0.0, 0.0, seed);

        private static CrewFire Burning(int id, double x, double z) => new CrewFire(id, x, 0.0, z, Inf);

        private static int Run(CrewFire[] fires, CrewTruck[] trucks, double camX, double camZ, double time, CrewFigure[] output,
            CrewMemory memory = null) =>
            CrewScene.Figures(fires, fires.Length, trucks, trucks.Length, camX, camZ, time, output, memory ?? new CrewMemory());

        // Truck coordinates of a world point of a figure: x right, z forward (the inverse of the placing).
        private static (double X, double Z) Local(CrewTruck truck, CrewFigure figure)
        {
            double h = truck.Heading * Math.PI / 180.0;
            double dx = figure.X - truck.X;
            double dz = figure.Z - truck.Z;
            return (dx * Math.Cos(h) - dz * Math.Sin(h), dx * Math.Sin(h) + dz * Math.Cos(h));
        }

        // ---- Poses ----

        [Fact]
        public void Stand_IsAllZero()
        {
            var p = CrewScene.PoseOf(CrewPose.Stand, 3.0, 1);
            Assert.Equal(0.0, p.BodyPitch);
            Assert.Equal(0.0, p.HeadYaw);
            Assert.Equal(0.0, p.LeftArm);
            Assert.Equal(0.0, p.RightArm);
            Assert.Equal(0.0, p.LeftLeg);
            Assert.Equal(0.0, p.RightLeg);
            Assert.Equal(0.0, p.BodyDrop);
        }

        [Fact]
        public void Panel_And_Hose_HaveTheSpecValues()
        {
            var panel = CrewScene.PoseOf(CrewPose.Panel, 0.0, 1);
            Assert.Equal(10, panel.BodyPitch);
            Assert.Equal(0, panel.HeadYaw);
            Assert.Equal(45, panel.LeftArm);
            Assert.Equal(60, panel.RightArm);
            Assert.Equal(0, panel.LeftLeg);
            Assert.Equal(0, panel.RightLeg);
            Assert.Equal(0, panel.BodyDrop);

            var hose = CrewScene.PoseOf(CrewPose.Hose, 0.0, 1);
            Assert.Equal(12, hose.BodyPitch);
            Assert.Equal(0, hose.HeadYaw);
            Assert.Equal(55, hose.LeftArm);
            Assert.Equal(35, hose.RightArm);
            Assert.Equal(25, hose.LeftLeg);
            Assert.Equal(-20, hose.RightLeg);
            Assert.Equal(0.08, hose.BodyDrop, 9);
        }

        [Fact]
        public void Watch_HeadStaysInRangeAndReachesIt()
        {
            double most = 0.0;
            for (int i = 0; i <= 800; i++)
            {
                double yaw = CrewScene.PoseOf(CrewPose.Watch, i * 0.01, 7).HeadYaw;
                Assert.InRange(yaw, -40.0 - 1e-9, 40.0 + 1e-9);
                most = Math.Max(most, Math.Abs(yaw));
            }
            Assert.True(most > 39.9);
        }

        [Fact]
        public void Watch_OneFullCycleIsEightSeconds()
        {
            for (double t = 0.0; t < 8.0; t += 0.37)
            {
                double a = CrewScene.PoseOf(CrewPose.Watch, t, 3).HeadYaw;
                double b = CrewScene.PoseOf(CrewPose.Watch, t + 8.0, 3).HeadYaw;
                Assert.Equal(a, b, 9);
            }
        }

        [Fact]
        public void Watch_SeedsGiveDifferentPhases()
        {
            double a = CrewScene.PoseOf(CrewPose.Watch, 0.0, 1).HeadYaw;
            double b = CrewScene.PoseOf(CrewPose.Watch, 0.0, 2).HeadYaw;
            Assert.NotEqual(a, b);
        }

        [Fact]
        public void Watch_SameSeedSameYaw()
        {
            Assert.Equal(CrewScene.PoseOf(CrewPose.Watch, 2.5, 9).HeadYaw, CrewScene.PoseOf(CrewPose.Watch, 2.5, 9).HeadYaw);
        }

        [Fact]
        public void PoseChange_IsLinearOverHalfASecond()
        {
            var before = CrewScene.PoseAt(CrewPose.Stand, CrewPose.Panel, 10.0, 9.0, 1);
            Assert.Equal(0.0, before.RightArm);

            var middle = CrewScene.PoseAt(CrewPose.Stand, CrewPose.Panel, 10.0, 10.25, 1);
            Assert.Equal(5.0, middle.BodyPitch, 9);
            Assert.Equal(30.0, middle.RightArm, 9);
            Assert.Equal(22.5, middle.LeftArm, 9);

            var after = CrewScene.PoseAt(CrewPose.Stand, CrewPose.Panel, 10.0, 11.0, 1);
            Assert.Equal(10.0, after.BodyPitch);
            Assert.Equal(60.0, after.RightArm);
        }

        [Fact]
        public void Blend_IsLinear()
        {
            var a = new PoseAngles(0, 0, 0, 0, 0, 0, 0);
            var b = new PoseAngles(10, 20, 30, 40, 50, 60, 0.2);
            var mid = CrewScene.Blend(a, b, 0.5);
            Assert.Equal(5, mid.BodyPitch, 9);
            Assert.Equal(10, mid.HeadYaw, 9);
            Assert.Equal(15, mid.LeftArm, 9);
            Assert.Equal(20, mid.RightArm, 9);
            Assert.Equal(25, mid.LeftLeg, 9);
            Assert.Equal(30, mid.RightLeg, 9);
            Assert.Equal(0.1, mid.BodyDrop, 9);
        }

        // ---- Kerb side, places, the hose man ----

        [Fact]
        public void KerbSide_Zero_HasNoFigures()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 0), Ladder(2, 0.0, 0.0, 0.0, 0, kerb: 0) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            for (double t = 0.0; t < 20.0; t += 0.5)
            {
                Assert.Equal(0, Run(fires, trucks, 0.0, -30.0, t, output));
            }
        }

        [Fact]
        public void Engine_OnTheRightKerb_PanelManAndHoseManOnTheRight()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, wall: 10.0, wallX: 0.6, wallZ: 0.8) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            int n = Run(fires, trucks, 0.0, -30.0, 10.0, output);

            Assert.Equal(2, n);
            Assert.Equal(CrewRole.Panel, output[0].Role);
            Assert.Equal(1.85, output[0].X, 9);
            Assert.Equal(0.0, output[0].Y, 9);
            Assert.Equal(2.0, output[0].Z, 9);
            Assert.Equal(-90.0, output[0].Yaw, 9);
            Assert.Equal(CrewRole.Hose, output[1].Role);
            Assert.Equal(4.0, output[1].X, 9);
            Assert.Equal(4.0, output[1].Z, 9);
        }

        [Fact]
        public void Engine_OnTheLeftKerb_MirrorsThePlaces()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: -1, wall: 10.0, wallX: -0.6, wallZ: 0.8) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            int n = Run(fires, trucks, 0.0, -30.0, 10.0, output);

            Assert.Equal(2, n);
            Assert.Equal(-1.85, output[0].X, 9);
            Assert.Equal(90.0, output[0].Yaw, 9);
            Assert.Equal(-4.0, output[1].X, 9);
            Assert.Equal(4.0, output[1].Z, 9);
        }

        [Fact]
        public void HoseMan_OnlyWhenTheWallIsOnTheKerbSide()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            // Wall 10 m to the right: the right kerb has a hose man, the left one has none.
            var right = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, wall: 10.0, wallX: 1.0, wallZ: 0.0) };
            var left = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: -1, wall: 10.0, wallX: 1.0, wallZ: 0.0) };
            Assert.Equal(2, Run(fires, right, 0.0, -30.0, 10.0, output));
            Assert.Equal(1, Run(fires, left, 0.0, -30.0, 10.0, output));
        }

        [Theory]
        [InlineData(4.5, 2.5)]
        [InlineData(6.0, 4.0)]
        [InlineData(25.0, 4.0)]
        public void HoseMan_StandsTwoMetresShortOfTheWallSide_Between25And4(double lateral, double expectedX)
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, wall: lateral, wallX: 1.0, wallZ: 0.0) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Assert.Equal(2, Run(fires, trucks, 0.0, -30.0, 10.0, output));
            Assert.Equal(expectedX, output[1].X, 9);
            Assert.Equal(4.0, output[1].Z, 9);
        }

        [Theory]
        [InlineData(4.49)]
        [InlineData(25.01)]
        [InlineData(0.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void HoseMan_NoneOutsideTheLateralRangeOrWithoutWall(double wall)
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, wall: wall, wallX: 1.0, wallZ: 0.0) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Assert.Equal(1, Run(fires, trucks, 0.0, -30.0, 10.0, output));
            Assert.Equal(CrewRole.Panel, output[0].Role);
        }

        [Fact]
        public void HoseMan_FacesTheWall()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, wall: 10.0, wallX: 0.6, wallZ: 0.8) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Run(fires, trucks, 0.0, -30.0, 10.0, output);

            Assert.Equal(Math.Atan2(0.6, 0.8) * 180.0 / Math.PI, output[1].Yaw, 9);
        }

        [Fact]
        public void Heading90_TurnsThePlaces()
        {
            var fires = new[] { Burning(1, 0.0, 0.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 90.0, 0, kerb: 1, wall: NoWall) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            int n = Run(fires, trucks, 0.0, -30.0, 10.0, output);

            Assert.Equal(1, n);
            // Local (1.85, 2) with heading 90: x = 2, z = -1.85; yaw 90 - 90 = 0.
            Assert.Equal(2.0, output[0].X, 9);
            Assert.Equal(-1.85, output[0].Z, 9);
            Assert.Equal(0.0, output[0].Yaw, 9);
        }

        // ---- Walk, place, walk back ----

        [Theory]
        [InlineData(1)]
        [InlineData(-1)]
        public void WalkOut_FromTheDoorPointToThePlace_FacingWhereItGoes(int kerb)
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: kerb, onSite: 10.0, leave: 60.0, wall: NoWall) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Assert.Equal(1, Run(fires, trucks, 0.0, -30.0, 10.0, output));
            Assert.Equal(1.0 * kerb, output[0].X, 9);
            Assert.Equal(2.0, output[0].Z, 9);
            Assert.Equal(90.0 * kerb, output[0].Yaw, 9);

            // A quarter of the walk: a quarter of the way, the left leg forward at its peak.
            Run(fires, trucks, 0.0, -30.0, 10.375, output);
            Assert.Equal((1.0 + 0.85 * 0.25) * kerb, output[0].X, 9);
            Assert.Equal(20.0, output[0].Pose.LeftLeg, 9);
            Assert.Equal(-20.0, output[0].Pose.RightLeg, 9);
            Assert.Equal(0.0, output[0].Pose.LeftArm, 9);
            Assert.Equal(0.0, output[0].Pose.RightArm, 9);
        }

        [Fact]
        public void Place_AfterTheWalk_PanelPoseAndFacingTheTruck()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, onSite: 10.0, leave: 60.0, wall: NoWall) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Run(fires, trucks, 0.0, -30.0, 12.0, output);

            Assert.Equal(1.85, output[0].X, 9);
            Assert.Equal(-90.0, output[0].Yaw, 9);
            Assert.Equal(10.0, output[0].Pose.BodyPitch, 9);
            Assert.Equal(60.0, output[0].Pose.RightArm, 9);
        }

        [Fact]
        public void WalkBack_StartsOneAndAHalfSecondsBeforeLeave_EndsAtTheDoorPoint()
        {
            var fires = new[] { Burning(1, 0.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, onSite: 10.0, leave: 60.0, wall: NoWall) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Run(fires, trucks, 0.0, -30.0, 58.5, output);
            Assert.Equal(1.85, output[0].X, 9);

            Run(fires, trucks, 0.0, -30.0, 59.25, output);
            Assert.Equal(1.425, output[0].X, 9);
            Assert.Equal(-90.0, output[0].Yaw, 9);

            Assert.Equal(1, Run(fires, trucks, 0.0, -30.0, 59.999, output));
            Assert.InRange(output[0].X, 1.0, 1.01);

            Assert.Equal(0, Run(fires, trucks, 0.0, -30.0, 60.0, output));
        }

        [Fact]
        public void NoFigures_BeforeTheTruckIsOnSite()
        {
            var fires = new[] { Burning(1, 0.0, 0.0) };
            var trucks = new[] { Ladder(1, 0.0, 0.0, 0.0, 0, onSite: 5.0) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Assert.Equal(0, Run(fires, trucks, 0.0, -30.0, 4.9, output));
            Assert.Equal(1, Run(fires, trucks, 0.0, -30.0, 5.0, output));
        }

        [Fact]
        public void Stay_ShorterThanThreeSeconds_HasNoFigures()
        {
            var fires = new[] { Burning(1, 0.0, 0.0) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            var short_ = new[] { Ladder(1, 0.0, 0.0, 0.0, 0, onSite: 5.0, leave: 7.9) };
            var exact = new[] { Ladder(1, 0.0, 0.0, 0.0, 0, onSite: 5.0, leave: 8.0) };
            Assert.Equal(0, Run(fires, short_, 0.0, -30.0, 6.0, output));
            Assert.Equal(1, Run(fires, exact, 0.0, -30.0, 6.0, output));
        }

        [Fact]
        public void HoseMan_SpraysWhileTheFireBurns_ThenWatches()
        {
            var fires = new[] { new CrewFire(1, 0.0, 0.0, 20.0, 20.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, onSite: 10.0, leave: 60.0, wall: 10.0, wallX: 0.6, wallZ: 0.8) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Run(fires, trucks, 0.0, -30.0, 12.0, output);
            Assert.Equal(12, output[1].Pose.BodyPitch, 9);
            Assert.Equal(25, output[1].Pose.LeftLeg, 9);

            Run(fires, trucks, 0.0, -30.0, 20.5, output);
            Assert.Equal(0.0, output[1].Pose.BodyPitch, 9);
            Assert.Equal(0.0, output[1].Pose.LeftLeg, 9);
            Assert.Equal(CrewScene.PoseOf(CrewPose.Watch, 20.5, 1).HeadYaw, output[1].Pose.HeadYaw, 9);
        }

        [Fact]
        public void HoseMan_FireOutBeforeArrival_WatchesFromArrival()
        {
            var fires = new[] { new CrewFire(1, 0.0, 0.0, 20.0, 5.0) };
            var trucks = new[] { Engine(1, 0.0, 0.0, 0.0, 0, kerb: 1, onSite: 10.0, leave: 60.0, wall: 10.0, wallX: 0.6, wallZ: 0.8) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            Run(fires, trucks, 0.0, -30.0, 12.0, output);
            Assert.Equal(0.0, output[1].Pose.BodyPitch, 9);
            Assert.Equal(0.0, output[1].Pose.LeftLeg, 9);
        }

        [Fact]
        public void Ladder_HasOneBaseManWatching()
        {
            var fires = new[] { Burning(1, 0.0, 0.0) };
            var trucks = new[] { Ladder(1, 0.0, 0.0, 0.0, 0, kerb: 1) };
            var output = new CrewFigure[CrewScene.MaxFigures];

            int n = Run(fires, trucks, 0.0, -30.0, 10.0, output);

            Assert.Equal(1, n);
            Assert.Equal(CrewRole.LadderBase, output[0].Role);
            Assert.Equal(1.85, output[0].X, 9);
            Assert.Equal(0.0, output[0].Z, 9);
            Assert.Equal(-90.0, output[0].Yaw, 9);
            Assert.Equal(CrewScene.PoseOf(CrewPose.Watch, 10.0, 1).HeadYaw, output[0].Pose.HeadYaw, 9);
        }

        // ---- Grid: every wall direction and distance, both kerb sides, the whole time on site ----

        // Runs one truck from OnSiteAt to LeaveAt in steps and checks the rules of the spec. The camera and the fire stay where they are,
        // so a figure can only appear or disappear at its door point. expectedPresent: Panel, Hose, LadderBase.
        private static void AssertRules(CrewTruck truck, double fireOut, bool[] expectedPresent, string label)
        {
            double a = truck.OnSiteAt;
            double b = truck.LeaveAt;
            int k = Math.Sign(truck.KerbSide);
            var fires = new[] { new CrewFire(1, truck.X, 0.0, truck.Z + 20.0, fireOut) };
            var trucks = new[] { truck };
            var output = new CrewFigure[CrewScene.MaxFigures];
            var memory = new CrewMemory();
            double camX = truck.X, camZ = truck.Z - 40.0;

            var prevPresent = new bool[3];
            var prevWorld = new (double X, double Z)[3];
            var prevLocal = new (double X, double Z)[3];
            int frames = (int)Math.Round((b - a) / Step);

            for (int i = 0; i <= frames; i++)
            {
                double t = a + i * Step;
                int n = Run(fires, trucks, camX, camZ, t, output, memory);

                var present = new bool[3];
                var world = new (double X, double Z)[3];
                var local = new (double X, double Z)[3];
                var poses = new PoseAngles[3];
                for (int f = 0; f < n; f++)
                {
                    int role = (int)output[f].Role;
                    Require(!(present[role]), label, t, "a role twice");
                    present[role] = true;
                    world[role] = (output[f].X, output[f].Z);
                    local[role] = Local(truck, output[f]);
                    poses[role] = output[f].Pose;
                    Assert.Equal(0, output[f].Truck);
                    Assert.Equal(truck.Y, output[f].Y, 9);
                    Require(!(double.IsNaN(output[f].X) || double.IsNaN(output[f].Z) || double.IsNaN(output[f].Yaw)), label, t, "NaN");
                    Require(!(double.IsNaN(output[f].Pose.LeftLeg) || double.IsNaN(output[f].Pose.HeadYaw)), label, t, "NaN pose");

                    // No figure on the traffic side.
                    Require(k * local[role].X >= -1e-9, label, t, "figure on the traffic side");
                }

                bool inside = t >= a && t < b;
                for (int role = 0; role < 3; role++)
                {
                    Require(present[role] == (inside && expectedPresent[role]), label, t, "presence of a role");
                }

                // Standing figures: at least 1.85 m out from the middle, and two men of one truck at least 1 m apart.
                bool standing = t >= a + CrewScene.WalkSeconds && t < b - CrewScene.WalkSeconds;
                for (int role = 0; role < 3; role++)
                {
                    if (!present[role] || !standing) continue;
                    Require(Math.Abs(local[role].X) >= 1.85 - 1e-9, label, t, "standing figure too near the truck");
                }
                if (standing && present[0] && present[1])
                {
                    double dx = world[0].X - world[1].X, dz = world[0].Z - world[1].Z;
                    Require(Math.Sqrt(dx * dx + dz * dz) >= 1.0, label, t, "two men of one truck less than 1 m apart");
                }

                for (int role = 0; role < 3; role++)
                {
                    if (present[role] && prevPresent[role])
                    {
                        double dx = world[role].X - prevWorld[role].X, dz = world[role].Z - prevWorld[role].Z;
                        Require(Math.Sqrt(dx * dx + dz * dz) <= 0.35, label, t, "jump of a role");
                    }
                    if (present[role] && !prevPresent[role])
                    {
                        Assert.Equal(a, t, 9);
                        AssertAtDoor(local[role], k, PlaceZ[role], $"{label} t={t}: appears away from the door point");
                    }
                    if (!present[role] && prevPresent[role])
                    {
                        Assert.Equal(b, t, 9);
                        AssertAtDoor(prevLocal[role], k, PlaceZ[role], $"{label} t={t}: disappears away from the door point");
                    }
                }

                for (int role = 0; role < 3; role++)
                {
                    prevPresent[role] = present[role];
                    prevWorld[role] = world[role];
                    prevLocal[role] = local[role];
                }
            }
        }

        // Fails with the label and the time when a rule does not hold. The text is built only on failure.
        private static void Require(bool ok, string label, double t, string what)
        {
            if (!ok) Assert.Fail(label + " t=" + t.ToString("F3") + ": " + what);
        }

        private static void AssertAtDoor((double X, double Z) local, int k, double placeZ, string message)
        {
            double dx = local.X - k * 1.0;
            double dz = local.Z - placeZ;
            // The last frame before the figure is gone is one step (0.05 s) before the door: the fastest walk (the hose man, 3 m in
            // 1.5 s) covers 0.1 m in that step. A little more for rounding.
            Assert.True(Math.Sqrt(dx * dx + dz * dz) <= 0.1 + 1e-6, message);
        }

        [Fact]
        public void Grid_Engine_EveryWallDirectionAndDistance_BothKerbSides()
        {
            double[] distances = { double.NaN, 0.0, 3.0, 4.4, 4.5, 6.0, 12.0, 20.0, 25.0, 25.5, 40.0 };
            int checkedCount = 0;

            foreach (double heading in new[] { 0.0, 37.0 })
            {
                foreach (int kerb in new[] { 1, -1 })
                {
                    for (int i = 0; i < 16; i++)
                    {
                        double angle = i * Math.PI / 8.0;
                        double wx = Math.Sin(angle), wz = Math.Cos(angle);
                        foreach (double distance in distances)
                        {
                            double lateral = distance * wx * kerb;
                            bool hose = !double.IsNaN(distance) && lateral >= 4.5 && lateral <= 25.0;
                            var truck = Engine(1, 100.0, 200.0, heading, 0, kerb, onSite: 10.0, leave: 60.0, wall: distance, wallX: wx, wallZ: wz);
                            string label = $"heading {heading} kerb {kerb} wall {distance} dir {i}";

                            AssertRules(truck, 35.0, new[] { true, hose, false }, label);
                            checkedCount++;
                        }
                    }
                }
            }

            Assert.Equal(2 * 2 * 16 * 11, checkedCount);
        }

        [Fact]
        public void Grid_Ladder_BothKerbSides_SeveralHeadings()
        {
            foreach (double heading in new[] { 0.0, 37.0, 200.0 })
            {
                foreach (int kerb in new[] { 1, -1 })
                {
                    var truck = Ladder(1, 100.0, 200.0, heading, 0, kerb, onSite: 10.0, leave: 60.0);
                    AssertRules(truck, Inf, new[] { false, false, true }, $"ladder heading {heading} kerb {kerb}");
                    AssertRules(truck, 20.0, new[] { false, false, true }, $"ladder fire out heading {heading} kerb {kerb}");
                }
            }
        }

        // ---- Distance, fires, memory ----

        [Fact]
        public void Distance_NoFiguresBeyond150_ButAKeptTruckKeepsThemTo165()
        {
            var fires = new[] { Burning(1, 0.0, 0.0) };
            var trucks = new[] { Ladder(7, 0.0, 0.0, 0.0, 0) };
            var output = new CrewFigure[CrewScene.MaxFigures];
            var memory = new CrewMemory();

            Assert.Equal(0, Run(fires, trucks, 0.0, -155.0, 10.0, output, memory));
            Assert.Equal(1, Run(fires, trucks, 0.0, -149.0, 10.0, output, memory));
            Assert.Equal(1, Run(fires, trucks, 0.0, -160.0, 10.0, output, memory));
            Assert.Equal(0, Run(fires, trucks, 0.0, -166.0, 10.0, output, memory));
            Assert.Equal(0, Run(fires, trucks, 0.0, -160.0, 10.0, output, memory));
        }

        [Fact]
        public void Fires_AChosenFireStaysUntilAnotherIs20PercentNearer()
        {
            // Trucks sit at their fires (ids 10, 11, 12). The camera is at the origin; fire 12 moves in.
            var output = new CrewFigure[CrewScene.MaxFigures];
            var memory = new CrewMemory();
            var trucks = new CrewTruck[3];

            // Frame 1: fires at 100, 110 and 200 m: the two nearest, nearest first.
            var fires = new[] { Burning(10, 0.0, 100.0), Burning(11, 0.0, 110.0), Burning(12, 0.0, 200.0) };
            trucks[0] = Engine(1, 0.0, 100.0, 0.0, 0, wall: NoWall);
            trucks[1] = Engine(2, 0.0, 110.0, 0.0, 1, wall: NoWall);
            trucks[2] = Engine(3, 0.0, 200.0, 0.0, 2, wall: NoWall);
            Assert.Equal(2, Run(fires, trucks, 0.0, 0.0, 10.0, output, memory));
            Assert.Equal(0, output[0].Truck);
            Assert.Equal(1, output[1].Truck);

            // Frame 2: the new fire at 90 m is 18 % nearer than 110: it does not replace it.
            fires[2] = Burning(12, 0.0, 90.0);
            trucks[2] = Engine(3, 0.0, 90.0, 0.0, 2, wall: NoWall);
            Assert.Equal(2, Run(fires, trucks, 0.0, 0.0, 10.0, output, memory));
            Assert.Equal(0, output[0].Truck);
            Assert.Equal(1, output[1].Truck);

            // Frame 3: at 85 m it is 22 % nearer than 110: the fire at 110 is replaced; nearest first (85, then 100).
            fires[2] = Burning(12, 0.0, 85.0);
            trucks[2] = Engine(3, 0.0, 85.0, 0.0, 2, wall: NoWall);
            Assert.Equal(2, Run(fires, trucks, 0.0, 0.0, 10.0, output, memory));
            Assert.Equal(2, output[0].Truck);
            Assert.Equal(0, output[1].Truck);
        }

        [Fact]
        public void Memory_Clear_ForgetsTheKeptTruck()
        {
            var fires = new[] { Burning(1, 0.0, 0.0) };
            var trucks = new[] { Ladder(7, 0.0, 0.0, 0.0, 0) };
            var output = new CrewFigure[CrewScene.MaxFigures];
            var memory = new CrewMemory();

            Assert.Equal(1, Run(fires, trucks, 0.0, -149.0, 10.0, output, memory));
            memory.Clear();
            Assert.Equal(0, Run(fires, trucks, 0.0, -160.0, 10.0, output, memory));
        }

        [Fact]
        public void AtMostEightFigures_NearestFireFirst()
        {
            var fires = new[] { Burning(1, 10.0, 0.0), Burning(2, 20.0, 0.0) };
            var trucks = new[]
            {
                Engine(1, 10.0, 0.0, 0.0, 0, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Engine(2, 10.0, 0.0, 0.0, 0, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Engine(3, 10.0, 0.0, 0.0, 0, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Engine(4, 20.0, 0.0, 0.0, 1, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Engine(5, 20.0, 0.0, 0.0, 1, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Engine(6, 20.0, 0.0, 0.0, 1, wall: 10.0, wallX: 0.6, wallZ: 0.8),
            };
            var output = new CrewFigure[16];

            int n = Run(fires, trucks, 0.0, 0.0, 10.0, output);

            Assert.Equal(CrewScene.MaxFigures, n);
            int[] expected = { 0, 0, 1, 1, 2, 2, 3, 3 };
            for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], output[i].Truck);
        }

        [Fact]
        public void OnlyTheTwoNearestFires_NearestFirst()
        {
            var fires = new[] { Burning(1, 10.0, 0.0), Burning(2, 50.0, 0.0), Burning(3, 30.0, 0.0) };
            var trucks = new[]
            {
                Ladder(1, 10.0, 0.0, 0.0, 0),
                Ladder(2, 50.0, 0.0, 0.0, 1),
                Ladder(3, 30.0, 0.0, 0.0, 2),
            };
            var output = new CrewFigure[CrewScene.MaxFigures];

            int n = Run(fires, trucks, 0.0, 0.0, 10.0, output);

            Assert.Equal(2, n);
            Assert.Equal(0, output[0].Truck);
            Assert.Equal(2, output[1].Truck);
        }

        [Fact]
        public void OutputBufferShorterThanEight_IsRespected()
        {
            var fires = new[] { Burning(1, 10.0, 0.0) };
            var trucks = new[]
            {
                Engine(1, 10.0, 0.0, 0.0, 0, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Engine(2, 10.0, 0.0, 0.0, 0, wall: 10.0, wallX: 0.6, wallZ: 0.8),
            };
            var output = new CrewFigure[3];

            Assert.Equal(3, Run(fires, trucks, 0.0, 0.0, 10.0, output));
        }

        [Fact]
        public void Figures_AllocatesNothingInAFrame()
        {
            var fires = new[] { Burning(10, 0.0, 100.0), Burning(11, 0.0, 110.0), Burning(12, 0.0, 120.0) };
            var trucks = new[]
            {
                Engine(1, 0.0, 100.0, 0.0, 0, wall: 10.0, wallX: 0.6, wallZ: 0.8),
                Ladder(2, 0.0, 110.0, 0.0, 1, onSite: 2.0, leave: 50.0),
                Engine(3, 0.0, 120.0, 0.0, 2, wall: 10.0, wallX: -0.6, wallZ: 0.8, kerb: -1),
            };
            var output = new CrewFigure[CrewScene.MaxFigures];
            var memory = new CrewMemory();

            for (int i = 0; i < 100; i++) Run(fires, trucks, 0.0, 0.0, 10.0 + i * Step, output, memory);

            long before = GC.GetAllocatedBytesForCurrentThread();
            int total = 0;
            for (int i = 0; i < 2000; i++) total += Run(fires, trucks, 0.0, 0.0, 10.0 + i * Step, output, memory);
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.True(total > 0);
            Assert.Equal(0L, after - before);
        }

        [Fact]
        public void EmptyInput_GivesNoFigures()
        {
            var output = new CrewFigure[CrewScene.MaxFigures];
            Assert.Equal(0, CrewScene.Figures(new CrewFire[0], 0, new CrewTruck[0], 0, 0.0, 0.0, 0.0, output, new CrewMemory()));
        }

        [Fact]
        public void A_figure_never_turns_at_once()
        {
            foreach (int kerb in new[] { -1, 1 })
            {
                var memory = new CrewMemory();
                var output = new CrewFigure[CrewScene.MaxFigures];
                var fires = new[] { new CrewFire(20 * kerb, 0, 0, double.PositiveInfinity, 5) };
                var trucks = new[] { new CrewTruck(3, 0, 0, 0, 0, false, 0, kerb, 10.0, 30.0, 15.0, kerb, 0.0, 77) };
                var last = new System.Collections.Generic.Dictionary<CrewRole, double>();
                int seen = 0;
                for (int step = 0; step <= 400; step++)
                {
                    int count = CrewScene.Figures(fires, 1, trucks, 1, 0, 0, 10.0 + step * 0.05, output, memory);
                    for (int i = 0; i < count; i++, seen++)
                    {
                        CrewFigure f = output[i];
                        if (last.TryGetValue(f.Role, out double before))
                        {
                            Assert.True(Math.Abs(Math.IEEERemainder(f.Yaw - before, 360.0)) <= 18.0 + 1e-6, $"{f.Role} turned from {before} to {f.Yaw}");
                        }
                        last[f.Role] = f.Yaw;
                    }
                }
                Assert.True(seen > 0);
            }
        }
    }
}
