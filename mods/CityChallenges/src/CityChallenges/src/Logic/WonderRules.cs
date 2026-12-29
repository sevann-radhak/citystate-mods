using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>Is the wonder's object in the city? Unknown when the game could not read it.</summary>
    public enum WonderPresence { Unknown, Absent, Present }

    /// <summary>The state of one wonder, in the order of the rules: the first that is true.</summary>
    public enum WonderStatus { Unreadable, NotKnown, Locked, NeedsPath, NoMoney, Ready, Building, Complete, Asleep, Closed }

    /// <summary>What the game side gives for one wonder. NaN and -1 mean the value could not be read.</summary>
    public sealed class WonderFacts
    {
        /// <summary>The city month, -1 when not known.</summary>
        public int Month { get; set; } = -1;

        /// <summary>The tax income of the last month.</summary>
        public double TaxIncome { get; set; } = double.NaN;

        /// <summary>The city balance.</summary>
        public double Balance { get; set; } = double.NaN;

        /// <summary>Is the object in the city.</summary>
        public WonderPresence Presence { get; set; }

        /// <summary>Is a real landmark open, with staff. Unknown for the others.</summary>
        public LandmarkOpen Open { get; set; } = LandmarkOpen.Unknown;

        /// <summary>Has the monument an inside view that can be shown (its model and its inside file are there).</summary>
        public bool HasInside { get; set; }
    }

    /// <summary>
    /// The rules of the world wonders: price, stages, state and start. Pure code: no game types.
    /// </summary>
    public static class WonderRules
    {
        /// <summary>The price of a wonder: its months of tax income, but at least its minimum. NaN when the income is not a number.</summary>
        public static double Price(WonderDefinition def, double taxIncome)
        {
            if (def == null) throw new ArgumentNullException("def");
            if (double.IsNaN(taxIncome) || double.IsInfinity(taxIncome)) return double.NaN;
            return Math.Ceiling(Math.Max(def.MinPrice, def.PriceMonths * taxIncome));
        }

        /// <summary>
        /// True when the price was paid: the balance went down by it. When the balance after it could not be read,
        /// a charge without an error counts as paid.
        /// </summary>
        public static bool Paid(double before, double after, double price, bool chargeFailed)
        {
            if (double.IsNaN(before) || !(price > 0)) return false;
            if (double.IsNaN(after)) return !chargeFailed;
            return Math.Abs(before - after - price) < 0.01;
        }

        /// <summary>
        /// True when a record is complete at a month: no stages, a start not known, or the build time has passed.
        /// The one rule of the monuments' income and of the landmarks.
        /// </summary>
        public static bool Complete(WonderDefinition def, WonderRecord record, int month)
        {
            return def.BuildMonths == 0 || record.StartMonth < 0 || month - record.StartMonth >= def.BuildMonths;
        }

        /// <summary>The city months since the start of the wonder, never below zero.</summary>
        public static int Elapsed(WonderRecord record, int month)
        {
            return Math.Max(0, month - record.StartMonth);
        }

        /// <summary>
        /// The stage from 1 to the stage count. A wonder with an unknown start is complete. An unknown month is stage 1.
        /// </summary>
        public static int StageOf(WonderDefinition def, WonderRecord record, int month)
        {
            if (def == null) throw new ArgumentNullException("def");
            if (record == null) throw new ArgumentNullException("record");
            if (record.StartMonth == -1) return def.StageCount;
            if (month == -1) return 1;

            int elapsed = Elapsed(record, month);
            int stage = 1;
            for (int i = 0; i < def.StageMonths.Length; i++)
            {
                if (elapsed >= def.StageMonths[i]) stage = i + 2;
            }
            return stage;
        }

        /// <summary>The months left to the complete wonder. 0 when it is complete.</summary>
        public static int MonthsLeft(WonderDefinition def, WonderRecord record, int month)
        {
            if (StageOf(def, record, month) == def.StageCount) return 0;
            return Math.Max(0, def.BuildMonths - Elapsed(record, month));
        }

        /// <summary>
        /// The state of a wonder. The first check that is true decides.
        /// </summary>
        public static WonderStatus StatusOf(WonderDefinition def, RewardsState state, int medalLevel, WonderFacts facts)
        {
            if (def == null) throw new ArgumentNullException("def");
            if (facts == null) throw new ArgumentNullException("facts");
            if (state == null || !state.Usable) return WonderStatus.Unreadable;

            WonderRecord record = Find(state, def.Id);
            if (record != null && facts.Presence != WonderPresence.Absent)
            {
                if (StageOf(def, record, facts.Month) != def.StageCount) return WonderStatus.Building;
                if (!def.IsLandmark) return WonderStatus.Complete;
                // A landmark of another path sleeps (R7); a closed real one is closed (R10). Asleep first.
                if (state.Path != def.Path) return WonderStatus.Asleep;
                if (def.IsReal && facts.Open == LandmarkOpen.Closed) return WonderStatus.Closed;
                return WonderStatus.Complete;
            }
            if (record == null && facts.Presence == WonderPresence.Present) return WonderStatus.Complete;

            if (PathsRules.EffectiveLevel(state, medalLevel) < def.Level) return WonderStatus.Locked;
            // A landmark of another path is not shown (R1): its state is NeedsPath, and the card stays hidden.
            if (def.NeedsPath && (state.Path == null || (def.IsLandmark && state.Path != def.Path))) return WonderStatus.NeedsPath;

            double price = Price(def, facts.TaxIncome);
            if (facts.Presence == WonderPresence.Unknown || facts.Month == -1 || double.IsNaN(price) || double.IsNaN(facts.Balance))
                return WonderStatus.NotKnown;
            if (facts.Balance < price) return WonderStatus.NoMoney;
            return WonderStatus.Ready;
        }

        /// <summary>Starts the wonder in the city: replaces an old record of its id, and notes that it was asked for.</summary>
        public static void Start(RewardsState state, string id, int month)
        {
            if (state == null) throw new ArgumentNullException("state");
            WonderRecord old = Find(state, id);
            if (old != null) state.Wonders.Remove(old);
            state.Wonders.Add(new WonderRecord { Id = id, StartMonth = month });
            if (!state.AskedWonders.Contains(id)) state.AskedWonders.Add(id);
        }

        /// <summary>The record of a wonder id, or null when the city has none.</summary>
        public static WonderRecord Find(RewardsState state, string id)
        {
            foreach (WonderRecord record in state.Wonders)
            {
                if (record.Id == id) return record;
            }
            return null;
        }
    }
}
