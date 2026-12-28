using System;
using System.Collections.Generic;
using System.Globalization;
using CityChallenges.Logic;

namespace CityChallenges.Core
{
    /// <summary>The path line of the medal window: its text, and whether it has the "Paths" button.</summary>
    public sealed class PathLine
    {
        public string Text { get; set; }
        public bool ShowButton { get; set; }
    }

    /// <summary>One row of the path window.</summary>
    public sealed class PathRowView
    {
        public string Id { get; set; }
        public string Name { get; set; }

        /// <summary>What the path gives now, with the percent of the current step.</summary>
        public string Effect { get; set; }

        /// <summary>"Active", "Fits your city", or null.</summary>
        public string Mark { get; set; }

        /// <summary>The button text ("Choose" or "Confirm"). Null when the row has no button.</summary>
        public string Button { get; set; }

        public bool ButtonEnabled { get; set; }

        /// <summary>"You can change in N months." when the change is waiting. Null otherwise.</summary>
        public string WaitText { get; set; }
    }

    /// <summary>The path window: its rows and footer lines. Or only a text when the paths are locked or unreadable.</summary>
    public sealed class PathWindowView
    {
        public PathWindowView()
        {
            Rows = new List<PathRowView>();
            Footer = new List<string>();
        }

        /// <summary>The one text to show instead of the rows. Null when the rows are shown.</summary>
        public string Locked { get; set; }

        public List<PathRowView> Rows { get; private set; }

        /// <summary>The footer lines: interest, festival, change rule, limit, and the amounts of last month.</summary>
        public List<string> Footer { get; private set; }
    }

    /// <summary>
    /// The texts of the path line and the path window, from the mod's texts. Pure code: no Unity types.
    /// The game side only draws what these give.
    /// </summary>
    public static class PathsView
    {
        /// <summary>The mayor level the paths use: the higher of the file and the medals (P12).</summary>
        public static int Level(RewardsState state, int medalLevel)
        {
            return state == null ? medalLevel : PathsRules.EffectiveLevel(state, medalLevel);
        }

        /// <summary>
        /// The path line under the level line. An unreadable file shows its note here, with no button.
        /// Below level 3 with no path: "Paths open at mayor level 3." Without a path: "Choose a path", with the button.
        /// With a path: the path and the last month's benefit, with the button.
        /// </summary>
        public static PathLine Line(RewardsState state, int medalLevel, TextTable texts)
        {
            if (texts == null) throw new ArgumentNullException("texts");
            if (state == null || !state.Usable)
                return new PathLine { Text = state == null ? string.Empty : texts.Get(TextKeys.PathUnreadable), ShowButton = false };

            if (state.Path == null)
            {
                if (!PathsRules.Unlocked(Level(state, medalLevel)))
                    return new PathLine { Text = texts.Get(TextKeys.PathLocked), ShowButton = false };
                return new PathLine { Text = texts.Get(TextKeys.PathNone), ShowButton = true };
            }

            return new PathLine
            {
                Text = texts.Get(TextKeys.PathCurrent, texts.Get(TextKeys.PathName(state.Path)), Money(state.LastPath)),
                ShowButton = true
            };
        }

        /// <summary>
        /// The path window. <paramref name="fitPath"/> is the path that fits the city (null for none).
        /// <paramref name="pending"/> is the path whose first click was made: its button says "Confirm".
        /// </summary>
        public static PathWindowView Window(RewardsState state, int medalLevel, int totalMonths, string fitPath, string pending,
            bool benefitsOn, TextTable texts, int landmarkPoint = 0)
        {
            if (texts == null) throw new ArgumentNullException("texts");
            var view = new PathWindowView();
            if (state == null || !state.Usable)
            {
                view.Locked = texts.Get(TextKeys.PathUnreadable);
                return view;
            }

            int level = Level(state, medalLevel);
            if (!PathsRules.Unlocked(level) && state.Path == null)
            {
                view.Locked = texts.Get(TextKeys.PathLocked);
                return view;
            }

            int step = Math.Max(1, PathsRules.StepOf(level));
            foreach (string id in PathIds.All)
            {
                var row = new PathRowView
                {
                    Id = id,
                    Name = texts.Get(TextKeys.PathName(id)),
                    Effect = texts.Get(TextKeys.PathEffect(id), PathsRules.PathPercent(id, step) + (state.Path == id && PathsRules.PathPercent(id, step) > 0 ? Math.Max(0, landmarkPoint) : 0))
                };

                if (state.Path == id) row.Mark = texts.Get(TextKeys.PathActive);
                else if (fitPath == id) row.Mark = texts.Get(TextKeys.PathFits);

                int monthsLeft;
                ChoiceBlock block = PathsRules.Check(state, level, totalMonths, id, out monthsLeft);
                if (block != ChoiceBlock.Current)
                {
                    row.Button = pending == id ? texts.Get(TextKeys.PathConfirm) : texts.Get(TextKeys.PathChoose);
                    row.ButtonEnabled = block == ChoiceBlock.None;
                    if (block == ChoiceBlock.Waiting) row.WaitText = texts.Get(TextKeys.PathChangeIn, monthsLeft);
                }
                view.Rows.Add(row);
            }

            view.Footer.Add(texts.Get(TextKeys.PathInterest, PathsRules.InterestPercent(step)));
            view.Footer.Add(texts.Get(TextKeys.PathFestival));
            view.Footer.Add(texts.Get(TextKeys.PathChangeRule));
            view.Footer.Add(texts.Get(TextKeys.PathLimit));
            if (state.Path != null)
            {
                view.Footer.Add(texts.Get(TextKeys.PathCurrent, texts.Get(TextKeys.PathName(state.Path)), Money(state.LastPath)));
                view.Footer.Add(texts.Get(TextKeys.PathLastInterest, Money(state.LastInterest)));
            }
            if (!benefitsOn) view.Footer.Add(texts.Get(TextKeys.PathOff));
            return view;
        }

        /// <summary>A money amount as the window shows it: whole units, with the thousands separator.</summary>
        public static string Money(double amount)
        {
            double value = PathsMonth.Clean(amount);
            return Math.Round(value).ToString("N0", CultureInfo.CurrentCulture);
        }
    }
}
