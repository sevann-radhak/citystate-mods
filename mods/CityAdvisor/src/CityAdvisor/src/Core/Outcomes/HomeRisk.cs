using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>Why a home is at risk now, in the game's order (M §6.1). None: no risk.</summary>
    public enum RiskCause { None, Flood, NoRoad, NoRoute, LowLandValue, LowDemand, CannotMoveDown, WillMoveDown }

    /// <summary>The risk of one home now. Counter: the game's pass counter (1 to 4) for the four counted causes; 0 for the others.</summary>
    public sealed record HomeRiskLine(HomeWealthInput Home, RiskCause Cause, int Counter, Severity Level);

    /// <summary>Which homes the game is about to abandon or move down a class, and why (P3). Pure.</summary>
    public static class HomeRisk
    {
        /// <summary>The game abandons a home when one of its counters reaches this (M §6.1).</summary>
        public const int Passes = 5;

        /// <summary>Margin of the game's abandon by low demand (DemandTooLowForThisLot, default 60).</summary>
        public const float AbandonMargin = 60f;

        /// <summary>
        /// The risk of one home, or null without risk. classDemand: Estate.demand of the home's class (DemandLine.Demand).
        /// The first cause that applies, in the game's order: flood, no road, no route, low demand, low land value
        /// (counted causes only with a counter from 1 to 4); then cannot move down, will move down.
        /// </summary>
        public static HomeRiskLine Of(HomeWealthInput h, float classDemand) => Of(h, (float?)classDemand);

        /// <summary>The risks of all homes. Empty during the warm-up (the game neither builds nor abandons) or without data.</summary>
        public static IReadOnlyList<HomeRiskLine> Evaluate(IReadOnlyList<HomeWealthInput> homes, DemandSnapshot demand, bool warmingUp)
        {
            if (homes == null || demand == null || warmingUp)
            {
                return Array.Empty<HomeRiskLine>();
            }

            float? low = demand.Of(TaxClass.LowIncome)?.Demand;
            float? middle = demand.Of(TaxClass.MiddleIncome)?.Demand;
            float? high = demand.Of(TaxClass.HighIncome)?.Demand;
            var lines = new List<HomeRiskLine>();
            foreach (HomeWealthInput h in homes)
            {
                HomeRiskLine line = Of(h, h.Class == HomeClass.Low ? low : h.Class == HomeClass.Middle ? middle : high);
                if (line != null)
                {
                    lines.Add(line);
                }
            }
            return lines.OrderByDescending(l => l.Level).ThenBy(l => l.Home.GameWealth).ThenBy(l => l.Home.LotIndex).ToList();
        }

        /// <summary>The same; without the demand of the class the three demand causes do not apply.</summary>
        private static HomeRiskLine Of(HomeWealthInput h, float? classDemand)
        {
            if (Counting(h.FloodChecks))
            {
                return new HomeRiskLine(h, RiskCause.Flood, h.FloodChecks, Severity.Critical);
            }
            if (Counting(h.RoadlessPasses))
            {
                return new HomeRiskLine(h, RiskCause.NoRoad, h.RoadlessPasses, Severity.Critical);
            }
            if (Counting(h.NoRoutePasses))
            {
                return new HomeRiskLine(h, RiskCause.NoRoute, h.NoRoutePasses, Severity.Critical);
            }

            int? demand = classDemand.HasValue ? (int)classDemand.Value : (int?)null;   // Whole people, as the game compares
            if (demand < -(h.Occupants + AbandonMargin))
            {
                return new HomeRiskLine(h, RiskCause.LowDemand, 0, Severity.Critical);
            }
            if (Counting(h.LowLandValuePasses))
            {
                return new HomeRiskLine(h, RiskCause.LowLandValue, h.LowLandValuePasses, Severity.Critical);
            }

            if (!(demand < -h.Occupants))
            {
                return null;
            }
            if (h.Class == HomeClass.Low || !h.LowerClassAllowed)
            {
                return new HomeRiskLine(h, RiskCause.CannotMoveDown, 0, h.InAbandonList ? Severity.Critical : Severity.Warning);
            }
            return HomeWealth.ReadyToMoveUp(h.Class, h.GameWealth)
                ? null   // Potential 1 or more: the game does not move it down
                : new HomeRiskLine(h, RiskCause.WillMoveDown, 0, h.InAbandonList ? Severity.Critical : Severity.Watch);
        }

        /// <summary>The counter runs, and the game has not abandoned the home yet.</summary>
        private static bool Counting(int counter) => counter >= 1 && counter < Passes;
    }
}
