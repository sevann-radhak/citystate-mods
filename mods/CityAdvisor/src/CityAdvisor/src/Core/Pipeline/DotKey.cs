using System.Collections.Generic;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>2.7.0 CA-8: the key of the coloured home dots of a map layer: each home and its colour level. The layer is drawn again when it changes.</summary>
    public static class DotKey
    {
        public static ulong Of(IEnumerable<(int Lot, int Level)> dots)
        {
            Fnv h = Fnv.Start();
            foreach ((int lot, int level) in dots)
            {
                h.Add(lot);
                h.Add(level);
            }
            return h.Value;
        }
    }
}
