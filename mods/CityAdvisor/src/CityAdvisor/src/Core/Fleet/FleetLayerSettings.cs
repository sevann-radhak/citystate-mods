using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>What the map shows of one fleet. Saved with the settings (one entry per fleet).</summary>
    [Serializable]
    public sealed class FleetLayerSettings
    {
        public int kind;                 // FleetKind
        public bool showVehicles;        // On by default for every fleet (v7); only vehicles the game has are drawn
        public bool showParked;          // Off by default
        public bool inAllView;           // Also in the view of all services. Off by default

        /// <summary>The default choice of a fleet.</summary>
        public static FleetLayerSettings Default(FleetKind kind)
        {
            return new FleetLayerSettings
            {
                kind = (int)kind,
                showVehicles = true,
            };
        }

        /// <summary>The settings of a fleet. A fleet without an entry gets the default one (older files have none).</summary>
        public static FleetLayerSettings For(List<FleetLayerSettings> all, FleetKind kind)
        {
            if (all == null)
            {
                throw new ArgumentNullException(nameof(all));
            }

            foreach (FleetLayerSettings s in all)
            {
                if (s != null && s.kind == (int)kind)
                {
                    return s;
                }
            }

            FleetLayerSettings fresh = Default(kind);
            all.Add(fresh);
            return fresh;
        }
    }
}
