using System;

namespace CityChallenges.Core
{
    /// <summary>
    /// The camera distance of the Show button: the top of the monument must be inside the picture.
    /// The game always moves the look-at point to a small height over the ground (Metropolis_Camera.UpdateLookAtHeight),
    /// so the foot is in the middle of the picture and the whole height needs the upper half.
    /// </summary>
    public static class ShowView
    {
        /// <summary>The camera tilt that the Show button passes to the game (degrees, looking down).</summary>
        public const float TiltDegrees = 20f;

        /// <summary>The vertical field of view when the camera gives no usable value (degrees). Measured in the game: 24.</summary>
        public const float FallbackFieldOfView = 24f;

        public const float MinFieldOfView = 10f;
        public const float MaxFieldOfView = 100f;

        /// <summary>The space kept free at the top, as a share of the picture angle: the frame of the game and some sky.</summary>
        public const float TopMargin = 0.06f;

        /// <summary>The distance for a low monument: 2.5 times the larger size, between 45 and 260.</summary>
        public static float SizeDistance(float height, float width)
        {
            return Math.Min(260f, Math.Max(45f, 2.5f * Math.Max(height, width)));
        }

        /// <summary>
        /// The vertical field of view from the projection matrix (element 1,1). The camera has a physical lens, so its
        /// own value can differ from the picture; the matrix is what is drawn.
        /// </summary>
        public static float FieldOfView(float m11)
        {
            double degrees = 2.0 * Math.Atan(1.0 / Math.Abs(m11)) * 180.0 / Math.PI;
            return degrees >= MinFieldOfView && degrees <= MaxFieldOfView ? (float)degrees : FallbackFieldOfView;
        }

        /// <summary>The angle, in degrees, of a point at height h over the look-at point, seen from distance d.</summary>
        public static float AngleOf(float h, float distance, float tiltDegrees)
        {
            double tilt = Radians(tiltDegrees);
            return (float)(Math.Atan2(h * Math.Cos(tilt), distance - h * Math.Sin(tilt)) * 180.0 / Math.PI);
        }

        /// <summary>The distance of the Show button. <paramref name="lookHeight"/>: the look-at point over the ground.</summary>
        public static float Distance(float height, float width, float lookHeight, float fieldOfView, float tiltDegrees)
        {
            double tilt = Radians(tiltDegrees);
            double top = Math.Max(0f, height - lookHeight);
            double limit = Radians(fieldOfView * (0.5f - TopMargin));
            double fit = top * Math.Sin(tilt) + top * Math.Cos(tilt) / Math.Tan(limit);
            return Math.Max(SizeDistance(height, width), (float)fit);
        }

        private static double Radians(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }
    }
}
