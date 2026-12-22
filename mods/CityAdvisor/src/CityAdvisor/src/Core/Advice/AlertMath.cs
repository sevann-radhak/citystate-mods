using System;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>The local part of a lot's land value that is lowest.</summary>
    public enum LandPart
    {
        Security,
        Air,
        Road,
    }

    /// <summary>Numbers of the cards of the game's alerts. Pure functions of what the game gives.</summary>
    public static class AlertMath
    {
        /// <summary>Weights of the sectors in the business job target: (LC, MC, UC) for BR, BO, BI, AR, AO, AI (Economy.ComputeAndAddBusinessDemand).</summary>
        internal static readonly float[][] Weights =
        {
            new[] { 0.33f, 0.25f, 0f },
            new[] { 0.33f, 0.20f, 0f },
            new[] { 0.33f, 0.22f, 0f },
            new[] { 0f, 0.10f, 0.4f },
            new[] { 0f, 0.15f, 0.4f },
            new[] { 0f, 0.08f, 0.2f },
        };

        /// <summary>The jobs that are missing: the unemployed that the free jobs do not take.</summary>
        public static int JobsNeeded(int jobless, int freeJobs) => Math.Max(0, jobless - freeJobs);

        /// <summary>
        /// Jobs that a sector gives for each point of tax less: its target is (a0 LC + a1 MC + a2 UC) × 0.5 × investment, and the
        /// investment falls 1/160 for each point over 2. Zero when the rate is 2 or less, and when the game's investment at this rate
        /// (<paramref name="gameInvestment"/>, null when not read) is not the one of that rule: the number would be wrong (design 2.3).
        /// </summary>
        public static float JobsPerTaxPoint(int sector, float taxRate, float lc, float mc, float uc, float? gameInvestment = null)
        {
            if (taxRate <= 2f || sector < 0 || sector >= Weights.Length
                || CityAdvisor.src.Core.City.FinanceMath.InvestmentMatches(gameInvestment, taxRate) == false)
            {
                return 0f;
            }

            float[] w = Weights[sector];
            return ((w[0] * lc) + (w[1] * mc) + (w[2] * uc)) * 0.5f / 160f;
        }

        /// <summary>The part with the most points lost: security counts 0.15, air 0.2 and road 0.15 of the lot's value score.</summary>
        public static LandPart WeakestPart(float security, float air, float road)
        {
            float s = (100f - security) * 0.15f;
            float a = (100f - air) * 0.2f;
            float r = (100f - road) * 0.15f;
            return a >= s && a >= r ? LandPart.Air : r >= s ? LandPart.Road : LandPart.Security;
        }
    }
}
