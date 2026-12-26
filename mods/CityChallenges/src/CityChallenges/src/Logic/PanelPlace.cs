namespace CityChallenges.Logic
{
    /// <summary>A place on the screen: the top left corner of the follow panel, in screen units, from the top left of the screen.</summary>
    public struct PanelSpot
    {
        public PanelSpot(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; private set; }

        public float Y { get; private set; }
    }

    /// <summary>
    /// Where the follow panel stands. Pure rules, no game types.
    /// The panel's top left corner is the place. The place is kept inside the screen, so a panel that the player
    /// dragged, or one that a smaller screen cannot hold, is still on the screen.
    /// </summary>
    public static class PanelPlace
    {
        /// <summary>Space between the panel and the left edge of the screen, in screen units: it clears the game's side menu of map overlays.</summary>
        public const float LeftMargin = 132f;

        /// <summary>The left margin on a small screen (large UI scale), where the margin above would put the panel under a window on the right.</summary>
        public const float SmallScreenMargin = 16f;

        /// <summary>The space that a large window on the right side can take, in screen units.</summary>
        public const float RightWindowSpace = 1460f;

        /// <summary>The default top edge: this share of the screen height, counted from the top.</summary>
        public const float DefaultTopShare = 0.7f;

        /// <summary>
        /// Space kept free under the default place, in screen units: the game's bottom bar with its gauges and the mods
        /// bar draw over anything there. A place that the player chose can use it.
        /// </summary>
        public const float BottomReserve = 360f;

        /// <summary>A saved place below zero means "not placed yet": the default place is used.</summary>
        public const float NotPlaced = -1f;

        /// <summary>True when the saved values are a place the player (or the code) has set.</summary>
        public static bool IsPlaced(float savedX, float savedY)
        {
            return savedX >= 0f && savedY >= 0f;
        }

        /// <summary>
        /// The place to show: the saved place when there is one, otherwise the left side at the default height.
        /// Either way the result is inside the screen.
        /// </summary>
        public static PanelSpot Resolve(float savedX, float savedY, float width, float height, float screenWidth, float screenHeight)
        {
            if (IsPlaced(savedX, savedY))
            {
                return Clamp(savedX, savedY, width, height, screenWidth, screenHeight);
            }
            float x = screenWidth - RightWindowSpace >= LeftMargin + width ? LeftMargin : SmallScreenMargin;
            float y = screenHeight * DefaultTopShare;
            return Clamp(x, y, width, height, screenWidth, screenHeight - BottomReserve);
        }

        /// <summary>
        /// Moves a place so that the whole panel is inside the screen. A panel bigger than the screen starts at 0.
        /// </summary>
        public static PanelSpot Clamp(float x, float y, float width, float height, float screenWidth, float screenHeight)
        {
            return new PanelSpot(ClampInside(x, width, screenWidth), ClampInside(y, height, screenHeight));
        }

        private static float ClampInside(float start, float size, float screenSize)
        {
            float largest = screenSize - size;
            if (largest <= 0f) return 0f;
            if (float.IsNaN(start) || start < 0f) return 0f;
            if (start > largest) return largest;
            return start;
        }
    }
}
