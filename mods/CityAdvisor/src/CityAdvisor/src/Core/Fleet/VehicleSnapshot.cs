namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>What a vehicle does now. Moving, AtStop and Waiting (stopped in traffic) are on the road; Parked is off it.</summary>
    public enum VehicleState
    {
        Moving,
        AtStop,
        Waiting,
        Parked,
        // 1.8.0: at the fire (another mod's vehicle). Kept last.
        OnScene,
    }

    /// <summary>1.8.0: what another mod publishes of its own vehicle.</summary>
    public sealed record OutsideVehicle(string ModId, int Id, string Name, int Destination, bool Returning);

    /// <summary>One vehicle of a fleet, copied from the game. No game types.</summary>
    public readonly struct VehicleSnapshot
    {
        // The index plus one: an empty snapshot (default, FirstOrDefault without a match) has index -1 and does not exist.
        private readonly int slot;

        public VehicleSnapshot(int agentIndex, FleetKind kind, int ownerLot, float x, float y, float z, float headingDeg,
            VehicleState state, float speed, int lineIndex = -1, int pathIndex = -1, int step = 0,
            OutsideVehicle outside = null)
        {
            Outside = outside;
            slot = agentIndex + 1;
            Kind = kind;
            OwnerLot = ownerLot;
            X = x;
            Y = y;
            Z = z;
            HeadingDeg = headingDeg;
            State = state;
            Speed = speed;
            LineIndex = lineIndex;
            PathIndex = pathIndex;
            Step = step;
        }

        /// <summary>Index in TrafficManager.allAgents. Below 0: the slot has no vehicle yet.</summary>
        public int AgentIndex => slot - 1;

        public FleetKind Kind { get; }

        /// <summary>The lot index of the building that owns the vehicle (depot, landfill, hospital...).</summary>
        public int OwnerLot { get; }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        /// <summary>Direction of travel, 0 to 360 degrees around the up axis.</summary>
        public float HeadingDeg { get; }

        public VehicleState State { get; }

        /// <summary>The game's speed value of the agent.</summary>
        public float Speed { get; }

        /// <summary>Buses only: the line id (allPaths index) the bus drives now; -1 when it drives no line.</summary>
        public int LineIndex { get; }

        /// <summary>
        /// The route the vehicle drives now (TrafficManager.allPaths index): the game's workPathIndex while goingToWork,
        /// else homePathIndex (TrafficAgent.GetNode). A bus on a line has the line id here. -1 when it has none.
        /// </summary>
        public int PathIndex { get; }

        /// <summary>
        /// How far along its route the vehicle is: the game's TrafficAgent.pathIndex, the index of the node it drives
        /// to now (its current step is from node Step - 1 to node Step). It is not an allPaths index (SPEC v8.8.1).
        /// </summary>
        public int Step { get; }

        /// <summary>1.8.0: the other mod's data of this vehicle; null for the game's own vehicles.</summary>
        public OutsideVehicle Outside { get; }

        /// <summary>True when the slot has a vehicle.</summary>
        public bool Exists => AgentIndex >= 0;

        /// <summary>1.8.0: a vehicle of another mod.</summary>
        public bool IsOutside => Outside != null;

        public bool OnRoad => State != VehicleState.Parked;
    }
}
