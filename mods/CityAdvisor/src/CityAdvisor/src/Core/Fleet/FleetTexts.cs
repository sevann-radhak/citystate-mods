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
                case FleetKind.Fire: return text.Get(TextKeys.FleetFire);
                default: return text.Get(TextKeys.FleetPolice);
            }
        }

        /// <summary>1.8.0: the name the other mod gives its vehicle; the vehicle name when it gives none.</summary>
        public string Name(VehicleSnapshot v)
        {
            string own = v.Outside?.Name;
            return string.IsNullOrEmpty(own) ? Name(v.Kind) : own;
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
                case FleetKind.Fire: return text.Get(TextKeys.FleetGroupFire);
                default: return text.Get(TextKeys.FleetGroupPolice);
            }
        }

        /// <summary>"moving 32 km/h", "at a stop", "waiting", "parked". 1.8.0: "at the fire", "returning".</summary>
        public string State(VehicleSnapshot v)
        {
            if (v.State == VehicleState.OnScene)
            {
                return text.Get(TextKeys.FleetOnScene);
            }

            if (v.Outside?.Returning == true)
            {
                return text.Get(TextKeys.FleetReturning);
            }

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
            return text.Get(TextKeys.FleetTooltip, Name(v), middle, State(v));
        }

        /// <summary>The card title: "Bus · Line 2" for a bus on a line, else the vehicle name ("Garbage truck").</summary>
        public string CardTitle(VehicleSnapshot v, int lineNumber)
        {
            return v.Kind == FleetKind.Bus && lineNumber > 0
                ? text.Get(TextKeys.FleetCardTitle, Name(v), text.Get(TextKeys.FleetLine, lineNumber))
                : Name(v);
        }

        /// <summary>The card state: "on the road · 32 km/h", "at a stop · 0 km/h", "waiting · 0 km/h", "parked".</summary>
        public string CardState(VehicleSnapshot v)
        {
            if (v.State == VehicleState.OnScene)
            {
                return text.Get(TextKeys.FleetOnScene);
            }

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
                case FollowEnd.Returned: return text.Get(TextKeys.FleetEndReturned);
                default: return null;
            }
        }

        /// <summary>1.8.0: the fleet row of a station with trucks of another mod: "Vehicles: 6 in total, 2 out".</summary>
        public string OutsideRow(int total, int onRoad, bool hasTotal)
        {
            return hasTotal
                ? text.Get(TextKeys.DetailFleetOut, Math.Max(total, onRoad), onRoad)
                : text.Get(TextKeys.DetailFleetOutOnly, onRoad);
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
