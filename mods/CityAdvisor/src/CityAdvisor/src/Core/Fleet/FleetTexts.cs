using CityAdvisor.src.Core.Localization;
using System;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>The texts of the vehicle markers and of the fleet row of the detail. Pure logic.</summary>
    public sealed class FleetTexts
    {
        /// <summary>The game's agent speed is in metres per second.</summary>
        public const float KmhPerSpeed = 3.6f;

        private readonly TextFormatter text;

        public FleetTexts(TextFormatter text)
        {
            this.text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>One vehicle: "Garbage truck", "Bus".</summary>
        public string Name(FleetKind kind)
        {
            switch (kind)
            {
                case FleetKind.Bus: return text.Get(TextKeys.FleetBus);
                case FleetKind.SchoolBus: return text.Get(TextKeys.FleetSchoolBus);
                case FleetKind.Ambulance: return text.Get(TextKeys.FleetAmbulance);
                case FleetKind.Garbage: return text.Get(TextKeys.FleetGarbage);
                default: return text.Get(TextKeys.FleetPolice);
            }
        }

        /// <summary>The fleet in the options: "Garbage trucks", "Buses".</summary>
        public string Group(FleetKind kind)
        {
            switch (kind)
            {
                case FleetKind.Bus: return text.Get(TextKeys.FleetGroupBus);
                case FleetKind.SchoolBus: return text.Get(TextKeys.FleetGroupSchoolBus);
                case FleetKind.Ambulance: return text.Get(TextKeys.FleetGroupAmbulance);
                case FleetKind.Garbage: return text.Get(TextKeys.FleetGroupGarbage);
                default: return text.Get(TextKeys.FleetGroupPolice);
            }
        }

        /// <summary>"moving 32 km/h", "at a stop", "waiting", "parked".</summary>
        public string State(VehicleSnapshot v)
        {
            switch (v.State)
            {
                case VehicleState.Moving: return text.Get(TextKeys.FleetMoving, Kmh(v.Speed));
                case VehicleState.AtStop: return text.Get(TextKeys.FleetAtStop);
                case VehicleState.Waiting: return text.Get(TextKeys.FleetWaiting);
                default: return text.Get(TextKeys.FleetParked);
            }
        }

        /// <summary>
        /// The hover text: "Garbage truck · Landfill #1 · moving 32 km/h". A bus on a line names its line
        /// ("Bus · Line 2 · at a stop"); <paramref name="lineNumber"/> is 0 when it drives no line.
        /// </summary>
        public string Tooltip(VehicleSnapshot v, string ownerName, int lineNumber)
        {
            string middle = v.Kind == FleetKind.Bus && lineNumber > 0
                ? text.Get(TextKeys.FleetLine, lineNumber)
                : ownerName ?? string.Empty;
            return text.Get(TextKeys.FleetTooltip, Name(v.Kind), middle, State(v));
        }

        /// <summary>The card title: "Bus · Line 2" for a bus on a line, else the vehicle name ("Garbage truck").</summary>
        public string CardTitle(VehicleSnapshot v, int lineNumber)
        {
            return v.Kind == FleetKind.Bus && lineNumber > 0
                ? text.Get(TextKeys.FleetCardTitle, Name(v.Kind), text.Get(TextKeys.FleetLine, lineNumber))
                : Name(v.Kind);
        }

        /// <summary>The card state: "on the road · 32 km/h", "at a stop · 0 km/h", "waiting · 0 km/h", "parked".</summary>
        public string CardState(VehicleSnapshot v)
        {
            switch (v.State)
            {
                case VehicleState.Moving: return text.Get(TextKeys.FleetCardState, text.Get(TextKeys.FleetOnRoad), Kmh(v.Speed));
                case VehicleState.AtStop: return text.Get(TextKeys.FleetCardState, text.Get(TextKeys.FleetAtStop), Kmh(v.Speed));
                case VehicleState.Waiting: return text.Get(TextKeys.FleetCardState, text.Get(TextKeys.FleetWaiting), Kmh(v.Speed));
                default: return text.Get(TextKeys.FleetParked);
            }
        }

        /// <summary>The card note when the follow stopped by itself; null otherwise.</summary>
        public string CardNote(FollowEnd ended)
        {
            switch (ended)
            {
                case FollowEnd.Parked: return text.Get(TextKeys.FleetEndParked);
                case FollowEnd.Gone: return text.Get(TextKeys.FleetEndGone);
                default: return null;
            }
        }

        /// <summary>The card button: "Follow" or "Stop following".</summary>
        public string FollowButton(bool following)
        {
            return text.Get(following ? TextKeys.FleetUnfollow : TextKeys.FleetFollow);
        }

        /// <summary>The fleet row of the detail: "Vehicles: 5 (3 on the road, 2 parked)", "Garbage trucks: 4 (3 collecting)".</summary>
        public string Row(FleetKind kind, FleetCount count)
        {
            return kind == FleetKind.Garbage
                ? text.Get(TextKeys.DetailFleetGarbage, count.Total, count.OnRoad)
                : text.Get(TextKeys.DetailFleet, count.Total, count.OnRoad, count.Parked);
        }

        /// <summary>The game's own number when it differs: " · game: 4 in use".</summary>
        public string GameInUse(int inUse)
        {
            return text.Get(TextKeys.DetailFleetGame, inUse);
        }

        public static int Kmh(float speed)
        {
            return (int)Math.Round(Math.Max(0f, speed) * KmhPerSpeed);
        }
    }
}
