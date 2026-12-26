using System;

namespace CityChallenges.Core
{
    public enum ChallengeKind
    {
        /// <summary>Same goal for all medals; silver and gold must come before a city year.</summary>
        Race,
        /// <summary>Medals by level: each medal has its own goal (or hold time); no year limit.</summary>
        Level
    }

    public enum MedalLevel
    {
        None = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3
    }

    public enum Comparison
    {
        GreaterOrEqual,
        LessOrEqual,
        Greater,
        Less
    }

    public static class Operators
    {
        public static Comparison Parse(string text)
        {
            switch (text)
            {
                case ">=": return Comparison.GreaterOrEqual;
                case "<=": return Comparison.LessOrEqual;
                case ">": return Comparison.Greater;
                case "<": return Comparison.Less;
                default: throw new FormatException("unknown operator '" + text + "'");
            }
        }

        public static bool Holds(Comparison op, double value, double goal)
        {
            switch (op)
            {
                case Comparison.GreaterOrEqual: return value >= goal;
                case Comparison.LessOrEqual: return value <= goal;
                case Comparison.Greater: return value > goal;
                case Comparison.Less: return value < goal;
                default: throw new ArgumentOutOfRangeException("op");
            }
        }
    }

    /// <summary>One medal level of a challenge.</summary>
    public sealed class Tier
    {
        /// <summary>Goal value compared with the challenge metric.</summary>
        public double Goal { get; set; }

        /// <summary>Consecutive months the goal must hold. Always 1 or more.</summary>
        public int Hold { get; set; }

        /// <summary>Medal only if the medal month is before this city year. Null means any year.</summary>
        public int? BeforeYear { get; set; }
    }

    /// <summary>An extra condition that must hold in every tier (for example, a surplus).</summary>
    public sealed class Condition
    {
        public string Metric { get; set; }
        public Comparison Op { get; set; }
        public double Goal { get; set; }

        public bool Holds(double value)
        {
            return Operators.Holds(Op, value, Goal);
        }
    }

    public sealed class ChallengeDefinition
    {
        public string Id { get; set; }
        public string Chapter { get; set; }
        public ChallengeKind Kind { get; set; }

        /// <summary>Metric name, one of <see cref="Metric"/>. Filled by the game.</summary>
        public string Metric { get; set; }
        public Comparison Op { get; set; }

        /// <summary>Residents the city must have in the medal month. 0 means none.</summary>
        public int MinPopulation { get; set; }

        /// <summary>Residents the city must not exceed in the medal month. Null means no maximum.</summary>
        public int? MaxPopulation { get; set; }

        public Condition Also { get; set; }

        public Tier Bronze { get; set; }
        public Tier Silver { get; set; }
        public Tier Gold { get; set; }

        public Tier TierFor(MedalLevel level)
        {
            switch (level)
            {
                case MedalLevel.Bronze: return Bronze;
                case MedalLevel.Silver: return Silver;
                case MedalLevel.Gold: return Gold;
                default: throw new ArgumentOutOfRangeException("level");
            }
        }
    }
}
