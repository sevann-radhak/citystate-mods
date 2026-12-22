using System;

namespace CityAdvisor.src.Core.Layout
{
    /// <summary>
    /// 1.7.0 A4 step 2: the map of the mod draws under the game's alerts and under the windows. Pure logic.
    /// </summary>
    public static class LayerOrder
    {
        /// <summary>
        /// The layer and order of the map canvas. Same layer as the alerts: the lower of the alerts' order and the windows' order minus one.
        /// Another layer: the windows' layer, and the windows' order minus one.
        /// </summary>
        public static (int Layer, int Order) MapOf(int alertLayer, int alertOrder, int windowLayer, int windowOrder)
        {
            if (alertLayer == windowLayer)
            {
                return (windowLayer, Math.Min(alertOrder, windowOrder - 1));
            }
            return (windowLayer, windowOrder - 1);
        }
    }
}
