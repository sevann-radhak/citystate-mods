using System;
using System.Collections.Generic;
using System.Globalization;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>One followed challenge on the follow panel: its name, its value now, and its progress or status.</summary>
    public sealed class FollowLine
    {
        public FollowLine(string title, string value, string detail)
        {
            Title = title;
            Value = value;
            Detail = detail;
        }

        public string Title { get; private set; }

        /// <summary>The value now, with its text ("Now 83"). "Now -" when the value does not exist yet.</summary>
        public string Value { get; private set; }

        /// <summary>The progress text when there is one, otherwise the status text.</summary>
        public string Detail { get; private set; }
    }

    /// <summary>The lines of the follow panel, in the order the player followed them. The texts come from the view model.</summary>
    public static class FollowLines
    {
        /// <summary>The text that stands for a value that does not exist yet.</summary>
        public const string NoValue = "-";

        /// <summary>Builds one line per followed challenge that is in the view, at most CityState.MaxFollowed lines.</summary>
        public static List<FollowLine> For(WindowView view, IEnumerable<string> followed, TextTable texts, CultureInfo culture)
        {
            if (view == null) throw new ArgumentNullException("view");
            if (followed == null) throw new ArgumentNullException("followed");
            if (texts == null) throw new ArgumentNullException("texts");
            if (culture == null) throw new ArgumentNullException("culture");

            var lines = new List<FollowLine>();
            foreach (string id in followed)
            {
                if (lines.Count >= CityState.MaxFollowed) break;
                ChallengeRow row = view.Challenges.Find(r => r.Id == id);
                if (row == null) continue;

                // No value yet (a metric that does not exist yet): a dash, never the fail value.
                string number = row.Value.HasValue ? FormatValue(row.Value.Value, culture) : NoValue;
                if (row.Value.HasValue && row.IsPercent) number = texts.Get(TextKeys.ValuePercent, number);
                string value = texts.Get(TextKeys.WindowNow, number);
                // A hidden row has no data: its status is shown, not the progress of an empty counter.
                string detail = row.Hidden || string.IsNullOrEmpty(row.ProgressText) ? row.StatusText : row.ProgressText;
                lines.Add(new FollowLine(row.Title, value, detail ?? string.Empty));
            }
            return lines;
        }

        /// <summary>Whole numbers for big values, up to two decimals for small ones.</summary>
        public static string FormatValue(double value, CultureInfo culture)
        {
            return Math.Abs(value) >= 100 ? value.ToString("N0", culture) : value.ToString("0.##", culture);
        }
    }
}
