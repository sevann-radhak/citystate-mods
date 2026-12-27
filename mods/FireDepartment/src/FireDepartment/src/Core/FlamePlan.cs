using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>One place of a fire where smoke or a flame comes out.</summary>
    public readonly struct FlamePlace
    {
        public FlamePlace(bool onRoof, double heightShare, bool flames, double flameSize, int side)
        {
            OnRoof = onRoof;
            HeightShare = heightShare;
            Flames = flames;
            FlameSize = flameSize;
            Side = side;
        }

        /// <summary>True for a place on the roof.</summary>
        public bool OnRoof { get; }

        /// <summary>Height of the place on the building: 0 at the ground, 1 at the top. A place on the roof is 1.</summary>
        public double HeightShare { get; }

        /// <summary>True for a flame, false for smoke.</summary>
        public bool Flames { get; }

        /// <summary>Flame size (start size of the particles). 0 for smoke.</summary>
        public double FlameSize { get; }

        /// <summary>Side group: 0 is the first side of the fire. The game chooses the wall for each side.</summary>
        public int Side { get; }
    }

    /// <summary>
    /// Where the smoke and the flames of one fire come out, in the order they open as the fire grows: the fire floor first, then one
    /// floor up, the roof last. Only the places and the flame sizes are planned here; the game draws them. Nothing here knows the game.
    /// </summary>
    public static class FlamePlan
    {
        /// <summary>Height of one floor in metres.</summary>
        public const double FloorMetres = 3.0;

        /// <summary>Flame size of the fire floor in a moderate fire.</summary>
        public const double ModerateFireFloorSize = 1.5;

        /// <summary>Flame size of the floor above in a moderate fire, and of every window in a large or extreme fire.</summary>
        public const double WindowSize = 3.2;

        /// <summary>Flame size on the roof in a large or extreme fire.</summary>
        public const double RoofSize = 5.0;

        // Same count as today's FireEffects: a small fire has 4 places, the others 9 to 24, more for large and extreme fires.
        private const int SmallPlaces = 4;
        private const int MinPlaces = 9;
        private const int MaxPlaces = 24;
        private const int BasePlaces = 6;
        private const double LargeFactor = 1.25;
        private const double ExtremeFactor = 1.5;

        // The fire floor is in the lower 3/4 of the building.
        private const double LowerShare = 0.75;

        // Share of the places on the roof: none for small and moderate fires.
        private const double LargeRoofShare = 0.25;
        private const double ExtremeRoofShare = 0.5;

        // Every third place (by its index in the plan) is smoke, the others are flames.
        private const int SmokeEvery = 3;

        /// <summary>Number of places of a fire: the same as today's count in FireEffects.</summary>
        /// <param name="roofTiles">Roof tiles of the building (at least 0).</param>
        public static int PlaceCount(FireLevel level, int roofTiles)
        {
            if (roofTiles < 0) throw new ArgumentOutOfRangeException(nameof(roofTiles), "The roof tiles cannot be negative.");
            if (level == FireLevel.Small) return SmallPlaces;

            int count = Math.Clamp(BasePlaces + roofTiles, MinPlaces, MaxPlaces);
            if (level == FireLevel.Large) count = (int)Math.Round(count * LargeFactor);
            else if (level == FireLevel.Extreme) count = (int)Math.Round(count * ExtremeFactor);
            return count;
        }

        /// <summary>Number of floors of a building: at least 1.</summary>
        /// <param name="height">Height of the building above the ground in metres.</param>
        public static int Floors(double height)
        {
            if (!(height > 0.0)) return 1;
            return Math.Max(1, (int)Math.Floor(height / FloorMetres));
        }

        /// <summary>The floor where the fire starts: from the lot index, in the lower 3/4 of the building. The same after a load.</summary>
        public static int FireFloor(int floors, int lotIndex)
        {
            int choices = Math.Max(1, (int)Math.Floor(floors * LowerShare));
            return (int)((uint)lotIndex % (uint)choices);
        }

        /// <summary>
        /// The places of a fire, in the order they open. A small fire: all smoke at one window of the fire floor, no roof. A moderate
        /// fire: windows of the fire floor and the floor above, no roof. A large or extreme fire: windows from the fire floor up, then
        /// the roof.
        /// </summary>
        /// <param name="level">Size of the fire.</param>
        /// <param name="roofTiles">Roof tiles of the building (at least 0).</param>
        /// <param name="height">Height of the building above the ground in metres.</param>
        /// <param name="lotIndex">Index of the lot: decides the fire floor.</param>
        public static IReadOnlyList<FlamePlace> Plan(FireLevel level, int roofTiles, double height, int lotIndex)
        {
            int count = PlaceCount(level, roofTiles);
            int floors = Floors(height);
            int fireFloor = FireFloor(floors, lotIndex);
            var places = new List<FlamePlace>(count);

            if (level == FireLevel.Small)
            {
                double share = (fireFloor + 0.5) / floors;
                for (int i = 0; i < count; i++) places.Add(new FlamePlace(false, share, false, 0.0, 0));
                return places;
            }

            int roof = level == FireLevel.Large ? (int)Math.Floor(count * LargeRoofShare)
                : level == FireLevel.Extreme ? (int)Math.Floor(count * ExtremeRoofShare)
                : 0;
            int windows = count - roof;
            int usedFloors = level == FireLevel.Moderate ? Math.Min(2, floors - fireFloor) : floors - fireFloor;

            for (int k = 0; k < windows; k++)
            {
                int offset = (int)((long)k * usedFloors / windows);
                double share = (fireFloor + offset + 0.5) / floors;
                bool flames = k % SmokeEvery != 0;
                double size = !flames ? 0.0
                    : level == FireLevel.Moderate && offset == 0 ? ModerateFireFloorSize
                    : WindowSize;
                places.Add(new FlamePlace(false, share, flames, size, k % 2));
            }

            for (int r = 0; r < roof; r++)
            {
                int k = windows + r;
                bool flames = k % SmokeEvery != 0;
                places.Add(new FlamePlace(true, 1.0, flames, flames ? RoofSize : 0.0, 0));
            }
            return places;
        }
    }
}
