using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// The columns of a lot that stay free of the car park, so that a truck can get from the street to the garages. The result depends
    /// only on the lot, so it is the same after each load and nothing of it is in the save.
    /// </summary>
    public static class FrontPlan
    {
        /// <summary>
        /// The columns kept free, nearest to the entrance first (then the lower column). Never the entrance, never a column without a building.
        /// </summary>
        /// <param name="building">building[x]: the column has a building tile with nothing of the building nearer to the street.</param>
        /// <param name="width">Number of columns of the lot.</param>
        /// <param name="entrance">Column of the walkway or door, -1 when not known.</param>
        public static List<int> Columns(bool[] building, int width, int entrance)
        {
            var columns = new List<int>();
            if (width < 2) return columns;

            // One column for the way in, and one for the driveway at the least. A lot of two has one column only.
            int most = width == 2 ? 1 : Math.Min(BayPlan.MostBays, width - 2);
            for (int x = 0; x < width && x < building.Length; x++)
            {
                if (x != entrance && building[x]) columns.Add(x);
            }
            columns.Sort((a, b) =>
            {
                int order = Math.Abs(a - entrance).CompareTo(Math.Abs(b - entrance));
                return order != 0 ? order : a.CompareTo(b);
            });
            if (columns.Count > most) columns.RemoveRange(most, columns.Count - most);
            return columns;
        }
    }
}
