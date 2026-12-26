using System.Runtime.CompilerServices;

namespace CityChallenges.Game
{
    /// <summary>
    /// The game calls for medals: fireworks and the cash prize. Each call is made by the caller inside its own try,
    /// so a missing member here never stops the notices.
    /// </summary>
    internal static class Rewards
    {
        /// <summary>Launches the fireworks show of 1 to 5 stars. Nothing when the show object is not in the scene.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Fireworks(int stars)
        {
            if (stars <= 0) return;
            global::Fireworks show = global::Fireworks._;
            if (show == null) return;
            show.Launch(stars);
        }

        /// <summary>The automatic loan amount of the game now. Used as the base of the prize.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static double AutoLoan()
        {
            return Budget.AutoLoanAmount();
        }

        /// <summary>Pays the amount into the city's cash. A negative charge gives money.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Pay(double amount)
        {
            if (amount <= 0) return;
            Budget._.Charge(-amount);
        }
    }
}
