using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// The keys and the shapes of the lists that other mods read through the data of the application domain.
    /// Only .NET types, so no mod needs the DLL of another one.
    /// </summary>
    public static class SharedLists
    {
        public const string Fleet = "citystate.fleet.v1";
        public const string Route = "citystate.fleet.route.v1";
        public const string Total = "citystate.fleet.total.v1";
        public const string Lot = "citystate.lot.v1";
        public const string Events = "citystate.events.v1";
        public const string ModId = "fc531809ebd042f5a881af1f8d3bb7b8";

        /// <summary>Metres between two points of a route.</summary>
        public const double PointMetres = 8.0;

        /// <summary>
        /// Offers a function under the mod ID in the dictionary of the key. The dictionary is made when the key has none.
        /// False, and nothing changes, when the key holds another type.
        /// </summary>
        public static bool Offer<T>(string key, T function) where T : Delegate
        {
            object data = AppDomain.CurrentDomain.GetData(key);
            if (data == null) AppDomain.CurrentDomain.SetData(key, data = new Dictionary<string, T>());
            if (!(data is IDictionary<string, T> mods)) return false;

            mods[ModId] = function;
            return true;
        }

        /// <summary>One vehicle with the 11 fields of the contract. A bad speed is 0, and the heading is in 0 to 360.</summary>
        public static IDictionary<string, object> Vehicle(int id, int station, string type, string name, string state,
            float x, float y, float z, float heading, float speed, int destination)
        {
            return new Dictionary<string, object>
            {
                ["id"] = id,
                ["station"] = station,
                ["type"] = type,
                ["name"] = name,
                ["state"] = state,
                ["x"] = x,
                ["y"] = y,
                ["z"] = z,
                ["heading"] = Degrees(heading),
                ["speed"] = float.IsNaN(speed) || float.IsInfinity(speed) || speed < 0f ? 0f : speed,
                ["destination"] = destination,
            };
        }

        /// <summary>The state of the contract for a phase. Null: the vehicle is not in the list.</summary>
        public static string StateOf(VehiclePhase phase)
        {
            switch (phase)
            {
                case VehiclePhase.Driving: return "driving";
                case VehiclePhase.OnSite: return "onsite";
                case VehiclePhase.Returning: return "returning";
                case VehiclePhase.Ready: return "station";
                default: return null;
            }
        }

        /// <summary>Degrees: 0 = +Z, clockwise. 0 to 360; a zero vector or a NaN is 0.</summary>
        public static float Heading(double x, double z)
        {
            double degrees = Math.Atan2(x, z) * 180.0 / Math.PI;
            if (degrees < 0.0) degrees += 360.0;
            float heading = (float)degrees;
            return double.IsNaN(degrees) || heading < 0f || heading >= 360f ? 0f : heading;
        }

        /// <summary>
        /// The points of a route from <paramref name="from"/> to <paramref name="to"/> metres: the first point, one every 8 m, and the end last.
        /// A point less than 1 m before the end is left out. Empty for no path, or when there is no way from there.
        /// </summary>
        public static float[] Rest(RoadPath path, double from, double to = double.PositiveInfinity)
        {
            if (path == null) return Array.Empty<float>();
            if (!(from >= 0.0)) from = 0.0;

            double end = double.IsNaN(to) ? path.Length : Math.Min(to, path.Length);
            if (from >= end) return Array.Empty<float>();

            var points = new List<float>();
            Add(points, path.At(from));
            for (int k = 1; end - (from + k * PointMetres) >= 1.0; k++) Add(points, path.At(from + k * PointMetres));
            Add(points, path.At(end));
            return points.ToArray();
        }

        /// <summary>The report of a lot. Empty when there is no state and no land value is lost.</summary>
        public static IDictionary<string, object> LotReport(string state, int months, float landValue, string text)
        {
            var report = new Dictionary<string, object>();
            if (string.IsNullOrEmpty(state) && !(landValue > 0f)) return report;

            report["state"] = state ?? "";
            report["months"] = months;
            report["landValue"] = landValue;
            report["text"] = text ?? "";
            return report;
        }

        private static void Add(List<float> points, RoadPoint p)
        {
            points.Add((float)p.X);
            points.Add((float)p.Y);
            points.Add((float)p.Z);
        }

        private static float Degrees(float heading)
        {
            double h = heading % 360.0;
            if (h < 0.0) h += 360.0;
            float result = (float)h;
            return double.IsNaN(h) || result >= 360f ? 0f : result;
        }
    }
}
