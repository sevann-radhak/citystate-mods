using System;

namespace CityAdvisor.src.Core.City
{
    public enum TrendDirection { Up, Down, Flat, Unknown }

    /// <summary>How a value or a direction should be read: good news, so-so, bad news, or no judgement.</summary>
    public enum Mood { Good, Fair, Bad, Neutral }

    /// <summary>Direction and mood of a change over time. Pure logic.</summary>
    public static class Trend
    {
        /// <summary>Up, Down, or Flat inside the dead band. Unknown without a change.</summary>
        public static TrendDirection Of(double? change, double deadBand)
        {
            if (!change.HasValue)
            {
                return TrendDirection.Unknown;
            }

            return Math.Abs(change.Value) < deadBand ? TrendDirection.Flat : change.Value > 0 ? TrendDirection.Up : TrendDirection.Down;
        }

        /// <summary>Up is good when higher is better; Flat and Unknown have no judgement.</summary>
        public static Mood MoodOf(TrendDirection direction, bool higherIsBetter)
        {
            switch (direction)
            {
                case TrendDirection.Up: return higherIsBetter ? Mood.Good : Mood.Bad;
                case TrendDirection.Down: return higherIsBetter ? Mood.Bad : Mood.Good;
                default: return Mood.Neutral;
            }
        }
    }
}
