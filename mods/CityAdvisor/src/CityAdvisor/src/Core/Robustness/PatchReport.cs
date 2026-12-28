using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>What watches the numbers that come from a game method (design 2.2, rules 4 and 5).</summary>
    public enum PatchGuard
    {
        /// <summary>No self-test: a patch is listed in the settings.</summary>
        None,

        /// <summary>A self-test of the wealth breakdown (ContractState.Wealth): listed only when it fails.</summary>
        Wealth,

        /// <summary>The self-test of the investment (ContractState.Investment): listed only when it fails.</summary>
        Investment,

        /// <summary>City Advisor does not use the method yet (design 4, "why nothing is built"): only a log line.</summary>
        NotUsed,
    }

    /// <summary>
    /// One watched game method that has patches from other mods. Mods: their names, cleaned (empty when none could be named).
    /// </summary>
    public sealed record PatchHit(string Part, string Method, IReadOnlyList<string> Mods, PatchGuard Guard = PatchGuard.None);

    /// <summary>
    /// What a part of the mod shows about the patches on its game methods (design 2.2):
    /// None: no patch. Listed: patched, no self-test that decides, only the settings line. Quiet: patched, the self-test passes,
    /// one log line. Named: the self-test fails and the names are known. Unnamed: the self-test fails without names.
    /// </summary>
    public enum PartNotice
    {
        None,
        Listed,
        Quiet,
        Named,
        Unnamed,
    }

    /// <summary>The patch report, as data: names, decisions. Pure: nothing here reads the game (P9).</summary>
    public static class PatchReport
    {
        /// <summary>Longest mod name shown. A longer name is cut, not dropped.</summary>
        public const int MaxNameLength = 40;

        /// <summary>
        /// True for a patch that is known not to change what City Advisor reads: City Transit changes these two methods for its ferry
        /// trips only, so it is not named as a mod that changes the rules.
        /// </summary>
        public static bool IsKnownSafe(string assembly, string method) =>
            assembly == "CityTransit" && (method == "GetPathTravelTime" || method == "CountBusRiders");

        private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        /// <summary>
        /// A mod name, as text of another author: rich-text tags out, spaces collapsed, cut to <see cref="MaxNameLength"/>.
        /// Null when nothing is left.
        /// </summary>
        public static string CleanName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            // A lone "<" could open a tag with a ">" of our own text after it ("Settings > Input").
            string text = Spaces.Replace(Tags.Replace(raw, string.Empty).Replace("<", string.Empty), " ").Trim();
            if (text.Length == 0)
            {
                return null;
            }

            return text.Length > MaxNameLength ? text.Substring(0, MaxNameLength).TrimEnd() : text;
        }

        /// <summary>The distinct clean names, in their order. Empty and unnamed entries are dropped.</summary>
        public static IReadOnlyList<string> Names(IEnumerable<string> raw)
        {
            return (raw ?? Enumerable.Empty<string>())
                .Select(CleanName)
                .Where(n => n != null)
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// What one part shows. A failed self-test always shows, with the names when there are any. A passing self-test is quiet.
        /// Without a self-test, a patched part is only listed.
        /// </summary>
        /// <param name="patched">A watched method of the part has a patch from another mod.</param>
        /// <param name="hasSelfTest">The part has a numeric self-test (P9).</param>
        /// <param name="selfTestPass">The result of that self-test; null when it did not run.</param>
        /// <param name="namesKnown">At least one patching mod has a name.</param>
        public static PartNotice Decide(bool patched, bool hasSelfTest, bool? selfTestPass, bool namesKnown)
        {
            if (hasSelfTest && selfTestPass == false)
            {
                return patched && namesKnown ? PartNotice.Named : PartNotice.Unnamed;
            }

            if (!patched)
            {
                return PartNotice.None;
            }

            return hasSelfTest && selfTestPass == true ? PartNotice.Quiet : PartNotice.Listed;
        }

        /// <summary>
        /// The mods of the settings line (design 2.2, rules 4 and 5): those that patch a method without a self-test, and those that patch
        /// a method whose self-test failed. A passing self-test is quiet.
        /// </summary>
        public static IReadOnlyList<string> RuleMods(IEnumerable<PatchHit> hits, bool wealthOk, bool investmentOk)
        {
            return ModsOf((hits ?? Enumerable.Empty<PatchHit>()).Where(h => h.Guard == PatchGuard.None
                || (h.Guard == PatchGuard.Wealth && !wealthOk) || (h.Guard == PatchGuard.Investment && !investmentOk)));
        }

        /// <summary>
        /// 1.7.2: whether another mod patches a game method. A coroutine (for example Economy.DevelopLot) is patched on its
        /// MoveNext, whose declaring class is "&lt;Name&gt;d__N", so that name counts too.
        /// </summary>
        /// <param name="method">"Class.Method", as <see cref="PatchHit.Method"/> is written.</param>
        public static bool ModsOn(IEnumerable<PatchHit> hits, string method)
        {
            return (hits ?? Enumerable.Empty<PatchHit>()).Any(h => SameMethod(h.Method, method));
        }

        /// <summary>1.7.2: the clean names of the mods that patch a game method (see <see cref="ModsOn"/>). Empty when none is named.</summary>
        public static IReadOnlyList<string> NamesOn(IEnumerable<PatchHit> hits, string method)
        {
            return Names((hits ?? Enumerable.Empty<PatchHit>())
                .Where(h => SameMethod(h.Method, method))
                .SelectMany(h => h.Mods ?? Array.Empty<string>()));
        }

        private static bool SameMethod(string hit, string method)
        {
            if (string.IsNullOrEmpty(hit) || string.IsNullOrEmpty(method))
            {
                return false;
            }

            if (hit == method)
            {
                return true;
            }

            int dot = method.LastIndexOf('.');
            return dot >= 0 && hit.StartsWith("<" + method.Substring(dot + 1) + ">", StringComparison.Ordinal);
        }

        /// <summary>The names of all mods of these hits, once each.</summary>
        public static IReadOnlyList<string> ModsOf(IEnumerable<PatchHit> hits)
        {
            return Names((hits ?? Enumerable.Empty<PatchHit>()).SelectMany(h => h.Mods ?? Array.Empty<string>()));
        }

        /// <summary>
        /// The self-test of the class shares (P9): the game's shares against the mod's copy, within the gap of WealthCheck.
        /// Null when a value could not be read.
        /// </summary>
        public static bool? SharesMatch(IReadOnlyList<(float Game, float Mod)> pairs)
        {
            if (pairs == null || pairs.Count == 0)
            {
                return null;
            }

            foreach ((float game, float mod) in pairs)
            {
                if (float.IsNaN(game) || float.IsNaN(mod))
                {
                    return null;
                }

                if (!(Math.Abs(game - mod) <= WealthCheck.MaxShareGap))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
