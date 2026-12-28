namespace CityChallenges.Core
{
    /// <summary>
    /// The lot of a real landmark: the place of the building the player chose, and the limits the lot had before
    /// (the game does not change them while the landmark stands). Saved in city-rewards.json as "lot".
    /// </summary>
    public sealed class LandmarkLot
    {
        /// <summary>The index of the lot in the game. 0 or more.</summary>
        public int Index { get; set; }

        /// <summary>The place of the lot in the world, in metres.</summary>
        public float X { get; set; }

        /// <summary>The place of the lot in the world, in metres.</summary>
        public float Z { get; set; }

        /// <summary>The kind of building of the lot (text), such as "industry" or "shops".</summary>
        public string Kind { get; set; }

        /// <summary>The lowest floors the lot had. 0 to 255.</summary>
        public int MinFloors { get; set; }

        /// <summary>The highest floors the lot had. 0 to 255, not below <see cref="MinFloors"/>.</summary>
        public int MaxFloors { get; set; }

        /// <summary>The low class switch of the lot, as the game had it.</summary>
        public bool Low { get; set; }

        /// <summary>The high class switch of the lot, as the game had it.</summary>
        public bool High { get; set; }

        /// <summary>True when the closed notice was shown for this lot.</summary>
        public bool Closed { get; set; }
    }
}
