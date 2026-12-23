using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>One place where a building was lost or damaged.</summary>
    public readonly struct Scar
    {
        public Scar(float x, float z, int month)
        {
            X = x;
            Z = z;
            Month = month;
        }

        public float X { get; }

        public float Z { get; }

        public int Month { get; }
    }

    /// <summary>The places of the last fires with a loss. The land there is worth less for a year.</summary>
    public sealed class Scars
    {
        private readonly List<Scar> places = new List<Scar>();

        public IReadOnlyList<Scar> Places => places;

        public void Add(Scar scar) => places.Add(scar);

        public void Prune(int month) => places.RemoveAll(s => month - s.Month >= ValueLoss.Months || month < s.Month);

        /// <summary>Points that the land at this place loses now.</summary>
        public double PointsAt(float x, float z, int month)
        {
            double points = 0.0;
            for (int i = 0; i < places.Count; i++)
            {
                Scar s = places[i];
                double dx = s.X - x, dz = s.Z - z, square = dx * dx + dz * dz;
                if (square > ValueLoss.NearMetres * ValueLoss.NearMetres) continue;
                points += ValueLoss.Fade(square < 1.0 ? ValueLoss.AtLot : ValueLoss.Near, month - s.Month);
            }
            return points < ValueLoss.Most ? points : ValueLoss.Most;
        }
    }
}
