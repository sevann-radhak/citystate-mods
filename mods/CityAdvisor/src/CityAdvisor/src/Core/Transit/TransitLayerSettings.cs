using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>What the map shows of one transit mode. Saved with the settings (one entry per mode).</summary>
    [Serializable]
    public sealed class TransitLayerSettings
    {
        public int mode;                   // TransitMode
        public bool showLines = true;
        public bool showStops = true;
        public bool showVehicles = true;

        /// <summary>
        /// The settings of a mode. A mode without an entry gets one with every layer on. Older settings files
        /// have no list: it is created.
        /// </summary>
        public static TransitLayerSettings For(List<TransitLayerSettings> all, TransitMode mode)
        {
            if (all == null)
            {
                throw new ArgumentNullException(nameof(all));
            }

            foreach (TransitLayerSettings s in all)
            {
                if (s != null && s.mode == (int)mode)
                {
                    return s;
                }
            }

            TransitLayerSettings fresh = new() { mode = (int)mode };
            all.Add(fresh);
            return fresh;
        }
    }
}
