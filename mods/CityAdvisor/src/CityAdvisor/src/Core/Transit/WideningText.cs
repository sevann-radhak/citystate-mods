using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// 1.7.0 B3: the line of the corridor card's fix about the wider streets. Pure logic: the texts come from the catalogue
    /// through <c>text</c> (a key to its format), so the rules stay testable without the game.
    /// </summary>
    public static class WideningText
    {
        /// <summary>The services named in the line, at most three; the rest counted by "more".</summary>
        public const int NamedServices = 3;

        /// <summary>The line of the card, or an empty string when there is nothing to say.</summary>
        /// <param name="result">The corridor's totals.</param>
        /// <param name="serviceNames">The names of result.Services, in the same order.</param>
        /// <param name="text">A key to its format text (the catalogue's).</param>
        public static string Line(WideningResult result, IReadOnlyList<string> serviceNames, Func<string, string> text)
        {
            if (result == null || text == null)
            {
                return string.Empty;
            }

            var parts = new List<string>();
            int n = result.Services.Count;
            if (n > 0)
            {
                string[] names = (serviceNames ?? Array.Empty<string>()).Take(n).ToArray();
                string shown;
                if (n <= NamedServices)
                {
                    shown = string.Join(", ", names);
                }
                else
                {
                    shown = string.Format(text(BusAdviceKeys.WidenMore), string.Join(", ", names.Take(NamedServices)), n - NamedServices);
                }
                parts.Add(string.Format(text(BusAdviceKeys.WidenServices), shown));
            }

            if (result.Others > 0)
            {
                parts.Add(string.Format(text(BusAdviceKeys.WidenOthers), result.Others));
            }

            if (result.Unknown > 0)
            {
                parts.Add(string.Format(text(BusAdviceKeys.WidenUnknown), result.Unknown));
            }
            else if (IsClear(result))
            {
                // none and sameWidth never show while a street is unchecked (B3).
                parts.Add(text(result.AllSameWidth ? BusAdviceKeys.WidenSameWidth : BusAdviceKeys.WidenNone));
            }

            if (n > 0)
            {
                parts.Add(text(BusAdviceKeys.WidenTip));   // T3: it speaks of a service
            }

            return string.Join(" ", parts);
        }

        /// <summary>
        /// 1.7.0 B6.3: true when the line takes the place of the general warning of the card ("a bus lane road is wider…").
        /// A street that was not checked keeps the warning: "not checked" is never "free".
        /// </summary>
        public static bool ReplacesWarning(WideningResult result)
        {
            return result != null && result.Unknown == 0;
        }

        private static bool IsClear(WideningResult result)
        {
            return result.Services.Count == 0 && result.Others == 0;
        }
    }
}
