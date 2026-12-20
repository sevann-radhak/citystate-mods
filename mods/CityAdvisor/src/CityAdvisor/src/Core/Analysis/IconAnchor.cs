using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Where the floating icon sits, as a distance from the nearest corner of the screen area, in UI units.
    /// A distance in UI units stays the same when the resolution or the aspect ratio changes; a fraction of the
    /// area (the format before 1.4.0) moves the icon. Pure: the UI passes the area size and gets the centre point.
    /// </summary>
    public readonly struct IconAnchor
    {
        /// <summary>Height of the default place, as a share of the area: the place since 1.0 (right edge, a little under the middle).</summary>
        public const float DefaultHeightShare = 0.45f;

        /// <summary>The default place for this area: touching the right edge, at <see cref="DefaultHeightShare"/> of the height.</summary>
        public static IconAnchor Default(float height)
        {
            return new IconAnchor(right: true, top: false, dx: -1f, dy: height * DefaultHeightShare);
        }

        public IconAnchor(bool right, bool top, float dx, float dy)
        {
            Right = right;
            Top = top;
            Dx = dx;
            Dy = dy;
        }

        /// <summary>True: measured from the right edge; false: from the left edge.</summary>
        public bool Right { get; }

        /// <summary>True: measured from the top edge; false: from the bottom edge.</summary>
        public bool Top { get; }

        /// <summary>Distance of the icon centre from the chosen side edge. Negative: touch the edge (half size + margin).</summary>
        public float Dx { get; }

        /// <summary>Distance of the icon centre from the chosen top or bottom edge.</summary>
        public float Dy { get; }

        /// <summary>The icon centre in the area (origin bottom-left), kept inside it.</summary>
        public (float X, float Y) Place(float width, float height, float size, float margin)
        {
            float half = size / 2f;
            float dx = Dx < 0f ? half + margin : Dx;
            float x = Right ? width - dx : dx;
            float y = Top ? height - Dy : Dy;
            return (Clamp(x, half, width - half), Clamp(y, half, height - half));
        }

        /// <summary>The anchor of a point: the nearest corner and the distances to it.</summary>
        public static IconAnchor From(float x, float y, float width, float height)
        {
            bool right = x > width / 2f;
            bool top = y > height / 2f;
            return new IconAnchor(right, top, right ? width - x : x, top ? height - y : y);
        }

        /// <summary>A position saved before 1.4.0 (fractions 0..1 of the area), as an anchor for the current area.</summary>
        public static IconAnchor FromFractions(float fx, float fy, float width, float height)
        {
            return From(Clamp(fx, 0f, 1f) * width, Clamp(fy, 0f, 1f) * height, width, height);
        }

        private static float Clamp(float v, float min, float max)
        {
            return max < min ? min : Math.Max(min, Math.Min(max, v));
        }
    }
}
