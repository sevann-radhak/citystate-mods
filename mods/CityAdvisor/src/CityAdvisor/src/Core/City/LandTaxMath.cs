using System;

namespace CityAdvisor.src.Core.City
{
    /// <summary>2.7.0 G1: a raise of the land tax: the rate now, the rate after, and the gain a month.</summary>
    public sealed record LandTaxRaise(double From, double To, double Gain);

    /// <summary>2.7.0 G4: a cut of the land tax to the neutral rate: the rate now, the neutral rate, and what it costs a month.</summary>
    public sealed record LandTaxCut(double From, double To, double Cost);

    /// <summary>
    /// 2.7.0 G1: the land tax in steps of 0.1, with the money a step brings. Pure. The game's rules (read from the build, not measured in
    /// a city): from 0 to 1, step 0.1, neutral at 0.5. Above neutral the tax works like a higher tax; below, like a lower one.
    /// The money per lot tile comes from <see cref="LandTaxLine.Tiles"/>: the game charges the rate times the tiles of each paying lot.
    /// </summary>
    public static class LandTaxMath
    {
        public const float Neutral = 0.5f;
        public const float Min = 0f;
        public const float Max = 1f;
        public const float Step = 0.1f;

        /// <summary>The same step as a double, for the money: 0.1 exactly as written.</summary>
        private const double StepD = 0.1;

        /// <summary>The most steps one advice proposes at once. A choice of the mod, as <c>MaxTaxRaise</c>.</summary>
        public const int MaxSteps = 2;

        /// <summary>
        /// How close the game's income must be to the rate times the tiles for it to be the new rate's income (the game updates the income
        /// at the end of a loop over the lots, after a change): 15 %, or 1 money when the figures are small.
        /// </summary>
        public const double SettledGap = 0.15;

        /// <summary>
        /// The figures of the land tax are shown. False: the advice keeps only the rate, and the card of spare cash is not shown. A switch
        /// for the case that a measure in the game does not match the figures.
        /// </summary>
        public const bool ShowFigures = true;

        /// <summary>The money a step brings: the lot tiles times the step. Null without tiles, or with none.</summary>
        public static double? PerStep(LandTaxLine t) => t?.Tiles is int n && n > 0 ? Math.Round(n * StepD, 6) : (double?)null;

        /// <summary>True when the income is the one of the current rate: |income - tiles x rate| within the gap. False without tiles.</summary>
        public static bool Settled(LandTaxLine t)
        {
            if (t?.Tiles is not int n || n < 0 || double.IsNaN(t.Income) || double.IsInfinity(t.Income) || float.IsNaN(t.Rate))
            {
                return false;
            }
            double expected = n * (double)t.Rate;
            return Math.Abs(t.Income - expected) <= SettledGap * Math.Max(1.0, expected);
        }

        /// <summary>True when the rate is above the neutral one (0.5), with a small margin for the float.</summary>
        public static bool AboveNeutral(LandTaxLine t) => t != null && t.Rate > Neutral + 0.001f;

        /// <summary>
        /// The raise that covers part of a deficit: whole steps up to <paramref name="need"/> a month, at most <see cref="MaxSteps"/>, and never
        /// above <see cref="Max"/>. At least one step when there is a need. Null: no figures, not settled, no need, or no room.
        /// </summary>
        public static LandTaxRaise RaiseFor(FinanceSnapshot f, double need, bool figures = ShowFigures)
        {
            if (!figures || f?.LandTax is not LandTaxLine t || PerStep(t) is not double per || !Settled(t) || need <= 0.0 || double.IsNaN(need))
            {
                return null;
            }
            int room = (int)Math.Floor((Max - t.Rate) / StepD + 1e-6);
            int wanted = Math.Max(1, (int)Math.Floor(need / per));
            int steps = Math.Min(MaxSteps, Math.Min(room, wanted));
            if (steps <= 0)
            {
                return null;
            }
            double to = Math.Round(Math.Min(Max, t.Rate + steps * StepD), 1);
            return new LandTaxRaise(Math.Round(t.Rate, 1), to, Math.Round(steps * per, 6));
        }

        /// <summary>
        /// The cut back to the neutral rate of an above-neutral tax, and what it costs a month: the tiles times the rate above neutral.
        /// Null: not above neutral, not settled, no tiles, or the figures are not shown.
        /// </summary>
        public static LandTaxCut CutToNeutral(FinanceSnapshot f, bool figures = ShowFigures)
        {
            if (!figures || f?.LandTax is not LandTaxLine t || PerStep(t) is null || !Settled(t) || !AboveNeutral(t))
            {
                return null;
            }
            double cost = Math.Round(t.Tiles.Value * ((double)Math.Round(t.Rate, 1) - Neutral), 2);   // the rate is in steps of 0.1: no float noise
            return new LandTaxCut(Math.Round(t.Rate, 1), Neutral, cost);
        }
    }
}
