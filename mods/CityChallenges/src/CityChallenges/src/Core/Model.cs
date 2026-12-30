using System;

namespace CityChallenges.Core
{
    public enum ChallengeKind
    {
        /// <summary>Same goal for all medals; silver and gold must come before a city year.</summary>
        Race,
        /// <summary>Medals by level: each medal has its own goal (or hold time); no year limit.</summary>
        Level,
        /// <summary>A crisis that starts and ends: the medal depends on how many months it lasted (1.7).</summary>
        Comeback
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

        /// <summary>Only for a comeback challenge: its crisis rule. Null for the other kinds.</summary>
        public ComebackRule Comeback { get; set; }

        /// <summary>False: the challenge is left out when the saved history is checked. True by default.</summary>
        public bool History { get; set; } = true;

        /// <summary>A need the game must list to use the challenge. Null when the challenge has none.</summary>
        public string Needs { get; set; }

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

    /// <summary>
    /// A comeback (1.7). A crisis starts when the metric holds the start rule for Hold months in a row, and the
    /// population is at least the challenge's minimum. It ends when the challenge's own rule (its op and EndGoal)
    /// holds for Hold months in a row. The medal depends on the months from the start of the crisis to the start
    /// of the end run.
    /// </summary>
    public sealed class ComebackRule
    {
        public Comparison StartOp { get; set; }
        public double StartGoal { get; set; }

        /// <summary>A second condition for the start. Null when there is none.</summary>
        public Condition StartAlso { get; set; }

        /// <summary>The end goal, compared with the challenge's own op.</summary>
        public double EndGoal { get; set; }

        /// <summary>Months in a row for the start and for the end.</summary>
        public int Hold { get; set; }

        /// <summary>Silver: the crisis lasted at most this many months. Null means no silver.</summary>
        public int? SilverWithin { get; set; }

        /// <summary>Gold: the crisis lasted at most this many months. Null means no gold.</summary>
        public int? GoldWithin { get; set; }
    }
}
