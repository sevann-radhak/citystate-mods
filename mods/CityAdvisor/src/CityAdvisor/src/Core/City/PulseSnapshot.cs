using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.City
{
    /// <summary>One part of a pulse indicator: its game localization key and its value (0 to 100).</summary>
    public sealed record PulsePart(string Key, float Value);

    /// <summary>One indicator of the city pulse (StatsUI.HeroContributors).</summary>
    public sealed record PulseIndicator
    {
        public int Variable { get; init; }

        /// <summary>Game localization key of the name.</summary>
        public string NameKey { get; init; }

        public float Value { get; init; }

        /// <summary>Value now minus the value 12 months ago. Null when there is no history.</summary>
        public float? Change12 { get; init; }

        /// <summary>Game localization key of the lowest part. Null when none.</summary>
        public string WeakestKey { get; init; }

        public float WeakestValue { get; init; }

        /// <summary>All the parts of the indicator, lowest first.</summary>
        public IReadOnlyList<PulsePart> Parts { get; init; } = Array.Empty<PulsePart>();
    }

    public sealed record PulseSnapshot
    {
        /// <summary>B10: false while the game's snapshot is still 0 after a load (see CityOverview.ValuesReady). The advice reads nothing then.</summary>
        public bool ValuesReady { get; init; } = true;

        /// <summary>currentSnapshot[38]</summary>
        public float Productivity { get; init; }

        /// <summary>Productivity now minus 12 months ago (variable 38). Null without history.</summary>
        public float? ProductivityChange12 { get; init; }

        /// <summary>Share of the employed that go to work by car, by bus and on foot or other, in percent (variables 58, 67, 68). Null when not read.</summary>
        public float? CarShare { get; init; }

        public float? BusShare { get; init; }

        public float? WalkShare { get; init; }

        public IReadOnlyList<PulseIndicator> Indicators { get; init; } = Array.Empty<PulseIndicator>();

        /// <summary>2.1.0: the quality of life of the last 13 months (game variable 14), oldest first. Empty without history.</summary>
        public IReadOnlyList<float> QualityOfLife12 { get; init; } = Array.Empty<float>();
    }
}
