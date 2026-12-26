using System;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>The three states of one raw reading from the game.</summary>
    public enum ReadingState
    {
        /// <summary>The member is missing, the read threw, or the array was too short.</summary>
        Broken,
        /// <summary>The thing does not exist yet (for example, no ranking object).</summary>
        NothingYet,
        /// <summary>A number was read.</summary>
        Number
    }

    /// <summary>One raw reading from the game, before the value rules.</summary>
    public readonly struct Reading
    {
        private Reading(ReadingState state, double value)
        {
            State = state;
            Value = value;
        }

        public ReadingState State { get; }

        /// <summary>The number. Only meaningful when State is Number.</summary>
        public double Value { get; }

        public static Reading Number(double value)
        {
            return new Reading(ReadingState.Number, value);
        }

        public static Reading NothingYet()
        {
            return new Reading(ReadingState.NothingYet, 0);
        }

        public static Reading Broken()
        {
            return new Reading(ReadingState.Broken, 0);
        }
    }

    /// <summary>
    /// The result of the value rules for one metric.
    /// HasValue false: leave the metric out of the values (the engine hides the challenge if it is needed).
    /// NothingYet true: the value is a fail value that the UI shows as "-" instead of the number.
    /// </summary>
    public readonly struct LiveValue
    {
        private LiveValue(bool hasValue, double value, bool nothingYet)
        {
            HasValue = hasValue;
            Value = value;
            NothingYet = nothingYet;
        }

        public bool HasValue { get; }
        public double Value { get; }
        public bool NothingYet { get; }

        public static LiveValue None()
        {
            return new LiveValue(false, 0, false);
        }

        public static LiveValue Of(double value)
        {
            return new LiveValue(true, value, false);
        }

        public static LiveValue Flagged(double value)
        {
            return new LiveValue(true, value, true);
        }
    }

    /// <summary>
    /// Turns one raw reading into the live value that goes into CitySample.Values.
    /// Pure code: no game types. Rules are applied in this order; the first one that matches wins.
    /// </summary>
    public static class ValueRules
    {
        /// <summary>
        /// The population used by the population-0 rules: the game value when it is above 0,
        /// otherwise the sum of the residents of the lots.
        /// </summary>
        public static int Population(int gameValue, int residentsSum)
        {
            return gameValue > 0 ? gameValue : residentsSum;
        }

        /// <summary>Applies the rule of one metric.</summary>
        /// <param name="metric">A name from <see cref="Metric"/>.</param>
        /// <param name="reading">The raw reading.</param>
        /// <param name="population">The population from <see cref="Population"/>.</param>
        public static LiveValue Apply(string metric, Reading reading, int population)
        {
            // Broken, NaN or infinity: no value. This always wins, even over the population-0 rules.
            if (reading.State == ReadingState.Broken) return LiveValue.None();
            if (reading.State == ReadingState.Number && (double.IsNaN(reading.Value) || double.IsInfinity(reading.Value)))
                return LiveValue.None();

            bool nothingYet = reading.State == ReadingState.NothingYet;
            double value = reading.Value;

            switch (metric)
            {
                case Metric.Unemployment:
                    // No residents: unemployment is the worst value.
                    if (population == 0) return LiveValue.Flagged(100);
                    return nothingYet ? LiveValue.None() : LiveValue.Of(value);

                case Metric.CarShare:
                    // No trips is not "no cars": 0 or less is the worst value.
                    if (nothingYet || value <= 0) return LiveValue.Flagged(100);
                    return LiveValue.Of(value);

                case Metric.GdpRank:
                case Metric.HdiRank:
                    // Rank index + 1: 1 or more. Not ranked (or under 1) is the worst rank.
                    if (nothingYet || value < 1) return LiveValue.Flagged(999);
                    if (value > 196) return LiveValue.None();
                    return LiveValue.Of(value);

                case Metric.MiddleUpperShare:
                case Metric.GdpPerCapita:
                    // No residents: the value is 0 and flagged.
                    if (population == 0) return LiveValue.Flagged(0);
                    return nothingYet ? LiveValue.None() : LiveValue.Of(value);

                case Metric.BestParkScore:
                case Metric.MaxFloors:
                    // No park or no building: 0 is a real value, so it is not flagged.
                    if (nothingYet) return LiveValue.Of(0);
                    return LiveValue.Of(value);

                case Metric.Debt:
                    // A rest of cents is no debt.
                    if (nothingYet) return LiveValue.None();
                    if (value < 1) return LiveValue.Of(0);
                    return LiveValue.Of(value);

                default:
                    // Any other metric: the number. Nothing yet has no rule, so no value.
                    return nothingYet ? LiveValue.None() : LiveValue.Of(value);
            }
        }
    }
}
