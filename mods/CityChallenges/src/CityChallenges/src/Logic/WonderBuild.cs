using System;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>The result of a build order.</summary>
    public enum BuildOutcome { NotAllowed, Refused, PaymentFailed, Built }

    /// <summary>
    /// The order of a build: place, then pay, then record. A failure leaves the city as it was.
    /// Pure code: the game's place and pay steps come in as functions.
    /// </summary>
    public static class WonderBuild
    {
        /// <summary>
        /// Builds a wonder. <paramref name="shownPrice"/> is the price the player saw and confirmed.
        /// <paramref name="place"/> asks for the place (false: refused, nothing paid). <paramref name="pay"/> charges the price
        /// (false: <paramref name="undo"/> runs, nothing recorded). An exception in place or pay counts as false.
        /// An exception in undo is not thrown.
        /// </summary>
        public static BuildOutcome Run(RewardsState state, WonderDefinition def, int medalLevel, WonderFacts facts, double shownPrice,
            Func<bool> place, Func<bool> pay, Action undo)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (def == null) throw new ArgumentNullException("def");
            if (facts == null) throw new ArgumentNullException("facts");
            if (place == null) throw new ArgumentNullException("place");
            if (pay == null) throw new ArgumentNullException("pay");
            if (undo == null) throw new ArgumentNullException("undo");

            if (WonderRules.StatusOf(def, state, medalLevel, facts) != WonderStatus.Ready) return BuildOutcome.NotAllowed;
            if (!IsPrice(shownPrice) || facts.Balance < shownPrice) return BuildOutcome.NotAllowed;

            if (!Succeeded(place)) return BuildOutcome.Refused;
            if (!Succeeded(pay))
            {
                Succeeded(() => { undo(); return true; });
                return BuildOutcome.PaymentFailed;
            }

            WonderRules.Start(state, def.Id, facts.Month);
            return BuildOutcome.Built;
        }

        private static bool IsPrice(double price)
        {
            return !double.IsNaN(price) && !double.IsInfinity(price) && price > 0;
        }

        private static bool Succeeded(Func<bool> step)
        {
            try
            {
                return step();
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
