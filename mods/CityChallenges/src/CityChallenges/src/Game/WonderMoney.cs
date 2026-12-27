using CityChallenges.Core;

namespace CityChallenges.Game
{
    /// <summary>
    /// The money text of the monuments: the game's own text (SG.MetroDollar, with the game's sign, as City Advisor shows money).
    /// When the game gives no text, the pure rule of MonumentPrice is used.
    /// </summary>
    internal static class WonderMoney
    {
        internal static string Text(double amount)
        {
            string text = null;
            ModLog.Try("Wonder money", () => text = SG.MetroDollar(amount));
            return string.IsNullOrEmpty(text) ? MonumentPrice.Format(amount, "$") : text;
        }
    }
}