using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>Why the follow stopped by itself. None while it runs, or when the player stopped it.</summary>
    public enum FollowEnd
    {
        None,
        Parked,
        Gone,
        // 1.8.0: another mod's vehicle went back to its station.
        Returned,
    }

    /// <summary>
    /// The vehicle chosen on the map (its card) and the camera follow of it. Pure logic: the caller moves the
    /// camera while <see cref="Following"/> is true. A vehicle is known by its agent index and its owner lot.
    /// </summary>
    public sealed class VehicleFollow
    {
        /// <summary>Agent index of the chosen vehicle; -1 when none.</summary>
        public int AgentIndex { get; private set; } = -1;

        /// <summary>Lot of the building that owns the chosen vehicle; -1 when none.</summary>
        public int OwnerLot { get; private set; } = -1;

        public bool HasVehicle => AgentIndex >= 0;

        /// <summary>True while the camera follows the vehicle.</summary>
        public bool Following { get; private set; }

        /// <summary>Why the follow stopped by itself. Shown on the card.</summary>
        public FollowEnd Ended { get; private set; }

        /// <summary>The last read of the vehicle. Kept when it is gone, so the card stays where it was.</summary>
        public VehicleSnapshot Last { get; private set; }

        /// <summary>True when the vehicle can be followed now: it is on the road and still on the map.</summary>
        public bool CanFollow => HasVehicle && !IsGone && Last.OnRoad;

        /// <summary>1.8.0: the vehicle is no longer on the map (gone, or back in its station).</summary>
        public bool IsGone => Ended is FollowEnd.Gone or FollowEnd.Returned;

        /// <summary>
        /// A click on a vehicle. A new vehicle is chosen, without follow. A click on the chosen vehicle clears the
        /// choice. Returns true when a vehicle is chosen after the click.
        /// </summary>
        public bool Click(VehicleSnapshot v)
        {
            if (!v.Exists)
            {
                return HasVehicle;
            }

            if (Is(v))
            {
                Clear();
                return false;
            }

            AgentIndex = v.AgentIndex;
            OwnerLot = v.OwnerLot;
            Last = v;
            Following = false;
            Ended = FollowEnd.None;
            return true;
        }

        /// <summary>No vehicle chosen: the card closes and the follow stops.</summary>
        public void Clear()
        {
            AgentIndex = -1;
            OwnerLot = -1;
            Following = false;
            Ended = FollowEnd.None;
            Last = default;
        }

        /// <summary>The card button: starts or stops the follow. A parked or gone vehicle is not followed.</summary>
        public void ToggleFollow()
        {
            if (Following)
            {
                Following = false;
                return;
            }

            if (CanFollow)
            {
                Following = true;
                Ended = FollowEnd.None;
            }
        }

        /// <summary>
        /// A new read of the vehicles. A parked vehicle stops the follow, a vehicle that is not in the read is gone
        /// (the follow stops too). A parked vehicle that drives again clears its "parked" note.
        /// </summary>
        /// <param name="read">Every vehicle of this read.</param>
        /// <param name="hasTrucks">
        /// True when the lot is still a station with trucks. A returning truck of a station that was demolished, closed or lost its trucks
        /// is not back there: it is gone. Null: not checked.
        /// </param>
        public void Update(IEnumerable<VehicleSnapshot> read, Func<int, bool> hasTrucks = null)
        {
            if (!HasVehicle || IsGone)
            {
                return;
            }

            if (read != null)
            {
                foreach (VehicleSnapshot v in read)
                {
                    if (Is(v))
                    {
                        Last = v;
                        if (!v.OnRoad && Following)
                        {
                            Following = false;
                            Ended = FollowEnd.Parked;
                        }
                        else if (v.OnRoad && Ended == FollowEnd.Parked)
                        {
                            Ended = FollowEnd.None;
                        }
                        return;
                    }
                }
            }

            Following = false;
            // 1.8.0: a vehicle that was returning to its station is back there, not lost.
            Ended = Last.Outside?.Returning == true && (hasTrucks == null || hasTrucks(OwnerLot)) ? FollowEnd.Returned : FollowEnd.Gone;
        }

        /// <summary>True when the snapshot is the chosen vehicle.</summary>
        public bool Is(VehicleSnapshot v)
        {
            return HasVehicle && v.Exists && v.AgentIndex == AgentIndex && v.OwnerLot == OwnerLot;
        }
    }
}
