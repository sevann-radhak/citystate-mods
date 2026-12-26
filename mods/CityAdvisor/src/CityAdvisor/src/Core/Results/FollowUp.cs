using System;
using System.Globalization;

namespace CityAdvisor.src.Core.Results
{
    /// <summary>1.6.0 §3.2: what a follow-up measures. One per kind and object.</summary>
    public enum FollowUpKind
    {
        /// <summary>A service building near a pin: the use of the service, in %.</summary>
        Service = 0,

        /// <summary>A line that gained bus lane metres: its live speed, in %.</summary>
        BusLane = 1,

        /// <summary>A tax rate of one class: the monthly balance, in money.</summary>
        Tax = 2,

        /// <summary>2.1.0: a line that became free (no tickets): its riders, in number of people.</summary>
        FreeTickets = 3,
    }

    /// <summary>
    /// 1.6.0 §3.3: where a follow-up is. Waiting: no "after" yet. Measured: the first reading is in and the card shows.
    /// Final: the last reading (tax, 6 months) is in.
    /// </summary>
    public enum FollowUpState
    {
        Waiting = 0,
        Measured = 1,
        Final = 2,
    }

    /// <summary>
    /// One follow-up: a change the mod saw (§3.2) and the value before it, measured again later. Values are in the units of the
    /// kind: percent for Service and BusLane (0–100), money for Tax. <see cref="BeforeAux"/> is the old tax rate in % for Tax, else 0.
    /// <see cref="Key"/> is the object: see <see cref="FollowUpKeys"/>.
    /// </summary>
    public sealed record FollowUp(FollowUpKind Kind, string Key, int StartMonth, double Before, double BeforeAux, double After, FollowUpState State)
    {
        /// <summary>
        /// The game month of the last reading shown (1.6.0 decision 1): the card lives three game months from it. Zero until the first reading.
        /// </summary>
        public int ReadMonth { get; init; }

        /// <summary>True when the player closed the card. A tax follow-up still waits for its 6-month reading.</summary>
        public bool Dismissed { get; init; }

        /// <summary>Tax only: the star's tax goal (%) seen since the change. It stays when the star is reached and the game shows the next goals.</summary>
        public double? StarGoal { get; init; }
    }

    /// <summary>Keys that name the object of a follow-up. Pure logic.</summary>
    public static class FollowUpKeys
    {
        /// <summary>A service building: the service and the pin, rounded to whole metres.</summary>
        public static string Service(string serviceName, float x, float z)
        {
            return serviceName + ":" + Math.Round(x).ToString(CultureInfo.InvariantCulture) + ":" + Math.Round(z).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A service building counts as the same one within this many metres of the pin (2D).</summary>
        public const double NearMeters = 30.0;

        /// <summary>True when a building at (<paramref name="bx"/>, <paramref name="bz"/>) is within <see cref="NearMeters"/> of the pin.</summary>
        public static bool Near(float bx, float bz, float x, float z)
        {
            double dx = bx - x;
            double dz = bz - z;
            return dx * dx + dz * dz <= NearMeters * NearMeters;
        }

        /// <summary>Reads a service key back: the service name and the rounded pin. False when the key is not a service key.</summary>
        public static bool TryParseService(string key, out string service, out float x, out float z)
        {
            service = null;
            x = 0f;
            z = 0f;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            string[] parts = key.Split(':');
            if (parts.Length != 3
                || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                return false;
            }

            service = parts[0];
            return true;
        }

        /// <summary>A tax class: the class name.</summary>
        public static string Tax(string categoryName)
        {
            return categoryName;
        }

        /// <summary>
        /// A line: its route index, its number of stops and its length. The game can reuse a route index after a line is removed,
        /// so <see cref="LineMatches"/> checks the stops and the length too (§3.3).
        /// </summary>
        public static string Line(int routeIndex, int stops, double lengthMeters)
        {
            return routeIndex.ToString(CultureInfo.InvariantCulture) + "|" + stops.ToString(CultureInfo.InvariantCulture) + "|"
                + Math.Round(lengthMeters).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// True when a line key is the same line: same index, same stops, and a length within 30 % of the saved one. A key
        /// that is not a line key is never the same line.
        /// </summary>
        public static bool LineMatches(string key, int routeIndex, int stops, double lengthMeters)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            string[] parts = key.Split('|');
            if (parts.Length != 3
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int savedStops)
                || !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double savedLength))
            {
                return false;
            }

            if (index != routeIndex || savedStops != stops)
            {
                return false;
            }

            return Math.Abs(savedLength - lengthMeters) <= 0.3 * Math.Max(savedLength, 1.0);
        }
    }
}
