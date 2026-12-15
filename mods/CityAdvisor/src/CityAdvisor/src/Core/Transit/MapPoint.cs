namespace CityAdvisor.src.Core.Transit
{
    /// <summary>A point of the map in world metres (y is the height).</summary>
    public readonly struct MapPoint
    {
        public MapPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        /// <summary>Distance on the ground (x and z only).</summary>
        public float GroundDistance(MapPoint other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return (float)System.Math.Sqrt((dx * dx) + (dz * dz));
        }
    }
}
