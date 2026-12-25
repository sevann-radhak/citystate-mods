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

        /// <summary>
        /// 1.8.1: the layer and order of the canvas of the cards: over the windows and over the alerts. Another mod can draw its icons
        /// at the order of the alerts. With the same order as them, which one is on top is not certain.
        /// </summary>
        public static (int Layer, int Order) CardsOf(int alertLayer, int alertOrder, int windowLayer, int windowOrder)
        {
            return (windowLayer, (alertLayer == windowLayer ? Math.Max(alertOrder, windowOrder) : windowOrder) + 1);
        }
    }
}
