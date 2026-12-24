using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Damage of a building after a fire, from 0 (none) to 1 (lost). Repairs take some months.</summary>
    public static class Damage
    {
        /// <summary>Burned share up to this value leaves no damage.</summary>
        public const double FreeShare = 0.5;

        /// <summary>Upper limit of the light damage.</summary>
        public const double Light = 0.35;

        /// <summary>Upper limit of the moderate damage.</summary>
        public const double Moderate = 0.70;

        /// <summary>Damage of a building that burns down when nobody came and the option is off.</summary>
        public const double LeastWithoutLoss = 0.9;

        // What the player sees of the smallest damage: less than this looks like a clean building.
        private const double LeastLook = 0.45;

        // Repairs: one month plus one step per eighth of the damage, rounded up.
        private const double RepairBase = 1.0;
        private const double RepairSteps = 8.0;

        /// <summary>Damage from the burned seconds of a fire and the seconds until the building is lost. 0 to 1.</summary>
        public static double Of(double burnedSeconds, double limit)
        {
            if (double.IsNaN(limit) || limit <= 0.0) return 0.0;
            if (double.IsNaN(burnedSeconds)) return 0.0;

            double share = burnedSeconds / limit;
            double damage = (share - FreeShare) / (1.0 - FreeShare);
            return Math.Min(1.0, Math.Max(0.0, damage));
        }

        /// <summary>How strong a damage looks, 0 to 1: every damage can be seen, a larger one is darker.</summary>
        public static double Look(double share) =>
            double.IsNaN(share) || share <= 0.0 ? 0.0 : LeastLook + (1.0 - LeastLook) * Math.Min(1.0, share);

        /// <summary>Months to repair a damage. 0 when there is no damage.</summary>
        public static int RepairMonths(double share)
        {
            if (double.IsNaN(share) || share <= 0.0) return 0;
            return (int)(RepairBase + Math.Ceiling(RepairSteps * share));
        }

        /// <summary>Damage left after some months. It falls in equal steps to 0. An age below 0 gives 0.</summary>
        public static double Now(double share, int age)
        {
            int months = RepairMonths(share);
            if (months <= 0 || age < 0 || age >= months) return 0.0;
            return share * (1.0 - age / (double)months);
        }
    }

    /// <summary>One building that was damaged by a fire.</summary>
    public readonly struct DamagedLot
    {
        public DamagedLot(int lot, int builtMonth, int month, double share)
        {
            Lot = lot;
            BuiltMonth = builtMonth;
            Month = month;
            Share = share;
        }

        /// <summary>Index of the lot.</summary>
        public int Lot { get; }

        /// <summary>Month in which the building was built.</summary>
        public int BuiltMonth { get; }

        /// <summary>Month of the fire, the start of the repair.</summary>
        public int Month { get; }

        /// <summary>Damage in that month, 0 to 1.</summary>
        public double Share { get; }
    }

    /// <summary>The buildings that were damaged by the last fires. One entry per lot.</summary>
    public sealed class Damages
    {
        private readonly Dictionary<int, DamagedLot> entries = new Dictionary<int, DamagedLot>();
        private List<DamagedLot> cache;

        /// <summary>All entries. The list is rebuilt after each change.</summary>
        public IReadOnlyList<DamagedLot> Lots
        {
            get
            {
                if (cache == null) cache = new List<DamagedLot>(entries.Values);
                return cache;
            }
        }

        /// <summary>
        /// Adds a damage. It replaces the entry of the same lot. When the old entry is still worth more now
        /// (same built month), its share now is kept with the new month. Shares of 0 or less and NaN are ignored.
        /// </summary>
        public void Add(DamagedLot entry)
        {
            if (entry.Lot < 0 || double.IsNaN(entry.Share) || entry.Share <= 0.0) return;

            DamagedLot old;
            if (entries.TryGetValue(entry.Lot, out old) && old.BuiltMonth == entry.BuiltMonth)
            {
                double oldNow = Damage.Now(old.Share, entry.Month - old.Month);
                if (oldNow > entry.Share) entry = new DamagedLot(entry.Lot, entry.BuiltMonth, entry.Month, oldNow);
            }

            entries[entry.Lot] = entry;
            cache = null;
        }

        /// <summary>Removes the repaired entries and the entries from a later month.</summary>
        public void Prune(int month)
        {
            var gone = new List<int>();
            foreach (KeyValuePair<int, DamagedLot> pair in entries)
            {
                DamagedLot e = pair.Value;
                int age = month - e.Month;
                if (age < 0 || age >= Damage.RepairMonths(e.Share)) gone.Add(pair.Key);
            }

            foreach (int lot in gone) entries.Remove(lot);
            if (gone.Count > 0) cache = null;
        }

        /// <summary>Removes the entry of a lot, if there is one.</summary>
        public void Forget(int lot)
        {
            if (entries.Remove(lot)) cache = null;
        }

        /// <summary>Damage of a building now. 0 when there is no entry or the building was built in another month.</summary>
        public double ShareOf(int lot, int builtMonth, int month)
        {
            DamagedLot e;
            if (!entries.TryGetValue(lot, out e) || e.BuiltMonth != builtMonth) return 0.0;
            return Damage.Now(e.Share, month - e.Month);
        }

        /// <summary>Months until the damage of a building is 0. 0 when <see cref="ShareOf"/> is 0.</summary>
        public int MonthsLeft(int lot, int builtMonth, int month)
        {
            if (ShareOf(lot, builtMonth, month) <= 0.0) return 0;
            DamagedLot e = entries[lot];
            return Math.Max(0, Damage.RepairMonths(e.Share) - (month - e.Month));
        }
    }
}
