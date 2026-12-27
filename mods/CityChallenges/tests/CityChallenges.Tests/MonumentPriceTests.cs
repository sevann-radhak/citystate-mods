using System.Globalization;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The monument prices: the game's "C0" money with the game's own sign in place of the currency symbol.</summary>
    public class MonumentPriceTests
    {
        private static readonly CultureInfo Us = new CultureInfo("en-US");

        [Fact]
        public void The_currency_symbol_is_replaced_by_the_game_sign()
        {
            Assert.Equal("ZM1,234", MonumentPrice.Format(1234, "ZM", Us));
        }

        [Fact]
        public void The_amount_is_rounded_to_whole_units()
        {
            Assert.Equal("ZM1,235", MonumentPrice.Format(1234.6, "ZM", Us));
            Assert.Equal("ZM1,234", MonumentPrice.Format(1234.4, "ZM", Us));
        }

        [Fact]
        public void A_zero_price_keeps_the_sign()
        {
            Assert.Equal("ZM0", MonumentPrice.Format(0, "ZM", Us));
        }

        [Fact]
        public void Without_a_sign_the_culture_symbol_stays()
        {
            Assert.Equal("$1,234", MonumentPrice.Format(1234, null, Us));
        }
    }
}
