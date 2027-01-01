using System;
using System.Collections.Generic;
using System.Globalization;

namespace CityChallenges.Logic
{
    /// <summary>
    /// The lamps, fires, seats, smoke and birds of a life set, read from life_spots.txt: "lamp x y z", "fire x y z",
    /// "seat x y z yaw", "smoke x y z" or "birds x y z speed" (degrees a second), in metres of the model. A line that
    /// is not understood is left out. No Unity types.
    /// </summary>
    public sealed class LifeSpots
    {
        public readonly List<LampSpot> Lamps = new List<LampSpot>();
        public readonly List<FireSpot> Fires = new List<FireSpot>();
        public readonly List<SeatSpot> Seats = new List<SeatSpot>();

        public readonly List<FireSpot> Smokes = new List<FireSpot>();
        public readonly List<BirdSpot> Birds = new List<BirdSpot>();
        public readonly List<FloodSpot> Floods = new List<FloodSpot>();

        public static LifeSpots Parse(string text)
        {
            var spots = new LifeSpots();
            foreach (string line in (text ?? string.Empty).Split('\n'))
            {
                string[] word = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (word.Length < 4) continue;
                var n = new float[word.Length - 1];
                bool good = true;
                for (int i = 0; i < n.Length; i++)
                {
                    good &= float.TryParse(word[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]);
                }
                if (!good) continue;
                if (word[0] == "lamp" && n.Length == 3) spots.Lamps.Add(new LampSpot(n[0], n[1], n[2]));
                else if (word[0] == "fire" && n.Length == 3) spots.Fires.Add(new FireSpot(n[0], n[1], n[2], false));
                else if (word[0] == "seat" && n.Length == 4) spots.Seats.Add(new SeatSpot(n[0], n[1], n[2], n[3]));
                else if (word[0] == "smoke" && n.Length == 3) spots.Smokes.Add(new FireSpot(n[0], n[1], n[2], false));
                else if (word[0] == "flood" && n.Length == 9 && n[3] > 0f && n[4] > 0f && n[8] > 0f && n[8] < 180f)
                    spots.Floods.Add(new FloodSpot(n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7], n[8]));
                else if (word[0] == "birds" && n.Length == 4) spots.Birds.Add(new BirdSpot(n[0], n[1], n[2], n[3]));
            }
            return spots;
        }
    }

    /// <summary>
    /// A warm spot light from below on a wall or an entrance, on in the evening and at night. It stands at X Y Z and
    /// points at AimX AimY AimZ with a cone of Angle degrees, so that the ground at its foot stays dark.
    /// </summary>
    public struct FloodSpot
    {
        public readonly float X, Y, Z, Range, Candela, AimX, AimY, AimZ, Angle;

        public FloodSpot(float x, float y, float z, float range, float candela, float aimX, float aimY, float aimZ, float angle)
        {
            AimX = aimX;
            AimY = aimY;
            AimZ = aimZ;
            Angle = angle;
            X = x;
            Y = y;
            Z = z;
            Range = range;
            Candela = candela;
        }
    }

    /// <summary>The point the birds of a set turn around, and their speed in degrees a second.</summary>
    public struct BirdSpot
    {
        public readonly float X, Y, Z, Speed;

        public BirdSpot(float x, float y, float z, float speed)
        {
            X = x;
            Y = y;
            Z = z;
            Speed = speed;
        }
    }
}
