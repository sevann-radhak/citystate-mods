using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.City
{
    /// <summary>The game's numbers P2 needs, read once per scan. Null in CityOverview.Classes when not read.</summary>
    public sealed record ClassPotentials(int Population, float Informal, float Low, float Middle, float High)
    {
        public float Total => Informal + Low + Middle + High;
    }

    /// <summary>One class now: its demand and its people (Estate.demand, Estate.population).</summary>
    public sealed record ClassNow(HomeClass Class, float Demand, int Population);

    /// <summary>Where the demand of a class goes. The first state that applies, from the worst.</summary>
    public enum ClassState
    {
        Stable,

        /// <summary>The demand goes below 0, but no home is at risk in the next <see cref="ClassMath.HorizonDays"/> days.</summary>
        Falling,

        /// <summary>The smallest homes of the class can go down to the class below.</summary>
        DowngradeRisk,

        /// <summary>The game can abandon homes of the class.</summary>
        AbandonRisk,
    }

    /// <summary>One class: its people and demand now, what the wealth of the city supports, and what comes next. Not rounded.</summary>
    public sealed record ClassLine(HomeClass Class, int Population, float Demand, float Supported, float Destination,
        float DailyStep, ClassState State, float? DaysToDowngrade, float? DaysToAbandon,
        float JustifiedShare, IReadOnlyList<HomeWealthInput> FirstToFall);

    /// <summary>
    /// The potential of each income class against its people (P2). The daily move is the game's own
    /// (Economy.MoveDemandBetweenClasses, checked 2026-12-19). 1.3.2 F6: the demand that migration adds each day
    /// (<see cref="Migration"/>, the game's residential demand of GAME-MECHANICS-economy §9) is added to the destination, with the
    /// unemployment and the quality of life of today. Pure.
    /// </summary>
    public static class ClassMath
    {
        /// <summary>The part of the gap the demand moves each day.</summary>
        public const float DailyRate = 0.006f;

        /// <summary>The margin of Economy.DemandTooLowForThisLot: the game abandons below -(occupants + 60).</summary>
        public const float AbandonMargin = 60f;

        public const int HorizonDays = 120;
        private const int FirstToFallCount = 5;

        /// <summary>People of the city (with the demands) for each person of potential. Null without potential.</summary>
        public static float? Scale(ClassPotentials p, ClassNow low, ClassNow middle, ClassNow high)
        {
            return p.Total <= 0f ? (float?)null : (p.Total + low.Demand + middle.Demand + high.Demand) / p.Total;
        }

        /// <summary>The people of a class that the wealth of the city supports.</summary>
        public static float Supported(ClassPotentials p, HomeClass c, float scale) => PotentialOf(p, c) * scale;

        /// <summary>
        /// The demand the class moves to while nothing else changes. 1.3.2 F6: plus the migration of the class, which is a daily
        /// amount: divided by the daily rate it is the demand it adds in the long run (0 when not given).
        /// </summary>
        public static float Destination(ClassPotentials p, ClassNow now, float scale, float migration = 0f) =>
            Supported(p, now.Class, scale) - now.Population + migration / DailyRate;

        /// <summary>
        /// 1.3.2 F6: the residential demand that migration adds each day (GAME-MECHANICS-economy §9): the base of the population (3 at
        /// 1 000 residents to 9 at 200 000, smoothstep), times the unemployment factor, times (1 + (QoL - 50) / 100) when positive,
        /// times the share of the class (low: lerp(1, 0.8, QoL); middle: lerp(0, 0.2, QoL); high: 0). The unemployment is the shown one.
        /// </summary>
        public static float Migration(HomeClass c, int population, float shownUnemployment, float qol)
        {
            if (c == HomeClass.High)
            {
                return 0f;
            }

            float t = Math.Clamp((population - 1000f) / (200000f - 1000f), 0f, 1f);
            float baseDemand = 3f + ((9f - 3f) * t * t * (3f - (2f * t)));   // smoothstep from 3 to 9

            float factor = UnemploymentFactor(shownUnemployment);
            // The game's floors: 0.3 under 2 000 residents, -1 under 6 000 (the stronger one applies).
            factor = Math.Max(factor, population < 2000 ? 0.3f : population < 6000 ? -1f : float.MinValue);

            float product = baseDemand * factor;
            if (product > 0f)
            {
                product *= 1f + ((qol - 50f) / 100f);
            }

            float qolShare = Math.Clamp(qol / 100f, 0f, 1f);
            float share = c == HomeClass.Low ? Lerp(1f, 0.8f, qolShare) : Lerp(0f, 0.2f, qolShare);
            return product * share;
        }

        /// <summary>The unemployment factor: 4 at 0 %, 3 at 3 %, 0 at 12 %, -6 at 40 % and above (linear between).</summary>
        public static float UnemploymentFactor(float unemployment)
        {
            float u = Math.Max(0f, unemployment);
            if (u <= 3f)
            {
                return Lerp(4f, 3f, u / 3f);
            }
            if (u <= 12f)
            {
                return Lerp(3f, 0f, (u - 3f) / 9f);
            }
            return u <= 40f ? Lerp(0f, -6f, (u - 12f) / 28f) : -6f;
        }

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        /// <summary>The change of the demand in the next day.</summary>
        public static float DailyStep(float demand, float destination) => DailyRate * (destination - demand);

        /// <summary>Days until the demand reaches the limit. 0: it is there already. Null: it never gets there.</summary>
        public static float? DaysTo(float demand, float destination, float limit)
        {
            if (demand <= limit)
            {
                return 0f;
            }
            if (destination >= limit)
            {
                return null;
            }
            return (float)(Math.Log((limit - destination) / (demand - destination)) / Math.Log(1.0 - DailyRate));
        }

        /// <summary>
        /// The state of a class. minOccupants: smallest home of the class (null: no home, the state is Stable).
        /// minOccupantsNoDown: smallest home that cannot go down (null: use minOccupants).
        /// </summary>
        public static ClassState StateOf(HomeClass c, float demand, float destination, int? minOccupants, int? minOccupantsNoDown)
        {
            if (minOccupants == null)
            {
                return ClassState.Stable;
            }
            if (Reached(demand, destination, AbandonLimit(minOccupants.Value, minOccupantsNoDown)))
            {
                return ClassState.AbandonRisk;
            }
            if (c != HomeClass.Low && Reached(demand, destination, DownLimit(minOccupants.Value)))
            {
                return ClassState.DowngradeRisk;
            }
            return destination < 0f && destination < demand - 1f ? ClassState.Falling : ClassState.Stable;
        }

        /// <summary>The three classes, low to high. Null when a part was not read or the city has no potential.</summary>
        public static IReadOnlyList<ClassLine> Evaluate(ClassPotentials p, ClassNow low, ClassNow middle, ClassNow high,
            IReadOnlyList<HomeWealthInput> homes, float lowMigration = 0f, float middleMigration = 0f, float highMigration = 0f)
        {
            if (p == null || low == null || middle == null || high == null || homes == null || !(Scale(p, low, middle, high) is float scale))
            {
                return null;
            }
            return new[]
            {
                LineOf(p, low, scale, homes, lowMigration), LineOf(p, middle, scale, homes, middleMigration), LineOf(p, high, scale, homes, highMigration),
            };
        }

        private static ClassLine LineOf(ClassPotentials p, ClassNow now, float scale, IReadOnlyList<HomeWealthInput> homes, float migration)
        {
            List<HomeWealthInput> own = homes.Where(h => h.Class == now.Class).ToList();
            int? smallest = null, smallestNoDown = null;
            double residents = 0.0, justified = 0.0;
            foreach (HomeWealthInput h in own)
            {
                smallest = Math.Min(smallest ?? int.MaxValue, h.Occupants);
                if (!h.LowerClassAllowed)
                {
                    smallestNoDown = Math.Min(smallestNoDown ?? int.MaxValue, h.Occupants);
                }
                residents += h.Residents;
                justified += h.Residents * (double)HomeWealth.OwnClassShare(now.Class, h.GameWealth, p.Population);
            }

            float destination = Destination(p, now, scale, migration);
            float? daysDown = null, daysAbandon = null;
            if (smallest is int min)
            {
                daysDown = now.Class == HomeClass.Low ? (float?)null : DaysTo(now.Demand, destination, DownLimit(min));
                daysAbandon = DaysTo(now.Demand, destination, AbandonLimit(min, smallestNoDown));
            }
            return new ClassLine(now.Class, now.Population, now.Demand, Supported(p, now.Class, scale), destination,
                DailyStep(now.Demand, destination), StateOf(now.Class, now.Demand, destination, smallest, smallestNoDown),
                daysDown, daysAbandon, residents > 0.0 ? (float)(justified / residents) : 0f,
                own.OrderBy(h => h.GameWealth).ThenBy(h => h.LotIndex).Take(FirstToFallCount).ToList());
        }

        private static float PotentialOf(ClassPotentials p, HomeClass c) => c switch
        {
            HomeClass.Low => p.Low,
            HomeClass.Middle => p.Middle,
            _ => p.High,
        };

        private static float DownLimit(int minOccupants) => -minOccupants;

        private static float AbandonLimit(int minOccupants, int? minOccupantsNoDown) => -((minOccupantsNoDown ?? minOccupants) + AbandonMargin);

        /// <summary>Below the limit now (compared as the game does, in whole people), or there within the horizon.</summary>
        private static bool Reached(float demand, float destination, float limit)
        {
            return (int)demand < limit || DaysTo(demand, destination, limit) <= HorizonDays;
        }
    }
}
