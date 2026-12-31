using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// 2.6.0 E: what the panel reads from the lines of other mods (names, styles, states, stops and their names, connections).
    /// A change in any of them changes the value, so the panel shows a new name on the next read. Pure.
    /// </summary>
    public static class OutsideSignature
    {
        /// <summary>
        /// CD3j: only the names: the id and name of each line, and the name of each stop. The panel compares this every 2 s,
        /// so riders, states and connections do not count here: they are read by the scan, and a scan must not start for them.
        /// </summary>
        public static int Names(IReadOnlyList<OutsideLine> lines)
        {
            unchecked
            {
                int hash = 17;
                if (lines == null)
                {
                    return hash;
                }
                foreach (OutsideLine line in lines)
                {
                    hash = (hash * 31) + (line.Shape?.Id ?? 0);
                    hash = (hash * 31) + (line.Name?.GetHashCode() ?? 0);
                    if (line.Stops == null)
                    {
                        continue;
                    }
                    foreach (OutsideStop stop in line.Stops)
                    {
                        hash = (hash * 31) + (stop.Name?.GetHashCode() ?? 0);
                    }
                }
                return hash;
            }
        }

        public static int Of(IReadOnlyList<OutsideLine> lines)
        {
            unchecked
            {
                int hash = 17;
                if (lines == null)
                {
                    return hash;
                }
                foreach (OutsideLine line in lines)
                {
                    hash = (hash * 31) + (line.Shape?.Id ?? 0);
                    hash = (hash * 31) + (line.Shape?.Number ?? 0);
                    hash = (hash * 31) + (line.Shape != null ? (int)line.Shape.Mode : 0);
                    hash = (hash * 31) + (line.Name?.GetHashCode() ?? 0);
                    hash = (hash * 31) + (line.StyleName?.GetHashCode() ?? 0);
                    hash = (hash * 31) + (line.ReasonText?.GetHashCode() ?? 0);
                    hash = (hash * 31) + (int)line.State;
                    hash = (hash * 31) + (line.Closing ? 1 : 0);
                    hash = (hash * 31) + ((line.Riders ?? -1) / 5);
                    if (line.Stops == null)
                    {
                        continue;
                    }
                    foreach (OutsideStop stop in line.Stops)
                    {
                        hash = (hash * 31) + (stop.Name?.GetHashCode() ?? 0);
                        hash = (hash * 31) + (stop.Connected == false ? 1 : stop.Connected == true ? 2 : 3);
                        hash = (hash * 31) + (stop.Open == false ? 1 : stop.Open == true ? 2 : 3);
                    }
                }
                return hash;
            }
        }
    }
}
