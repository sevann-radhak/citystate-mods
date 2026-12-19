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
    /// (Economy.MoveDemandBetweenClasses, checked 2026-12-19); the demand that migration adds each day is not in it. Pure.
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

        /// <summary>The demand the class moves to while nothing else changes.</summary>
        public static float Destination(ClassPotentials p, ClassNow now, float scale) => Supported(p, now.Class, scale) - now.Population;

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
            IReadOnlyList<HomeWealthInput> homes)
        {
            if (p == null || low == null || middle == null || high == null || homes == null || !(Scale(p, low, middle, high) is float scale))
            {
                return null;
            }
            return new[] { LineOf(p, low, scale, homes), LineOf(p, middle, scale, homes), LineOf(p, high, scale, homes) };
        }

        private static ClassLine LineOf(ClassPotentials p, ClassNow now, float scale, IReadOnlyList<HomeWealthInput> homes)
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

            float destination = Destination(p, now, scale);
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
