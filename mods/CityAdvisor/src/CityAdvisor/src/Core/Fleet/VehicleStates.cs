namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>The game's AgentState values (TrafficAgent.state), copied by number. No game types.</summary>
    public enum AgentStateCode : byte
    {
        Empty = 0,
        Active = 1,
        AtRedLight = 2,
        Parked = 3,
        Outdated = 4,
        Local = 5,
        WaitingAtStop = 6,
        RidingTransit = 7,
        AtTransitStop = 8,
        RoadsidePause = 9,
    }

    /// <summary>
    /// Maps the game's agent state to the state the mod shows (SPEC v8.5, 1b). Only the state decides "parked",
    /// never the speed: a vehicle with speed 0 in traffic is "stopped in traffic" and stays on the road. Pure logic.
    /// </summary>
    public static class VehicleStates
    {
        /// <summary>Below this speed (m/s) an active vehicle is "stopped in traffic". It stays on the road.</summary>
        public const float StoppedSpeed = 0.1f;

        /// <summary>
        /// Parked: Parked, Empty, Outdated, and Local without a path. On the road: Active, AtRedLight, WaitingAtStop,
        /// AtTransitStop, RoadsidePause, Local with a path (pathIndex 0 or more), and every unknown state.
        /// </summary>
        public static VehicleState Map(AgentStateCode state, int pathIndex, float speed)
        {
            switch (state)
            {
                case AgentStateCode.Parked:
                case AgentStateCode.Empty:
                case AgentStateCode.Outdated:
                    return VehicleState.Parked;
                case AgentStateCode.Local:
                    return pathIndex >= 0 ? Moving(speed) : VehicleState.Parked;
                case AgentStateCode.AtTransitStop:
                case AgentStateCode.WaitingAtStop:
                    return VehicleState.AtStop;
                case AgentStateCode.AtRedLight:
                case AgentStateCode.RoadsidePause:
                    return VehicleState.Waiting;
                default:
                    return Moving(speed);
            }
        }

        /// <summary>Same as <see cref="Map(AgentStateCode, int, float)"/>, from the raw byte of the game.</summary>
        public static VehicleState Map(byte state, int pathIndex, float speed)
        {
            return Map((AgentStateCode)state, pathIndex, speed);
        }

        private static VehicleState Moving(float speed)
        {
            return speed < StoppedSpeed ? VehicleState.Waiting : VehicleState.Moving;
        }
    }
}
