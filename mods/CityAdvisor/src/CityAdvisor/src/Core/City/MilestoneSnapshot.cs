using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.City
{
    /// <summary>One goal of the next star (StatsUI.MilestoneGoal), read once per scan.</summary>
    public sealed record MilestoneGoalView
    {
        /// <summary>Game localization key of the goal, e.g. "ms_pop2k".</summary>
        public string LabelKey { get; init; }

        /// <summary>Game localization key of the advice, e.g. "ms_pop_advice".</summary>
        public string AdviceKey { get; init; }

        /// <summary>Null when value() threw.</summary>
        public float? Value { get; init; }

        public float Target { get; init; }

        public bool AtMost { get; init; }

        /// <summary>"", "%" or "#"</summary>
        public string Unit { get; init; }

        public bool Met { get; init; }

        /// <summary>Value now minus value 3 months ago, from the game history. Null when unknown.</summary>
        public float? Change3 { get; init; }
    }

    public sealed record MilestoneSnapshot
    {
        /// <summary>StatsUI.milestoneStars, 0 to 5.</summary>
        public int Stars { get; init; }

        public bool Cheated { get; init; }

        public IReadOnlyList<MilestoneGoalView> Goals { get; init; } = Array.Empty<MilestoneGoalView>();
    }
}
