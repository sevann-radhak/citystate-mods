using System;
using System.Collections.Generic;
using System.Globalization;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Builds texts from keys: looks up the key, then fills in the arguments with the current culture.
    /// A missing key returns the key itself and is reported once. It never throws.
    /// </summary>
    public sealed class TextFormatter
    {
        private readonly ITextSource source;
        private readonly Action<string> reportMissing;
        private readonly HashSet<string> reported = new(StringComparer.Ordinal);

        public TextFormatter(ITextSource source, Action<string> reportMissing = null)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.reportMissing = reportMissing;
        }

        public CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

        /// <summary>Sets the culture from the game language name.</summary>
        public void SetLanguage(string language)
        {
            Culture = LanguageCatalog.CultureFor(language);
        }

        /// <summary>Returns the text for the key. Integers are shown with grouping, e.g. 1771 becomes "1,771" or "1.771".</summary>
        public string Get(string key, params object[] args)
        {
            if (!source.TryGet(key, out string text))
            {
                if (reported.Add(key))
                {
                    reportMissing?.Invoke(key);
                }

                return key;
            }
            if (args == null || args.Length == 0)
            {
                return text;
            }

            // Singular (1.3.0): the month texts have a "<key>.one" text for a count of 1 ("about 1 month", not "1 months").
            // The count is their one int argument; money is not a count.
            if (MonthKeys.Contains(key) && Array.Exists(args, a => a is int n && n == 1) && source.TryGet(key + OneSuffix, out string one))
            {
                text = one;
            }

            object[] converted = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
            {
                converted[i] = Convert(args[i]);
            }

            try
            {
                return string.Format(Culture, text, converted);
            }
            catch (FormatException)
            {
                // A broken translation ({ or } out of place) shows its raw text instead of stopping the caller.
                return text;
            }
        }

        /// <summary>The key suffix of the singular text, used when the int argument is 1.</summary>
        public const string OneSuffix = ".one";

        /// <summary>The cash and loan texts with "about {n} months": each has one int argument, the months.</summary>
        public static readonly ISet<string> MonthKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            TextKeys.FinanceNegativeCause, TextKeys.CityVerdictDeficit, TextKeys.CityVerdictUrgent,
            TextKeys.MoneyMonthsAfter, TextKeys.MoneyFirst, CoachKeys.TaxMonths,
        };

        private object Convert(object value)
        {
            return value switch
            {
                int number => number.ToString("N0", Culture),
                null => string.Empty,
                _ => value,
            };
        }
    }
}
