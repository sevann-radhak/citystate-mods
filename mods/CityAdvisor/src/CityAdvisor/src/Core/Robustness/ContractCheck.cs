using System.Collections.Generic;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>Pure checks of the game contract: the mod's copies of the game's lists must match it.</summary>
    public static class ContractCheck
    {
        /// <summary>True when both lists have the same length and the same names in the same order.</summary>
        public static bool SameNames(IReadOnlyList<string> game, IReadOnlyList<string> mod)
        {
            if (game == null || mod == null || game.Count != mod.Count)
            {
                return false;
            }

            for (int i = 0; i < game.Count; i++)
            {
                if (game[i] != mod[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
