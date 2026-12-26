using CityAdvisor.src.Core.Domain;
using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// What a map marker shows: the share of its arc and the width of its label. Pure code: the markers only draw the numbers.
    /// </summary>
    public static class MarkerGauge
    {
        /// <summary>The narrowest label: a short name and its usage.</summary>
        public const float LabelMinWidth = 160f;

        /// <summary>The widest label. A longer name is cut with an ellipsis; the usage stays.</summary>
        public const float LabelMaxWidth = 540f;

        /// <summary>Space that the pill adds around its text, on both sides together.</summary>
        public const float LabelPadding = 48f;

        /// <summary>
        /// The arc of a building: a depot shows its buses in use out of its buses (0 with no buses); any other building shows its usage.
        /// Always from 0 to 1. Not a number counts as 0.
        /// </summary>
        public static float ShareOf(BuildingReport report)
        {
            if (report == null)
            {
                return 0f;
            }

            float share = report.Snapshot.IsFleet
                ? UsageCalculator.Fleet(report.Snapshot.FleetInUse, report.Snapshot.FleetSize)
                : report.Usage;
            return float.IsNaN(share) ? 0f : Math.Max(0f, Math.Min(1f, share));
        }

        /// <summary>The width of a label: its text plus the padding, between the narrowest and the widest label.</summary>
        public static float LabelWidth(float textWidth)
        {
            float wanted = float.IsNaN(textWidth) ? 0f : textWidth + LabelPadding;
            return Math.Max(LabelMinWidth, Math.Min(LabelMaxWidth, wanted));
        }

        /// <summary>
        /// The name, cut with an ellipsis until <paramref name="widthOf"/> fits in <paramref name="maxWidth"/>. The name is
        /// returned as it is when it already fits. <paramref name="widthOf"/> gets a name and measures the whole label with it.
        /// </summary>
        public static string FitName(string name, Func<string, float> widthOf, float maxWidth)
        {
            if (string.IsNullOrEmpty(name))
            {
                return name ?? string.Empty;
            }

            if (widthOf(name) <= maxWidth)
            {
                return name;
            }

            // Binary search for the longest cut that fits: the widths grow with the length.
            const string ellipsis = "\u2026";
            string best = ellipsis;
            int low = 0;
            int high = name.Length - 1;
            while (low <= high)
            {
                int keep = (low + high) / 2;
                string candidate = name.Substring(0, keep).TrimEnd() + ellipsis;
                if (widthOf(candidate) <= maxWidth)
                {
                    best = candidate;
                    low = keep + 1;
                }
                else
                {
                    high = keep - 1;
                }
            }

            return best;
        }
    }
}
