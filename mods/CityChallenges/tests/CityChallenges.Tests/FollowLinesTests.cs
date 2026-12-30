using System.Collections.Generic;
using System.Globalization;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The lines of the follow panel: order, the limit of three, and the text of each line.</summary>
    public class FollowLinesTests
    {
        private static readonly TextTable Texts = new TextTable(new Dictionary<string, string>
        {
            { TextKeys.WindowNow, "Now {0}" }, { TextKeys.ValuePercent, "{0} %" }
        });

        private static ChallengeRow Row(string id, double? value, string progress, string status)
        {
            return new ChallengeRow
            {
                Id = id,
                Title = "Title " + id,
                Value = value,
                ProgressText = progress,
                StatusText = status
            };
        }

        private static WindowView View(params ChallengeRow[] rows)
        {
            return new WindowView { Challenges = new List<ChallengeRow>(rows) };
        }

        [Fact]
        public void A_percentage_value_has_the_percent_sign_and_a_missing_one_has_not()
        {
            ChallengeRow share = Row("a", 35.45, "", "");
            share.IsPercent = true;
            ChallengeRow none = Row("b", null, "", "");
            none.IsPercent = true;

            List<FollowLine> lines = FollowLines.For(View(share, none), new[] { "a", "b" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal("Now 35.45 %", lines[0].Value);
            Assert.Equal("Now -", lines[1].Value);
        }

        [Theory]
        [InlineData(Metric.Unemployment, true)]
        [InlineData(Metric.AbandonedShare, true)]
        [InlineData(Metric.CarShare, true)]
        [InlineData(Metric.DebtShare, true)]
        [InlineData(Metric.MiddleUpperShare, true)]
        [InlineData(Metric.ResidentialTaxMax, true)]
        [InlineData(Metric.QualityOfLife, false)]
        [InlineData(Metric.LandWaterLines, false)]
        public void Only_the_shares_and_rates_are_percentages(string metric, bool percent)
        {
            Assert.Equal(percent, Metric.IsPercent(metric));
        }

        [Fact]
        public void Lines_follow_the_order_the_player_followed()
        {
            WindowView view = View(Row("a", 1, "", "s-a"), Row("b", 2, "", "s-b"));

            List<FollowLine> lines = FollowLines.For(view, new[] { "b", "a" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal("Title b", lines[0].Title);
            Assert.Equal("Title a", lines[1].Title);
        }

        [Fact]
        public void At_most_three_lines_are_shown()
        {
            WindowView view = View(Row("a", 1, "", ""), Row("b", 1, "", ""), Row("c", 1, "", ""), Row("d", 1, "", ""));

            List<FollowLine> lines = FollowLines.For(view, new[] { "a", "b", "c", "d" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal(3, lines.Count);
        }

        [Fact]
        public void A_followed_id_that_is_not_in_the_view_is_skipped()
        {
            WindowView view = View(Row("a", 1, "", ""));

            List<FollowLine> lines = FollowLines.For(view, new[] { "missing", "a" }, Texts, CultureInfo.InvariantCulture);

            Assert.Single(lines);
            Assert.Equal("Title a", lines[0].Title);
        }

        [Fact]
        public void The_detail_is_the_progress_text_and_otherwise_the_status_text()
        {
            WindowView view = View(Row("p", 80, "7 of 12 mo.", "In progress"), Row("s", 80, "", "Gold"));

            List<FollowLine> lines = FollowLines.For(view, new[] { "p", "s" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal("7 of 12 mo.", lines[0].Detail);
            Assert.Equal("Gold", lines[1].Detail);
        }

        [Fact]
        public void The_value_line_shows_the_value_now_and_a_dash_when_there_is_no_value()
        {
            WindowView view = View(Row("v", 83, "", ""), Row("n", null, "", ""));

            List<FollowLine> lines = FollowLines.For(view, new[] { "v", "n" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal("Now 83", lines[0].Value);
            Assert.Equal("Now -", lines[1].Value);
        }

        [Fact]
        public void A_hidden_row_shows_its_status_and_not_the_progress_of_an_empty_counter()
        {
            var hidden = new ChallengeRow
            {
                Id = "h",
                Title = "Title h",
                Hidden = true,
                ProgressText = "0 of 12 months",
                StatusText = "No data for this city yet"
            };

            List<FollowLine> lines = FollowLines.For(View(hidden), new[] { "h" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal("No data for this city yet", lines[0].Detail);
        }

        [Fact]
        public void A_row_that_is_not_hidden_still_shows_its_progress()
        {
            var shown = new ChallengeRow
            {
                Id = "s",
                Title = "Title s",
                Hidden = false,
                ProgressText = "4 of 12 months",
                StatusText = "In progress"
            };

            List<FollowLine> lines = FollowLines.For(View(shown), new[] { "s" }, Texts, CultureInfo.InvariantCulture);

            Assert.Equal("4 of 12 months", lines[0].Detail);
        }

        [Fact]
        public void Big_values_have_no_decimals_and_small_values_keep_two()
        {
            Assert.Equal("12,345", FollowLines.FormatValue(12345.4, CultureInfo.InvariantCulture));
            Assert.Equal("0.5", FollowLines.FormatValue(0.5, CultureInfo.InvariantCulture));
            Assert.Equal("3.14", FollowLines.FormatValue(3.14159, CultureInfo.InvariantCulture));
        }

        [Fact]
        public void Nothing_followed_gives_no_lines()
        {
            List<FollowLine> lines = FollowLines.For(View(Row("a", 1, "", "")), new string[0], Texts, CultureInfo.InvariantCulture);

            Assert.Empty(lines);
        }
    }
}
