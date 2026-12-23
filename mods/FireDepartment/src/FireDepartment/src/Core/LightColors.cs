using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// The colours of the two lights of a vehicle: the optional entry <c>lightColors</c> of its vehicle.json, two colours of three numbers
    /// from 0 to 1. A missing or wrong entry gives the default colours.
    /// </summary>
    internal static class LightColors
    {
        /// <summary>The first colour when the entry is missing: red.</summary>
        internal static readonly double[] DefaultFirst = { 1.0, 0.08, 0.05 };

        /// <summary>The second colour when the entry is missing: white.</summary>
        internal static readonly double[] DefaultSecond = { 1.0, 0.97, 0.92 };

        /// <summary>Reads the entry (null when the vehicle.json has none). A wrong entry gives the defaults and is not an error.</summary>
        internal static void Read(object entry, out double[] first, out double[] second)
        {
            first = DefaultFirst;
            second = DefaultSecond;
            if (!(entry is List<object> pair) || pair.Count != 2) return;

            var colours = new double[2][];
            for (int i = 0; i < 2; i++)
            {
                if (!(pair[i] is List<object> rgb) || rgb.Count != 3) return;
                colours[i] = new double[3];
                for (int k = 0; k < 3; k++)
                {
                    if (!(rgb[k] is double value) || double.IsNaN(value) || value < 0.0 || value > 1.0) return;
                    colours[i][k] = value;
                }
            }
            first = colours[0];
            second = colours[1];
        }
    }
}
