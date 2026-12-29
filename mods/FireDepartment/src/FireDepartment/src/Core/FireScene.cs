using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>The kind of fire picture. Classic is the look of 1.7, drawn by <see cref="FlamePlan"/>.</summary>
    public enum FireCharacter { Classic = 0, Smoulder = 1, Window = 2, Roof = 3, Wall = 4, Industrial = 5 }

    /// <summary>The look of one place of a scene. Each look gets its own particle row in part B.</summary>
    public enum PlaceLook { Smoke, SmoulderSmoke, IndustrialSmoke, SmallFlame, WindowFlame, RoofFlame, WallFlame, LowFlame, Sparks }

    /// <summary>What a scene knows about a building and its fire. Nothing here says who started the fire.</summary>
    public readonly struct SceneFacts
    {
        public SceneFacts(BuildingKind kind, bool heavyIndustry, FireLevel level, int roofTiles, double height, int lotIndex, int builtMonth, double limit)
        {
            if (roofTiles < 0) throw new ArgumentOutOfRangeException(nameof(roofTiles), "The roof tiles cannot be negative.");
            Kind = kind;
            HeavyIndustry = heavyIndustry && kind == BuildingKind.Factory;
            Level = level;
            RoofTiles = roofTiles;
            Height = height;
            LotIndex = lotIndex;
            BuiltMonth = builtMonth;
            Limit = limit;
        }

        /// <summary>Kind of building.</summary>
        public BuildingKind Kind { get; }

        /// <summary>Heavy industry. Only true for a factory.</summary>
        public bool HeavyIndustry { get; }

        /// <summary>Size of the fire.</summary>
        public FireLevel Level { get; }

        /// <summary>Roof tiles of the building (at least 0).</summary>
        public int RoofTiles { get; }

        /// <summary>Height of the building in metres.</summary>
        public double Height { get; }

        /// <summary>Index of the lot.</summary>
        public int LotIndex { get; }

        /// <summary>Month the building was made, as a number.</summary>
        public int BuiltMonth { get; }

        /// <summary>Time limit of the fire in seconds.</summary>
        public double Limit { get; }

        /// <summary>Number of floors of the building: at least 1.</summary>
        public int Floors => FlamePlan.Floors(Height);

        /// <summary>Seed of the scene: the same for the same facts.</summary>
        public uint Seed => SceneSeed.Of(LotIndex, BuiltMonth, Limit);
    }

    /// <summary>One place where smoke or a flame comes out of a building.</summary>
    public readonly struct ScenePlace
    {
        public ScenePlace(PlaceLook look, bool onRoof, double heightShare, int side)
        {
            Look = look;
            OnRoof = onRoof;
            HeightShare = heightShare;
            Side = side;
        }

        /// <summary>The look of the place.</summary>
        public PlaceLook Look { get; }

        /// <summary>True for a place on the roof.</summary>
        public bool OnRoof { get; }

        /// <summary>Height on the building: 0 at the ground, 1 at the top. A place on the roof is 1.</summary>
        public double HeightShare { get; }

        /// <summary>Side group: 0 or 1.</summary>
        public int Side { get; }

        /// <summary>True for a smoke look.</summary>
        public bool IsSmoke => Look == PlaceLook.Smoke || Look == PlaceLook.SmoulderSmoke || Look == PlaceLook.IndustrialSmoke;

        /// <summary>True for a flame look (including sparks).</summary>
        public bool IsFlame => !IsSmoke;
    }

    /// <summary>
    /// The picture of one fire: its character, its places in the order they open, and how many of them are open at a given
    /// intensity. Nothing here knows the game; the game draws the places.
    /// </summary>
    public sealed class FireScene
    {
        // Share of the places that are smoke, by character.
        private const double SmoulderSmokeShare = 15.0 / 24.0;
        private const double WindowSmokeShare = 1.0 / 3.0;
        private const double RoofSmokeShare = 1.0 / 3.0;
        private const double WallSmokeShare = 8.0 / 30.0;
        private const double IndustrialSmokeShare = 7.0 / 30.0;

        // Window moderate: at most this many floors are used.
        private const int ModerateWindowFloors = 3;

        // Intensity of a new fire: below this value the share of open places is the intensity itself.
        private const double OpenStart = 0.25;
        private const double SmoulderFlameStart = 0.6;

        private const double Epsilon = 1e-9;

        private readonly ScenePlace[] _places;
        private readonly int[] _smokeBefore;
        private readonly int[] _flamesBefore;

        private FireScene(FireCharacter character, ScenePlace[] places, double speed, int roofCorner, int sizeStep)
        {
            Character = character;
            _places = places;
            Speed = speed;
            RoofCorner = roofCorner;
            SizeStep = sizeStep;

            _smokeBefore = new int[places.Length + 1];
            _flamesBefore = new int[places.Length + 1];
            for (int i = 0; i < places.Length; i++)
            {
                _smokeBefore[i + 1] = _smokeBefore[i] + (places[i].IsSmoke ? 1 : 0);
                _flamesBefore[i + 1] = _flamesBefore[i] + (places[i].IsFlame ? 1 : 0);
            }
            SmokePlaces = _smokeBefore[places.Length];
            FlamePlaces = _flamesBefore[places.Length];
        }

        /// <summary>The character of the fire.</summary>
        public FireCharacter Character { get; }

        /// <summary>The places in the order they open. Empty for the Classic character.</summary>
        public IReadOnlyList<ScenePlace> Places => _places;

        /// <summary>Number of smoke places.</summary>
        public int SmokePlaces { get; }

        /// <summary>Number of flame places.</summary>
        public int FlamePlaces { get; }

        /// <summary>Size step of the flames: -1, 0 or 1. Drawn for the wall flames only (part B).</summary>
        public int SizeStep { get; }

        /// <summary>Speed of the picture growing: 0.85 to 1.15.</summary>
        public double Speed { get; }

        /// <summary>Roof corner the first roof place takes: 0 to 3.</summary>
        public int RoofCorner { get; }

        /// <summary>
        /// Choose the character from a roll in [0, 1). Small fires are Classic. Otherwise the weights of the table of the spec are used.
        /// </summary>
        /// <param name="facts">Facts of the building and the fire.</param>
        /// <param name="roll">Roll in [0, 1).</param>
        public static FireCharacter Choose(SceneFacts facts, double roll)
        {
            if (!(roll >= 0.0 && roll < 1.0)) throw new ArgumentOutOfRangeException(nameof(roll), "The roll must be in [0, 1).");
            if (facts.Level == FireLevel.Small) return FireCharacter.Classic;

            int smoulder = 0, window = 0, roof = 0, wall = 0, industrial = 0;
            if (facts.Kind == BuildingKind.Factory)
            {
                switch (facts.Level)
                {
                    case FireLevel.Moderate: roof = 30; industrial = 70; break;
                    case FireLevel.Large: wall = 40; industrial = 60; break;
                    default: wall = 50; industrial = 50; break;
                }
            }
            else
            {
                switch (facts.Level)
                {
                    case FireLevel.Moderate: smoulder = 35; window = 45; roof = 20; break;
                    case FireLevel.Large: window = 35; roof = 25; wall = 40; break;
                    default: window = 20; wall = 80; break;
                }
            }
            if (facts.Floors < 2) window = 0;
            if (facts.Floors > 4) roof = 0;

            int sum = smoulder + window + roof + wall + industrial;
            if (sum == 0) return FireCharacter.Classic;

            double x = roll * sum;
            double running = 0.0;
            running += smoulder; if (x < running) return FireCharacter.Smoulder;
            running += window; if (x < running) return FireCharacter.Window;
            running += roof; if (x < running) return FireCharacter.Roof;
            running += wall; if (x < running) return FireCharacter.Wall;
            return FireCharacter.Industrial;
        }

        /// <summary>The scene of a fire: character, places, speed and corner, all from the seed of the facts.</summary>
        public static FireScene Of(SceneFacts facts)
        {
            uint seed = facts.Seed;
            FireCharacter character = Choose(facts, new SceneDice(seed, SceneSeed.CharacterStream).Next());
            if (character == FireCharacter.Classic)
            {
                return new FireScene(character, Array.Empty<ScenePlace>(), 1.0, 0, 0);
            }

            var dice = new SceneDice(seed, SceneSeed.PlacesStream);
            double a = dice.Next();
            double b = dice.Next();
            double c = dice.Next();
            double d = dice.Next();
            double e = dice.Next();

            int floors = facts.Floors;
            int total = FlamePlan.PlaceCount(facts.Level, facts.RoofTiles);

            int smoke = (int)Math.Floor(total * SmokeShare(character) * (0.8 + 0.4 * c) + 0.5);
            if (smoke < 1) smoke = 1;
            if (character != FireCharacter.Smoulder && smoke > (total + 2) / 3) smoke = (total + 2) / 3;
            int flames = total - smoke;

            int choices = character == FireCharacter.Smoulder
                ? Math.Max(1, (int)Math.Floor(floors * 0.75))
                : Math.Max(1, floors / 2);
            int start = (int)(a * choices);

            ScenePlace[] places = BuildPlaces(character, facts.Level, total, smoke, flames, floors, start);
            double speed = 0.85 + 0.30 * d;
            int roofCorner = (int)(e * 4);
            int sizeStep = (int)(b * 3) - 1;
            return new FireScene(character, places, speed, roofCorner, sizeStep);
        }

        /// <summary>
        /// True when a smoulder has its black smoke: its flames have come. It never goes back. The time is the elapsed time, or the
        /// arrival of the crew when that is earlier; NaN arrival means no crew. Same limit as the flames of <see cref="OpenCounts"/>.
        /// </summary>
        /// <param name="elapsed">Seconds since the fire started.</param>
        /// <param name="limit">Time limit of the fire in seconds.</param>
        /// <param name="crewArrival">Seconds since the fire started when the crew arrives; NaN without a crew.</param>
        public static bool SmoulderIsBlack(double elapsed, double limit, double crewArrival)
        {
            double t = double.IsNaN(crewArrival) ? elapsed : Math.Min(elapsed, crewArrival);
            return limit > 0.0 && t >= SmoulderFlameStart * limit;
        }

        /// <summary>Height share of a floor: the middle of the floor, 0 at the ground, 1 at the top.</summary>
        /// <param name="floor">Floor, counted from 0 at the ground.</param>
        /// <param name="floors">Number of floors (at least 1).</param>
        public static double FloorShare(int floor, int floors) => (floor + 0.5) / floors;

        private static double SmokeShare(FireCharacter character)
        {
            switch (character)
            {
                case FireCharacter.Smoulder: return SmoulderSmokeShare;
                case FireCharacter.Window: return WindowSmokeShare;
                case FireCharacter.Roof: return RoofSmokeShare;
                case FireCharacter.Wall: return WallSmokeShare;
                default: return IndustrialSmokeShare;
            }
        }

        // Smoke and flames are mixed evenly: place i of n is smoke when (i * s) % n < s. This gives exactly s smoke places.
        private static bool IsSmokeAt(int i, int n, int s) => (int)(((long)i * s) % n) < s;

        private static ScenePlace[] BuildPlaces(FireCharacter character, FireLevel level, int total, int smoke, int flames, int floors, int start)
        {
            var places = new ScenePlace[total];
            switch (character)
            {
                case FireCharacter.Smoulder:
                    for (int i = 0; i < smoke; i++)
                    {
                        int floor = Math.Min(start + i % 2, floors - 1);
                        places[i] = new ScenePlace(PlaceLook.SmoulderSmoke, false, FloorShare(floor, floors), i % 2);
                    }
                    for (int f = 0; f < flames; f++)
                    {
                        places[smoke + f] = new ScenePlace(PlaceLook.SmallFlame, false, FloorShare(start, floors), 0);
                    }
                    break;

                case FireCharacter.Window:
                    {
                        int used = level == FireLevel.Moderate ? Math.Min(ModerateWindowFloors, floors - start) : floors - start;
                        for (int i = 0; i < total; i++)
                        {
                            int offset = (int)((long)i * used / total);
                            bool isSmoke = IsSmokeAt(i, total, smoke);
                            PlaceLook flame = level == FireLevel.Moderate && offset == 0 ? PlaceLook.SmallFlame : PlaceLook.WindowFlame;
                            places[i] = new ScenePlace(isSmoke ? PlaceLook.Smoke : flame, false, FloorShare(start + offset, floors), i % 2);
                        }
                        break;
                    }

                case FireCharacter.Roof:
                    {
                        int windowFlames = total / 5;
                        int n = total - windowFlames;
                        int f = 0;
                        for (int i = 0; i < total; i++)
                        {
                            if (i >= n)
                            {
                                places[i] = new ScenePlace(PlaceLook.WindowFlame, false, FloorShare(floors - 1, floors), f % 2);
                                f++;
                            }
                            else if (IsSmokeAt(i, n, smoke))
                            {
                                places[i] = new ScenePlace(PlaceLook.Smoke, true, 1.0, 0);
                            }
                            else
                            {
                                places[i] = new ScenePlace(PlaceLook.RoofFlame, true, 1.0, 0);
                                f++;
                            }
                        }
                        break;
                    }

                case FireCharacter.Wall:
                    {
                        int roofFlames = level == FireLevel.Extreme ? flames / 4 : 0;
                        int wallFlames = flames - roofFlames;
                        int f = 0;
                        for (int i = 0; i < total; i++)
                        {
                            if (IsSmokeAt(i, total, smoke))
                            {
                                places[i] = new ScenePlace(PlaceLook.Smoke, true, 1.0, 0);
                                continue;
                            }
                            if (f < wallFlames)
                            {
                                int floor = start + (int)((long)f * (floors - start) / wallFlames);
                                places[i] = new ScenePlace(PlaceLook.WallFlame, false, FloorShare(floor, floors), 0);
                            }
                            else
                            {
                                places[i] = new ScenePlace(PlaceLook.RoofFlame, true, 1.0, 0);
                            }
                            f++;
                        }
                        break;
                    }

                default: // Industrial
                    {
                        int f = 0;
                        int low = 0;
                        for (int i = 0; i < total; i++)
                        {
                            if (IsSmokeAt(i, total, smoke))
                            {
                                places[i] = new ScenePlace(PlaceLook.IndustrialSmoke, true, 1.0, 0);
                                continue;
                            }
                            switch (f % 8)
                            {
                                case 2:
                                case 6:
                                    places[i] = new ScenePlace(PlaceLook.RoofFlame, true, 1.0, 0);
                                    break;
                                case 4:
                                    places[i] = new ScenePlace(PlaceLook.Sparks, true, 1.0, 0);
                                    break;
                                default:
                                    places[i] = new ScenePlace(PlaceLook.LowFlame, false, FloorShare(0, floors), low++ % 2);
                                    break;
                            }
                            f++;
                        }
                        break;
                    }
            }
            return places;
        }

        /// <summary>
        /// How many places are open at an intensity (0 to 1, the smoke of the fire). Writes the number of smoke places and of flame
        /// places that are open. Nothing is allocated here.
        /// </summary>
        /// <param name="intensity">Intensity of the fire. NaN counts as 0; the value is clamped to 0 .. 1.</param>
        /// <param name="smoke">Open smoke places.</param>
        /// <param name="flames">Open flame places.</param>
        public void OpenCounts(double intensity, out int smoke, out int flames)
        {
            if (double.IsNaN(intensity) || intensity < 0.0) intensity = 0.0;
            if (intensity > 1.0) intensity = 1.0;

            if (Character == FireCharacter.Classic)
            {
                smoke = 0;
                flames = 0;
                return;
            }

            double x = Math.Max(0.0, (intensity - OpenStart) / (1.0 - OpenStart));
            double y = Math.Pow(x, 1.0 / Speed);

            if (Character == FireCharacter.Smoulder)
            {
                double open = intensity < OpenStart ? intensity : OpenStart + (1.0 - OpenStart) * y;
                smoke = Math.Min(Ceil(open * SmokePlaces), SmokePlaces);
                flames = x < SmoulderFlameStart ? 0 : Math.Min(Ceil((x - SmoulderFlameStart) / (1.0 - SmoulderFlameStart) * FlamePlaces), FlamePlaces);
                return;
            }

            double shaped;
            switch (Character)
            {
                case FireCharacter.Wall: shaped = 1.0 - (1.0 - y) * (1.0 - y); break;
                case FireCharacter.Industrial: shaped = Math.Floor(y * 4.0) / 4.0; break;
                default: shaped = y; break;
            }
            double openAll = intensity < OpenStart ? intensity : OpenStart + (1.0 - OpenStart) * shaped;
            int n = Math.Min(Ceil(openAll * Places.Count), Places.Count);
            smoke = _smokeBefore[n];
            flames = _flamesBefore[n];
        }

        /// <summary>
        /// Which places are used, for the option "Effects quality": one entry for each place. Low, with more than
        /// <see cref="EffectsRules.LowFullPlaces"/> places: every second flame, counted for the walls and the roof apart; sparks are
        /// not used. Smoke is always used. Other qualities use all places.
        /// </summary>
        /// <param name="quality">The option of the player.</param>
        public bool[] Used(EffectsQuality quality)
        {
            var used = new bool[_places.Length];
            bool thin = quality == EffectsQuality.Low && _places.Length > EffectsRules.LowFullPlaces;
            int wall = 0, roof = 0;
            for (int i = 0; i < _places.Length; i++)
            {
                ScenePlace place = _places[i];
                if (!thin || place.IsSmoke)
                {
                    used[i] = true;
                }
                else if (place.Look == PlaceLook.Sparks)
                {
                    used[i] = false;
                }
                else
                {
                    used[i] = (place.OnRoof ? roof++ : wall++) % 2 == 0;
                }
            }
            return used;
        }

        // Ceiling with a small tolerance, never below 0.
        private static int Ceil(double value)
        {
            double v = Math.Ceiling(value - Epsilon);
            return v <= 0.0 ? 0 : (int)v;
        }
    }
}
