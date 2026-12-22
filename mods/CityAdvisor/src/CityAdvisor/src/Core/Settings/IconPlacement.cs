using System;

namespace CityAdvisor.src.Core.Settings
{
    /// <summary>
    /// Where the icon lives. Saved in the settings. Since 1.4.0 the place is a distance in UI units from the nearest
    /// corner (anchored), so it does not move when the resolution changes. X and Y (fractions 0..1
    /// of the area) are the format before 1.4.0: read once, converted, then no longer used.
    /// </summary>
    [Serializable]
    public sealed class IconPlacement
    {
        public bool dock = true;     // Dock into the game's bottom-right bar when it can
        public bool hasPosition;     // False: use the default position until the player moves the icon
        public float x = 1f;         // Before 1.4.0: fraction of the area width
        public float y = 0.45f;      // Before 1.4.0: fraction of the area height
        public bool anchored;        // True: the place is right/top/dx/dy below
        public bool right = true;
        public bool top;
        public float dx = -1f;
        public float dy;
    }
}
