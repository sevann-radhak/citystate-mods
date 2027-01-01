using System;
using System.IO;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    /// <summary>The log lines that say why fire stations were late or stay police stations (1.9.1).</summary>
    public class StationReportTests
    {
        [Fact]
        public void The_warning_keeps_its_first_words_and_says_the_reason_and_what_to_do()
        {
            string line = StationReport.Stay(2, "the signs are late");
            Assert.StartsWith("Fire stations of this save that stay police stations: 2. Reason: the signs are late.", line);
            Assert.Contains("not lost", line);
            Assert.Contains("Load the city again", line);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Without_a_reason_the_load_did_not_ask_the_mod(string reason)
        {
            Assert.Contains(StationReport.NotAsked, StationReport.Stay(1, reason));
        }

        [Fact]
        public void An_error_is_one_short_line()
        {
            Assert.Equal("InvalidOperationException: a b", StationReport.Short(new InvalidOperationException("a\nb.")));
            Assert.Equal(200, StationReport.Short(new Exception(new string('x', 999))).Length);
        }

        [Fact]
        public void A_late_start_is_written_with_its_first_error()
        {
            Assert.EndsWith("First try: no signs.", StationReport.ReadyLate("no signs"));
        }

        /// <summary>The second try runs before the lots of a save are changed, and no released version fails on purpose.</summary>
        [Fact]
        public void The_load_tries_again_and_the_test_switch_is_off()
        {
            string game = Path.Combine(PublishedFilesTests.ModFolder(), "src", "Game");
            string saves = File.ReadAllText(Path.Combine(game, "StationSaves.cs"));
            int restore = saves.IndexOf("internal static void Restore(LotData[] lots)", StringComparison.Ordinal);
            Assert.InRange(saves.IndexOf("MakeReady();", restore, StringComparison.Ordinal), restore, saves.IndexOf("if (!StationContent.Ready)", restore, StringComparison.Ordinal));
            Assert.Contains("internal static int FailuresForTest;", File.ReadAllText(Path.Combine(game, "StationContent.cs")));
        }
    }
}
