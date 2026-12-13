using System;

namespace ServiceFinder.src.Core.Domain
{
    /// <summary>Converts game floats to whole numbers for text arguments.</summary>
    public static class Rounding
    {
        /// <summary>Rounds half away from zero, so 2.5 becomes 3 (as the game's own rounding does).</summary>
        public static int Whole(float value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
