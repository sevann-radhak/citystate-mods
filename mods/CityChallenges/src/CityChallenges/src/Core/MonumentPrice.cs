using System;
using System.Globalization;

namespace CityChallenges.Core
{
    /// <summary>
    /// The price of a monument as the game writes money: the "C0" format with the culture's currency symbol. The game's font
    /// draws its own money sign, so the symbol is replaced by that sign. Only the monuments use it; the paths keep PathsView.Money.
    /// </summary>
    public static class MonumentPrice
    {
        /// <summary>The price in the current culture, with the game's sign.</summary>
        public static string Format(double amount, string sign)
        {
            return Format(amount, sign, CultureInfo.CurrentCulture);
        }

        /// <summary>The price in a culture, with the game's sign in place of its currency symbol.</summary>
        public static string Format(double amount, string sign, CultureInfo culture)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            string text = Math.Round(amount).ToString("C0", culture);
            string symbol = culture.NumberFormat.CurrencySymbol;
            if (string.IsNullOrEmpty(symbol) || string.IsNullOrEmpty(sign)) return text;
            return text.Replace(symbol, sign);
        }
    }
}