using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>The result of one comparison: homes looked at, homes that differ, and the largest difference in points.</summary>
    public sealed record WealthCheckResult(int Sampled, int Off, float MaxGap)
    {
        /// <summary>Passes when at most 20 % of the sampled homes differ by more than 1 point. Nothing sampled: null (no decision).</summary>
        public bool? Pass => Sampled == 0 ? (bool?)null : Off <= Sampled * WealthCheck.MaxOffShare;
    }

    /// <summary>The mod's copy of the wealth formula and of the class shares against the game's own numbers (P9). Pure.</summary>
    public static class WealthCheck
    {
        public const int SampleSize = 20;
        public const float MaxGap = 1f;
        public const float MaxOffShare = 0.2f;

        /// <summary>
        /// The largest difference of a class share, 0 to 1 (0.5 percentage points). Shares and not people: the game writes its potentials
        /// at the end of a pass, and the residents the mod sums have changed since then.
        /// </summary>
        public const float MaxShareGap = 0.005f;

        /// <summary>
        /// False during the game's warm-up (its first 3 passes after a load): the wealth of the homes is not computed yet, and the pass
        /// stands still while the game is paused. Such a sample says nothing about the formula: the self-checks do not count it.
        /// </summary>
        public static bool Counts(CityOverview overview) => overview?.WarmingUp != true;

        /// <summary>
        /// Compares HomeWealth.Wealth with the game's realtime.wealth on up to 20 homes with residents. The sample is spread
        /// over the list (every k-th) and moves with <paramref name="round"/>, so each scan looks at other homes.
        /// </summary>
        public static WealthCheckResult Compare(IReadOnlyList<HomeWealthInput> homes, int round)
        {
            List<HomeWealthInput> lived = homes == null ? new List<HomeWealthInput>() : homes.Where(h => h.Residents > 0).ToList();
            int step = Math.Max(1, lived.Count / SampleSize);
            int sampled = 0, off = 0;
            float maxGap = 0f;
            for (int i = Math.Max(0, round) % step; i < lived.Count && sampled < SampleSize; i += step)
            {
                float gap = Math.Abs(HomeWealth.Wealth(lived[i]) - lived[i].GameWealth);
                sampled++;
                if (!(gap <= MaxGap))   // A NaN counts as off
                {
                    off++;
                }
                maxGap = Math.Max(maxGap, gap);
            }
            return new WealthCheckResult(sampled, off, maxGap);
        }

        /// <summary>
        /// The game's potentials against the mod's sum of residents × shares (World.cs:384), each class as a share of its own total.
        /// Passes when no class differs by more than 0.5 percentage points. Null when a part was not read, a total is 0 or there are no homes.
        /// </summary>
        public static bool? PotentialsMatch(ClassPotentials game, IReadOnlyList<HomeWealthInput> homes)
        {
            ClassPotentials mod = ModPotentials(game, homes);
            if (mod == null || mod.Total <= 0f)
            {
                return null;
            }

            bool Near(float g, float m) => Math.Abs((g / game.Total) - (m / mod.Total)) <= MaxShareGap;
            return Near(game.Informal, mod.Informal) && Near(game.Low, mod.Low) && Near(game.Middle, mod.Middle) && Near(game.High, mod.High);
        }

        /// <summary>The mod's sum of residents × shares for each class, with the population of the game. Null when a part was not read, the game total is 0 or there are no homes.</summary>
        public static ClassPotentials ModPotentials(ClassPotentials game, IReadOnlyList<HomeWealthInput> homes)
        {
            if (game == null || homes == null || homes.Count == 0 || game.Total <= 0f)
            {
                return null;
            }

            double informal = 0.0, low = 0.0, middle = 0.0, high = 0.0;
            foreach (HomeWealthInput h in homes)
            {
                var s = HomeWealth.Shares(h.GameWealth, game.Population);
                informal += (double)s.Informal * h.Residents;
                low += (double)s.Low * h.Residents;
                middle += (double)s.Middle * h.Residents;
                high += (double)s.High * h.Residents;
            }
            return new ClassPotentials(game.Population, (float)informal, (float)low, (float)middle, (float)high);
        }
    }
}
