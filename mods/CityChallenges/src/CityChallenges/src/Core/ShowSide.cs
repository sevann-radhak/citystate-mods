using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>A point in world metres (or a camera place), as three floats. No Unity types.</summary>
    public struct ShowPoint
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public ShowPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>
    /// The side of a monument that "Show" looks from: the front first, then the other sides. The front is the -Z side of the model,
    /// where its doors and lamps are; the camera is on that side when its rotation equals the yaw of the model. No Unity types.
    /// </summary>
    public static class ShowSide
    {
        /// <summary>The offsets from the model's yaw, in degrees: the front first, then 30 and -30, and so on up to the back.</summary>
        private static readonly float[] Offsets = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };

        /// <summary>The share of the width for the two sideways points of a line of sight.</summary>
        public const float SideShare = 0.35f;

        /// <summary>The height of the sideways points, as a share of the model's height.</summary>
        public const float SideHeight = 0.35f;

        /// <summary>The heights of the two middle points, as shares of the model's height.</summary>
        public const float LowMiddle = 0.10f;
        public const float HighMiddle = 0.80f;

        /// <summary>The margin around the model's box, in metres: a building this close is still the model's own.</summary>
        public const double OwnMargin = 1.5;

        /// <summary>The 12 camera rotations to try, in degrees, each from 0 up to below 360.</summary>
        public static float[] Turns(float modelYaw)
        {
            var turns = new float[Offsets.Length];
            for (int i = 0; i < Offsets.Length; i++)
            {
                turns[i] = Wrap(modelYaw + Offsets[i]);
            }
            return turns;
        }

        /// <summary>
        /// Five points of the model, seen from the rotation <paramref name="turnDegrees"/>: two sideways points at 0.35 of the width
        /// and 0.35 of the height, the middle at 0.10 and at 0.80 of the height. "Sideways" is the right hand of the camera,
        /// (cos r, 0, -sin r).
        /// </summary>
        public static ShowPoint[] Targets(float groundX, float groundY, float groundZ, float modelHeight, float width, float turnDegrees)
        {
            double radians = turnDegrees * Math.PI / 180.0;
            float sideX = (float)Math.Cos(radians), sideZ = (float)-Math.Sin(radians);
            float halfSide = width * SideShare;
            return new[]
            {
                new ShowPoint(groundX, groundY + modelHeight * SideHeight, groundZ),
                new ShowPoint(groundX - sideX * halfSide, groundY + modelHeight * SideHeight, groundZ - sideZ * halfSide),
                new ShowPoint(groundX + sideX * halfSide, groundY + modelHeight * SideHeight, groundZ + sideZ * halfSide),
                new ShowPoint(groundX, groundY + modelHeight * LowMiddle, groundZ),
                new ShowPoint(groundX, groundY + modelHeight * HighMiddle, groundZ),
            };
        }

        /// <summary>
        /// The camera place for a look-at point and a rotation: behind the view direction, at the tilt and the distance.
        /// Rotation 0 gives the camera on the -Z side, rotation 90 on the -X side.
        /// </summary>
        public static ShowPoint CameraAt(ShowPoint lookAt, float turnDegrees, float tiltDegrees, float distance)
        {
            double radians = turnDegrees * Math.PI / 180.0;
            double tilt = tiltDegrees * Math.PI / 180.0;
            float horizontal = (float)(Math.Cos(tilt) * distance);
            float up = (float)(Math.Sin(tilt) * distance);
            return new ShowPoint(
                lookAt.X - (float)Math.Sin(radians) * horizontal,
                lookAt.Y + up,
                lookAt.Z - (float)Math.Cos(radians) * horizontal);
        }

        /// <summary>
        /// True when a point, given relative to the model's place (dx, dz), lies inside the model's box turned by its yaw,
        /// with the margin on each side. The box is the local one: minX..maxX along local X, minZ..maxZ along local Z.
        /// </summary>
        public static bool IsOwn(double dx, double dz, double yawDegrees, double minX, double maxX, double minZ, double maxZ, double margin)
        {
            double radians = yawDegrees * Math.PI / 180.0;
            double cos = Math.Cos(radians), sin = Math.Sin(radians);
            double localX = dx * cos - dz * sin;
            double localZ = dx * sin + dz * cos;
            return localX >= minX - margin && localX <= maxX + margin && localZ >= minZ - margin && localZ <= maxZ + margin;
        }

        /// <summary>
        /// The index of the first direction with all 5 lines clear. If none, the first one with the most clear lines.
        /// Every count 0 gives 0. An empty list gives 0.
        /// </summary>
        public static int Best(IReadOnlyList<int> clear)
        {
            if (clear == null || clear.Count == 0) return 0;
            int best = 0;
            for (int i = 0; i < clear.Count; i++)
            {
                if (clear[i] >= 5) return i;
                if (clear[i] > clear[best]) best = i;
            }
            return best;
        }

        /// <summary>An angle in degrees, from 0 up to below 360.</summary>
        private static float Wrap(float degrees)
        {
            float wrapped = degrees % 360f;
            if (wrapped < 0f) wrapped += 360f;
            return wrapped >= 360f ? 0f : wrapped;
        }
    }
}
