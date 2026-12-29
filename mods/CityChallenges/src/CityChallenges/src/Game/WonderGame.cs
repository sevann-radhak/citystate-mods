using System;
using System.Runtime.CompilerServices;
using CityChallenges.Core;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>
    /// The game members of the wonders: the facts of one month, whether the wonder's object is in the city, and the payment.
    /// Every read has its own try (ModLog.Try): a read that fails gives NaN, a missing month or Unknown presence,
    /// and never a false "Absent" (which would remove a wonder record).
    /// </summary>
    internal static class WonderGame
    {

        /// <summary>The facts of this month for one wonder. Each part that the game cannot give is NaN, -1 or Unknown.</summary>
        internal static WonderFacts Facts(string id)
        {
            var facts = new WonderFacts();
            facts.Month = PathGame.TotalMonths();
            facts.TaxIncome = Value("wonder tax income", () => ReadTaxRevenue());
            facts.Balance = Value("wonder balance", () => ReadBalance());
            facts.Presence = Presence(id);
            facts.Open = Open(id);
            facts.HasInside = WonderSlabs.HasInside(id);
            return facts;
        }

        /// <summary>Whether a real landmark is open, with staff. Unknown when the city state is not known.</summary>
        internal static LandmarkOpen Open(string id)
        {
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            if (def == null || !def.IsReal) return LandmarkOpen.Unknown;
            WonderRecord record = RecordOf(id);
            return record == null ? LandmarkOpen.Unknown : Landmarks.Open(record);
        }

        /// <summary>Presence of a real landmark, from the lot of its record. Unknown without a city state.</summary>
        private static WonderPresence LandmarkPresence(string id)
        {
            WonderRecord record = RecordOf(id);
            if (record == null && ChallengeRunner.Current == null) return WonderPresence.Unknown;
            WonderPresence result = WonderPresence.Unknown;
            ModLog.Try("landmark presence", () => result = Landmarks.Presence(record));
            return result;
        }

        private static WonderRecord RecordOf(string id)
        {
            RewardsState state = ChallengeRunner.Current == null ? null : ChallengeRunner.Current.PathState;
            return state == null ? null : WonderRules.Find(state, id);
        }

        /// <summary>
        /// Whether the object of this wonder is in the city. Unknown unless the object is registered in this scene
        /// and the list of props could be read. Absent only when the list was read and the object is not in it.
        /// </summary>
        internal static WonderPresence Presence(string id)
        {
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            if (def != null && def.IsReal) return LandmarkPresence(id);
            if (!WonderSlabs.IsRegistered(id)) return WonderPresence.Unknown;

            WonderPresence result = WonderPresence.Unknown;
            ModLog.Try("wonder presence", () => result = IsInCity(id) ? WonderPresence.Present : WonderPresence.Absent);
            return result;
        }

        /// <summary>
        /// Pays the price from the city's cash. Returns true when the balance went down by the price.
        /// The game lowers the balance before it updates the screen, so an error after the charge still counts as paid.
        /// </summary>
        internal static bool Pay(double price)
        {
            if (!(price > 0)) return false;

            // Without the balance there is no way to check the payment, so nothing is charged.
            double before = Value("wonder balance before", () => ReadBalance());
            if (double.IsNaN(before)) return false;

            bool failed = false;
            try
            {
                WriteCharge(price);
            }
            catch (Exception error)
            {
                failed = true;
                ModLog.Warning("City Challenges: the wonder payment raised " + error.GetType().Name + "; the balance is checked.");
            }
            double after = Value("wonder balance after", () => ReadBalance());
            return WonderRules.Paid(before, after, price, failed);
        }

        /// <summary>The value of one read. A read that fails is logged and gives NaN.</summary>
        private static double Value(string part, Func<double> read)
        {
            double value = double.NaN;
            ModLog.Try(part, () => value = read());
            return value;
        }

        /// <summary>True when a prop of the wonder is in the city's prop list.</summary>
        private static bool IsInCity(string id)
        {
            string key = WonderSlabs.ContentId(id);
            foreach (PropEntry entry in ReadProps())
            {
                if (entry.data.contentID == key) return true;
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static System.Collections.Generic.List<PropEntry> ReadProps()
        {
            return DataManager._.allProps;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadTaxRevenue()
        {
            return Budget._.totalTaxRevenue;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadBalance()
        {
            return Budget._.balance;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteCharge(double price)
        {
            Budget._.Charge(price);
        }
    }
}
