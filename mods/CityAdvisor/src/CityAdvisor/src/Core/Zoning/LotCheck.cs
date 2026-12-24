using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>What is missing in the lines Access and Utilities. It chooses the action.</summary>
    [Flags]
    public enum LotMissing
    {
        None = 0,
        Road = 1,
        DryLand = 2,
        Power = 4,
        Water = 8,
    }

    /// <summary>What keeps the new building too small (line HalfKept). It chooses the action.</summary>
    public enum HalfLimit
    {
        None,
        Demand,     // A taller building fits the land, but the demand is not enough for it
        Zone,       // The maximum floors of the zone
        Land,       // The land value does not pay for more floors
    }

    /// <summary>
    /// The facts of one zoned class on a lot. The game gives them (Game/LotCheckReader, design 4.9); this code only puts them in order.
    /// </summary>
    public sealed class ClassFacts
    {
        public string Estate;            // Class code: LC, MC, UC, ...
        public int Demand;               // Demand of the class now
        public int Required;             // Minimum demand the game asks for this lot (RequiredDemand)
        public bool DemandOk;            // The demand is enough for the smallest building of the zone
        public bool TooLarge;            // Required is more than the class's maximum demand. It only chooses the action of a demand that fails
        public double LandNow;           // Land value of the lot now
        public double LandNeeded;        // Land value the class asks for (minLandValue; upgrade: also the one of the building of now)
        public bool LandOk;              // The land is not too low
        public int FitPer100;            // Tries out of 100 in which the land fits the class (LandFit)
        public int FitSide;              // With no fit: -1 the land is too cheap for the class, 1 too expensive

        // Upgrade only
        public bool WealthOk;            // The homes have the wealth to move up to this class
        public double WealthNeeded;      // 41 or 71; 70 from low income straight to high income
        public bool HalfKept;            // The new building keeps at least half of the residents
        public HalfLimit HalfLimit;      // Why it does not
    }

    /// <summary>What the game says about an empty lot (design 4.2, first list).</summary>
    public sealed class EmptyLotFacts
    {
        public LotMissing Missing;       // Road, dry land, power and water that are missing
        public IReadOnlyList<ClassFacts> Classes = Array.Empty<ClassFacts>();   // Classes allowed on the lot
    }

    /// <summary>What the game says about a home that might move up a class (design 4.2, second list).</summary>
    public sealed class UpgradeFacts
    {
        public bool HasHigherClass;      // Low and middle income homes. High income homes and businesses do not change class: no list
        public string NextEstate;        // The class above this one: its name is shown when the zone allows no higher class
        public LotMissing Missing;
        public int MonthsSinceWork;      // Months since the last construction work on the lot
        public int MonthsNeeded = LotCheck.UpgradeWaitMonths;
        public double WealthNow;
        public bool WealthOk;            // For NextEstate: used when the zone allows no higher class
        public double WealthNeeded;
        public bool ZoneTooLow;          // The zone allows fewer floors than the building has: the game then never moves it up
        public IReadOnlyList<ClassFacts> Higher = Array.Empty<ClassFacts>();   // Higher classes allowed on the lot
    }

    /// <summary>The steps of the list. Each step is one fact of the game.</summary>
    public enum LotCheckStep
    {
        Access,          // Road, no flood
        Utilities,       // Power and water enough in the city
        Wait,            // Upgrade and growth: 3 months since the last work
        ZoneFloors,      // Growth: the zone allows the height the business needs (1.7.0 C2)
        Wealth,          // Upgrade: the homes have the wealth of the higher class
        ClassAllowed,    // Upgrade: a higher class is allowed in the zone. Empty lot: shown only when no class is allowed
        Demand,          // The class has demand for this lot
        LandMin,         // The land value reaches the minimum
        LandFit,         // The land fits the class in some of the game's tries
        HalfKept,        // Upgrade: the new building keeps at least half of the residents
    }

    /// <summary>One line of the list. Now and Needed are the numbers the text shows (0 when the step has none).</summary>
    public sealed class LotCheckRow
    {
        public LotCheckStep Step;
        public bool Met;
        public string Estate;            // The class the line is about. Null when it is about none
        public double Now;
        public double Needed;
        public LotMissing Missing;       // Access and Utilities
        public bool TooLarge;            // Demand: the lot is too large for the demand the class can reach
        public bool ZoneTooLow;          // LandMin: the cause is the maximum floors of the zone
        public int Fit;                  // LandFit: tries out of 100
        public int FitSide;              // LandFit with 0 tries: -1 too cheap, 1 too expensive
        public HalfLimit HalfLimit;      // HalfKept
        public bool Growth;              // The row of a built business: it keeps its class, so no action asks for another class
        public bool ZoneCanRise;         // Growth, LandFit: the maximum floors of the zone can go up
    }

    /// <summary>
    /// What the game says about a built business that might grow in height (1.7.0 C2). Null-free numbers; the reader fills them.
    /// </summary>
    public sealed class GrowthFacts
    {
        public string Estate;            // Sector code: BR, BO, BI, AR, AO, AI
        public LotMissing Missing;       // Road, dry land, power and water that are missing
        public int MonthsSinceWork;      // Months since the last construction work on the lot
        public int MonthsNeeded = LotCheck.UpgradeWaitMonths;
        public bool MaxHeight;           // The target height is more than the maximum of the sector: no list
        public int ZoneMax;              // The maximum floors of the zone (and the sector's maximum)
        public int Target;               // The first floors of the game's series that reach 1.5 times the floors of now
        public double LandNow;           // Land value of the lot now
        public double LandNeeded;        // LandValueNeeded(sector, target); the sector's minimum when the target is the zone's minimum
        public bool LandOk;              // The land reaches LandNeeded. The zone is not in it: ZoneFloors says that (the rule check compares both with the game)
        public int Demand;               // Demand of the sector now
        public int DemandNeeded;         // max(1, occupants of the building − 30 − occupants of now), the smallest of the heights that count as growth
        public bool DemandOk;            // The demand reaches DemandNeeded
        public bool ZoneCanRise;         // The sector allows more floors than the zone: raising the zone helps
        public int FitPer100;            // Tries out of 100 in which the land fits the sector (LandFit)
        public int FitSide;              // With no fit: -1 the land is too cheap for the sector, 1 too expensive
    }

    /// <summary>The list of one lot. FirstFailing is the index of the first line not met; -1 when all are met.</summary>
    public sealed class LotCheckResult
    {
        public bool Empty;
        public bool Growth;              // The list of a business that might grow (1.7.0 C2)
        public bool MaxHeight;           // Growth: the sector has no taller building for this lot: the note says so, no list
        public IReadOnlyList<LotCheckRow> Rows = Array.Empty<LotCheckRow>();
        public int FirstFailing = -1;

        public LotCheckRow FirstFailingRow => FirstFailing >= 0 ? Rows[FirstFailing] : null;

        /// <summary>False for buildings with no list (businesses and high income homes do not move up a class).</summary>
        public bool HasList => Rows.Count > 0;

        /// <summary>True when every line is met: the lot waits for its turn. Never true without a list.</summary>
        public bool ReadyToBuild => HasList && FirstFailing < 0;

        /// <summary>Whether a line is met; null when the list does not have it.</summary>
        public bool? Met(LotCheckStep step)
        {
            foreach (LotCheckRow row in Rows)
            {
                if (row.Step == step)
                {
                    return row.Met;
                }
            }
            return null;
        }
    }

    /// <summary>Puts the game's facts in the order of design 4.2 and 4.9. Pure code.</summary>
    public static class LotCheck
    {
        /// <summary>The months the game waits between two works on a lot (GodLoop). A copy: <see cref="LotCheckGuard.QueueAgrees"/> watches it.</summary>
        public const int UpgradeWaitMonths = 3;

        /// <summary>The list of an empty lot. The class with the most lines met is shown when more than one is allowed.</summary>
        public static LotCheckResult ForEmptyLot(EmptyLotFacts facts)
        {
            if (facts == null)
            {
                throw new ArgumentNullException(nameof(facts));
            }

            List<LotCheckRow> rows = General(facts.Missing);
            ClassFacts best = Furthest(facts.Classes, false);
            if (best == null)
            {
                rows.Add(new LotCheckRow { Step = LotCheckStep.ClassAllowed });
            }
            else
            {
                AddClassRows(rows, best, false);
            }
            return Finish(true, rows);
        }

        /// <summary>The list of a home that might move up a class. Other buildings have no list (empty result).</summary>
        public static LotCheckResult ForUpgrade(UpgradeFacts facts)
        {
            if (facts == null)
            {
                throw new ArgumentNullException(nameof(facts));
            }
            if (!facts.HasHigherClass)
            {
                return Finish(false, new List<LotCheckRow>());
            }

            ClassFacts best = Furthest(facts.Higher, true);
            List<LotCheckRow> rows = General(facts.Missing);
            rows.Add(new LotCheckRow { Step = LotCheckStep.Wait, Met = facts.MonthsSinceWork >= facts.MonthsNeeded, Now = facts.MonthsSinceWork, Needed = facts.MonthsNeeded });
            rows.Add(new LotCheckRow { Step = LotCheckStep.Wealth, Met = best?.WealthOk ?? facts.WealthOk, Now = facts.WealthNow, Needed = best?.WealthNeeded ?? facts.WealthNeeded });
            rows.Add(new LotCheckRow { Step = LotCheckStep.ClassAllowed, Met = best != null, Estate = best?.Estate ?? facts.NextEstate });
            if (best != null)
            {
                AddClassRows(rows, best, facts.ZoneTooLow);
                rows.Add(new LotCheckRow { Step = LotCheckStep.HalfKept, Met = best.HalfKept, Estate = best.Estate, HalfLimit = best.HalfLimit });
            }
            return Finish(false, rows);
        }

        /// <summary>
        /// 1.7.0 C2: the list of a built business that might grow. Order: road and dry land, utilities, 3 months, the zone's floors,
        /// the land, the demand, and the fit of the land. When the sector has no taller building here, the result has no rows.
        /// </summary>
        public static LotCheckResult ForGrowth(GrowthFacts facts)
        {
            if (facts == null)
            {
                throw new ArgumentNullException(nameof(facts));
            }
            if (facts.MaxHeight)
            {
                return new LotCheckResult { Growth = true, MaxHeight = true };
            }

            List<LotCheckRow> rows = General(facts.Missing);
            rows.Add(new LotCheckRow { Step = LotCheckStep.Wait, Met = facts.MonthsSinceWork >= facts.MonthsNeeded, Now = facts.MonthsSinceWork, Needed = facts.MonthsNeeded });
            rows.Add(new LotCheckRow { Step = LotCheckStep.ZoneFloors, Met = facts.Target <= facts.ZoneMax, Estate = facts.Estate, Now = facts.ZoneMax, Needed = facts.Target });
            rows.Add(new LotCheckRow { Step = LotCheckStep.LandMin, Met = facts.LandOk, Estate = facts.Estate, Now = ShownNow(facts.LandNow, facts.LandNeeded, facts.LandOk), Needed = facts.LandNeeded });
            rows.Add(new LotCheckRow { Step = LotCheckStep.Demand, Met = facts.DemandOk, Estate = facts.Estate, Now = ShownNow(facts.Demand, facts.DemandNeeded, facts.DemandOk), Needed = facts.DemandNeeded });
            rows.Add(new LotCheckRow { Step = LotCheckStep.LandFit, Met = facts.FitPer100 > 0, Estate = facts.Estate, Fit = facts.FitPer100, FitSide = facts.FitSide, Growth = true, ZoneCanRise = facts.ZoneCanRise });
            LotCheckResult result = Finish(false, rows);
            result.Growth = true;
            return result;
        }

        /// <summary>
        /// The number of now for a line. A line not met never reads "40 now, 40 needed" because of the rounding: it then shows one less.
        /// </summary>
        public static double ShownNow(double now, double needed, bool met)
        {
            double shown = Math.Round(now, MidpointRounding.AwayFromZero), limit = Math.Round(needed, MidpointRounding.AwayFromZero);
            return !met && shown >= limit ? limit - 1 : now;
        }

        /// <summary>
        /// 1.7.0 C2: the first floors of the game's series, from <paramref name="start"/> with <paramref name="next"/> (EstateUtils.NextFloors),
        /// that reach 1.5 times the floors of now. Integer form: 2 × floors ≥ 3 × now. The series always grows, so the loop ends.
        /// </summary>
        public static int TargetFloors(int floorsNow, int start, Func<int, int> next)
        {
            if (next == null)
            {
                throw new ArgumentNullException(nameof(next));
            }
            int floors = start;
            for (int steps = 0; steps < 200 && 2 * floors < 3 * floorsNow; steps++)
            {
                int after = next(floors);
                if (after <= floors)
                {
                    break;
                }
                floors = after;
            }
            return floors;
        }

        /// <summary>
        /// The fit of a lot for one class, from the five rolls of the game: a roll of -2 is 12.5 of 100 tries, -1, 0 and 1 are 25 each,
        /// and 2 is 12.5. <paramref name="fitsByRoll"/> holds, for rolls -2 to 2, whether the bracket gap is 0 (the class fits).
        /// </summary>
        public static int FitPer100(IReadOnlyList<bool> fitsByRoll)
        {
            if (fitsByRoll == null || fitsByRoll.Count != 5)
            {
                throw new ArgumentException("Five rolls are needed: -2, -1, 0, 1 and 2.", nameof(fitsByRoll));
            }
            double[] weight = { 12.5, 25, 25, 25, 12.5 };
            double sum = 0;
            for (int i = 0; i < 5; i++)
            {
                if (fitsByRoll[i])
                {
                    sum += weight[i];
                }
            }
            return (int)Math.Round(sum, MidpointRounding.AwayFromZero);
        }

        /// <summary>The class with the most lines met in a row; the first one when two are equal. Null without classes.</summary>
        private static ClassFacts Furthest(IReadOnlyList<ClassFacts> classes, bool upgrade)
        {
            ClassFacts best = null;
            int bestProgress = -1;
            foreach (ClassFacts c in classes ?? Array.Empty<ClassFacts>())
            {
                bool[] lines = upgrade
                    ? new[] { c.WealthOk, c.DemandOk, c.LandOk, c.FitPer100 > 0, c.HalfKept }
                    : new[] { c.DemandOk, c.LandOk, c.FitPer100 > 0 };
                int progress = 0;
                while (progress < lines.Length && lines[progress])
                {
                    progress++;
                }
                if (progress > bestProgress)
                {
                    best = c;
                    bestProgress = progress;
                }
            }
            return best;
        }

        private static List<LotCheckRow> General(LotMissing missing)
        {
            LotMissing access = missing & (LotMissing.Road | LotMissing.DryLand);
            LotMissing utilities = missing & (LotMissing.Power | LotMissing.Water);
            return new List<LotCheckRow>
            {
                new LotCheckRow { Step = LotCheckStep.Access, Met = access == LotMissing.None, Missing = access },
                new LotCheckRow { Step = LotCheckStep.Utilities, Met = utilities == LotMissing.None, Missing = utilities },
            };
        }

        private static void AddClassRows(List<LotCheckRow> rows, ClassFacts c, bool zoneTooLow)
        {
            rows.Add(new LotCheckRow { Step = LotCheckStep.Demand, Met = c.DemandOk, Estate = c.Estate, Now = c.Demand, Needed = c.Required, TooLarge = c.TooLarge });
            // 4.9.4: the game always treats a zone with fewer floors than the building as low land, so this line is not met.
            rows.Add(new LotCheckRow { Step = LotCheckStep.LandMin, Met = c.LandOk && !zoneTooLow, Estate = c.Estate, Now = c.LandNow, Needed = c.LandNeeded, ZoneTooLow = zoneTooLow });
            rows.Add(new LotCheckRow { Step = LotCheckStep.LandFit, Met = c.FitPer100 > 0, Estate = c.Estate, Fit = c.FitPer100, FitSide = c.FitSide });
        }

        private static LotCheckResult Finish(bool empty, List<LotCheckRow> rows)
        {
            return new LotCheckResult { Empty = empty, Rows = rows, FirstFailing = rows.FindIndex(r => !r.Met) };
        }
    }

    /// <summary>
    /// The self-check of the list (design 4.9.6): it compares the list with what the game does with the same lot. Three
    /// contradictions in a row hide the list. Pure code.
    /// </summary>
    public static class LotCheckGuard
    {
        public const int MaxContradictions = 3;

        /// <summary>
        /// The game started a work on the lot, and <paramref name="previous"/> is the list read just before. False: the list said it could
        /// not. Null: no information (another class than the one of the list, or a building that grew without changing class).
        /// Demand and the half of the residents change every day, so they never count.
        /// </summary>
        /// <param name="previous">The last list before the work.</param>
        /// <param name="builtEstate">The class of the new building.</param>
        /// <param name="movedUp">An existing home changed to a higher class. False for an empty lot.</param>
        public static bool? WorkAgrees(LotCheckResult previous, string builtEstate, bool movedUp)
        {
            if (previous == null || !previous.HasList)
            {
                return null;
            }

            bool sameClass = false;
            foreach (LotCheckRow row in previous.Rows)
            {
                switch (row.Step)
                {
                    case LotCheckStep.Access:
                    case LotCheckStep.Utilities:
                    case LotCheckStep.Wait:
                        if (!row.Met)
                        {
                            return false;
                        }
                        break;
                    case LotCheckStep.ClassAllowed:
                        if (!row.Met && (previous.Empty || movedUp))
                        {
                            return false;
                        }
                        break;
                    case LotCheckStep.ZoneFloors:
                        // 1.7.0 C5: a business that grows in its sector must have the floors of the zone.
                        if (previous.Growth && row.Estate == builtEstate)
                        {
                            sameClass = true;
                            if (!row.Met)
                            {
                                return false;
                            }
                        }
                        break;
                    case LotCheckStep.LandMin:
                        if (row.Estate == builtEstate && (previous.Empty || movedUp || previous.Growth))
                        {
                            sameClass = true;
                            if (!row.Met)
                            {
                                return false;
                            }
                        }
                        break;
                    case LotCheckStep.LandFit:   // The draw of the land does not count for a business (C5)
                        if (row.Estate == builtEstate && (previous.Empty || movedUp))
                        {
                            sameClass = true;
                            if (!row.Met)
                            {
                                return false;
                            }
                        }
                        break;
                }
            }
            return sameClass ? true : (bool?)null;
        }

        /// <summary>
        /// Compares the list with the game's own queue (Economy.toDevelop) right after a pass. It watches the copied 3 months, the road
        /// and the flood. Only for a lot that is vacant or built: the game does not queue one with a work in progress.
        /// </summary>
        /// <param name="otherModBuilds">1.7.2: another mod patches Economy.DevelopLot and may keep a lot out of the queue for a time. A lot
        /// that should be in the queue but is not then gives no answer (null), not a contradiction. The other cases do not change.</param>
        public static bool? QueueAgrees(LotCheckResult list, bool inQueue, bool otherModBuilds = false)
        {
            if (list == null || !list.HasList)
            {
                return null;
            }

            bool access = list.Met(LotCheckStep.Access) == true;
            if (list.Growth)
            {
                // 1.7.0 C5: a business queue needs road, 3 months, the zone's floors and the land (the wealth line does not exist here).
                if (inQueue)
                {
                    return access && list.Met(LotCheckStep.Wait) != false && list.Met(LotCheckStep.ZoneFloors) != false && list.Met(LotCheckStep.LandMin) != false;
                }
                bool growable = list.Met(LotCheckStep.Wait) == true && list.Met(LotCheckStep.ZoneFloors) == true && list.Met(LotCheckStep.LandMin) == true;
                return access && growable && !otherModBuilds ? false : (bool?)null;
            }
            if (inQueue)
            {
                return access && list.Met(LotCheckStep.Wait) != false;
            }
            bool shouldBeIn = access && (list.Empty
                || (list.Met(LotCheckStep.Wait) == true && list.Met(LotCheckStep.Wealth) == true && list.Met(LotCheckStep.LandMin) == true));
            return shouldBeIn && !otherModBuilds ? false : (bool?)null;
        }

        /// <summary>
        /// 1.7.0 C5: the rule check of a business list. The list says it grows when the zone allows the floors and the land is enough
        /// (ZoneFloors and LandMin met); the game says it grows when GetLotDensityPotential is above 0 and the land is not too low.
        /// Null when the list has none.
        /// </summary>
        /// <param name="gameSaysGrows">GetLotDensityPotential &gt; 0 and not LandValueIsTooLow.</param>
        public static bool? GrowthRuleAgrees(LotCheckResult list, bool gameSaysGrows)
        {
            if (list == null || !list.HasList || !list.Growth)
            {
                return null;
            }
            bool listSaysGrows = list.Met(LotCheckStep.ZoneFloors) == true && list.Met(LotCheckStep.LandMin) == true;
            return listSaysGrows == gameSaysGrows;
        }

        /// <summary>The new count of contradictions in a row. No information leaves it as it is.</summary>
        public static int Next(int contradictions, bool? agrees)
        {
            return agrees == null ? contradictions : agrees.Value ? 0 : contradictions + 1;
        }

        public static bool Hidden(int contradictions) => contradictions >= MaxContradictions;
    }
}
