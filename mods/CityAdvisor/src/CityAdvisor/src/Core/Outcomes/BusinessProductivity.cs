using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The brakes of a business's productivity (1.7.0 C3). None: no brake with 2 points or more.</summary>
    public enum BusinessBrake
    {
        None,
        NoWorkers,      // 0 workers or 0 jobs: the productivity is 0
        Jobs,           // Empty jobs
        Education,      // Education of the workers
        Quality,        // Quality of life of the workers
        Taxes,          // Tax of the sector
        Environment,    // Surroundings (parks, trees)
        Rent,           // Rent of the property
        Security,       // Police cover
        Delivery,       // Long deliveries
        Utilities,      // Power, water or sewage
    }

    /// <summary>The game's own numbers of one business (LotRealtime and LotData). The reader fills them; this code only computes.</summary>
    public sealed class BusinessFacts
    {
        public int Workers;
        public int Jobs;
        public double Productivity;      // data.productivity: the value before the utilities
        public double UtilityMultiplier; // realtime.utilityMultiplier: 0 to 1
        public double LaborSupply;       // realtime.laborSupply: 0 to 100
        public double Education;         // realtime.workforceEducation
        public double WageAffordability; // realtime.workforceWageAffordability
        public double Quality;           // realtime.workforceQoL
        public double Cost;              // realtime.cost
        public double Tax;               // realtime.tax
        public double Environment;       // realtime.environment
        public double Rent;              // realtime.propertyRent
        public double Security;          // realtime.security
        public double DeliverySeconds;   // realtime.deliverySeconds
        public double Workforce;         // realtime.workforce: M × T as the game computes it
        public int GameHindrance = -1;   // realtime.productivityHindrance: the cause the game's panel names (0 education, 1 quality of life, 2 taxes)
    }

    /// <summary>One brake and the points it takes from the productivity.</summary>
    public readonly struct BusinessLoss
    {
        public BusinessLoss(BusinessBrake brake, double points)
        {
            Brake = brake;
            Points = points;
        }

        public BusinessBrake Brake { get; }
        public double Points { get; }
    }

    /// <summary>
    /// The productivity line of a business (1.7.0 C3): the number out of 100, the brakes with their points, and the main brake.
    /// It is information apart from the list: it never says the business cannot grow. Pure code.
    /// </summary>
    public static class BusinessProductivity
    {
        /// <summary>The brake must take at least this many points to be shown as the main one.</summary>
        public const double MinMainPoints = 2.0;

        /// <summary>The self-check tolerance: M × T and the game's workforce must match within this (1.7.0 C3).</summary>
        public const double SelfCheckTolerance = 1.0;

        /// <summary>The productivity out of 100, as the game shows it: data.productivity × utilityMultiplier, clamped and rounded.</summary>
        public static int Score(BusinessFacts f)
        {
            if (f == null) { throw new ArgumentNullException(nameof(f)); }
            if (f.Workers < 1 || f.Jobs < 1)
            {
                return 0;
            }
            double value = f.Productivity * f.UtilityMultiplier;
            return (int)Math.Round(Math.Max(0, Math.Min(100, value)), MidpointRounding.AwayFromZero);
        }

        /// <summary>M: the workforce score before the labour supply, from the game's formula (LotUtils.UpdateBusinessProductivity).</summary>
        public static double WorkforceM(BusinessFacts f)
        {
            return ((f.Education * 0.55 + f.WageAffordability * 0.1 + f.Quality * 0.4) * 0.7) + f.Cost * 0.3;
        }

        /// <summary>T: the labour supply as a fraction.</summary>
        public static double LaborT(BusinessFacts f) => f.LaborSupply / 100.0;

        /// <summary>
        /// The points each brake takes (1.7.0 C3). With no workers or no jobs the only brake is NoWorkers.
        /// The order is the one of the table of the design; the main brake is chosen by <see cref="MainBrake"/>.
        /// </summary>
        public static IReadOnlyList<BusinessLoss> Losses(BusinessFacts f)
        {
            if (f == null) { throw new ArgumentNullException(nameof(f)); }
            if (f.Workers < 1 || f.Jobs < 1)
            {
                return new[] { new BusinessLoss(BusinessBrake.NoWorkers, 0) };
            }
            double m = WorkforceM(f);
            double t = LaborT(f);
            return new[]
            {
                new BusinessLoss(BusinessBrake.Jobs, 0.7 * m * (1 - t)),
                new BusinessLoss(BusinessBrake.Education, 0.2695 * (100 - f.Education) * t),
                new BusinessLoss(BusinessBrake.Quality, 0.196 * (100 - f.Quality) * t),
                new BusinessLoss(BusinessBrake.Taxes, 0.105 * (100 - f.Tax) * t),
                new BusinessLoss(BusinessBrake.Environment, 0.2 * (100 - f.Environment)),
                new BusinessLoss(BusinessBrake.Rent, 0.1 * (100 - f.Rent)),
                new BusinessLoss(BusinessBrake.Security, 0.1 * (100 - f.Security)),
                new BusinessLoss(BusinessBrake.Delivery, Clamp01((f.DeliverySeconds - 400) / 1600.0) * 30),
                new BusinessLoss(BusinessBrake.Utilities, (1 - f.UtilityMultiplier) * f.Productivity),
            };
        }

        /// <summary>
        /// The main brake: the one that takes the most points, if it takes at least <see cref="MinMainPoints"/>. Null when none does
        /// (the card then shows the number only). With no workers the main brake is NoWorkers.
        /// </summary>
        public static BusinessLoss? MainBrake(BusinessFacts f)
        {
            IReadOnlyList<BusinessLoss> losses = Losses(f);
            if (losses.Count == 1 && losses[0].Brake == BusinessBrake.NoWorkers)
            {
                return losses[0];
            }
            BusinessLoss? best = null;
            foreach (BusinessLoss loss in losses)
            {
                if (best == null || loss.Points > best.Value.Points)
                {
                    best = loss;
                }
            }
            return best != null && best.Value.Points >= MinMainPoints ? best : (BusinessLoss?)null;
        }

        /// <summary>The game's panel names a cause below this productivity (WealthProgress); from it up, it says that all is well.</summary>
        public const double GameCauseBelow = 80.0;

        /// <summary>
        /// The cause the game's own panel names, with its points, when it is not the main brake. The game compares three causes only
        /// (education, quality of life and taxes), so the card says why the two are not the same. Null: the game names none, or the same.
        /// </summary>
        public static BusinessLoss? OtherGameCause(BusinessFacts f)
        {
            if (f == null) { throw new ArgumentNullException(nameof(f)); }
            if (f.Workers < 1 || f.Jobs < 1 || f.Productivity * f.UtilityMultiplier >= GameCauseBelow)
            {
                return null;
            }
            BusinessBrake named = f.GameHindrance switch
            {
                0 => BusinessBrake.Education,
                1 => BusinessBrake.Quality,
                2 => BusinessBrake.Taxes,
                _ => BusinessBrake.None,
            };
            BusinessLoss? main = MainBrake(f);
            if (named == BusinessBrake.None || main == null || main.Value.Brake == named)
            {
                return null;
            }
            foreach (BusinessLoss loss in Losses(f))
            {
                if (loss.Brake == named)
                {
                    return loss;
                }
            }
            return null;
        }

        /// <summary>
        /// The self-check (1.7.0 C3): |M × T − workforce| below the tolerance. False: the formula here is not the game's.
        /// Warm-up readings do not count (the caller skips them).
        /// </summary>
        public static bool SelfCheckAgrees(BusinessFacts f)
        {
            if (f == null) { throw new ArgumentNullException(nameof(f)); }
            return Math.Abs(WorkforceM(f) * LaborT(f) - f.Workforce) < SelfCheckTolerance;
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
