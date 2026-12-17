namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// One road of the game as the bus advice sees it. No game types. The static facts (shape, lanes, one-way) are
    /// cached by the reader; <see cref="Flow"/> and <see cref="Volume"/> are read fresh at every scan.
    /// </summary>
    public sealed record RoadSnapshot
    {
        /// <summary>The game's road index (RoadManager.allRoads, TrafficNetwork.roadFlows).</summary>
        public int Index { get; init; }

        /// <summary>First end of the road. Equals <see cref="Mid"/> when the reader has no ends.</summary>
        public MapPoint Start { get; init; }

        /// <summary>The middle of the road spline.</summary>
        public MapPoint Mid { get; init; }

        /// <summary>Last end of the road. Equals <see cref="Mid"/> when the reader has no ends.</summary>
        public MapPoint End { get; init; }

        /// <summary>Spline length in metres (roadData.splineLength).</summary>
        public float LengthMeters { get; init; }

        /// <summary>The game's flow, 0 to 1. 1 is free: cars drive at the full speed.</summary>
        public float Flow { get; init; } = 1f;

        /// <summary>The game's smoothed traffic volume (roadData.pollutionEmitted). Breaks ties between roads.</summary>
        public float Volume { get; init; }

        public bool OneWay { get; init; }

        /// <summary>Lanes that cars use, both ways.</summary>
        public int CarLanes { get; init; }

        /// <summary>True when the road has a bus lane (a lane for buses or a bus-lane kerb).</summary>
        public bool HasBusLane { get; init; }

        public float SpeedLimit { get; init; }

        public bool IsHighway { get; init; }

        /// <summary>True for a street with no lane for cars or buses (pedestrian only): the game puts no stop there.</summary>
        public bool IsPedestrian { get; init; }
    }

    /// <summary>A lot as the coverage rule sees it: where it is, and how many people live or work there.</summary>
    public readonly struct LotPoint
    {
        public LotPoint(float x, float z, int residents, int jobs, float y = 0f)
        {
            X = x;
            Y = y;
            Z = z;
            Residents = residents;
            Jobs = jobs;
        }

        public float X { get; }

        /// <summary>Height of the lot (0 when the reader gives none). Used only to draw.</summary>
        public float Y { get; }

        public float Z { get; }

        public int Residents { get; }

        public int Jobs { get; }
    }
}
