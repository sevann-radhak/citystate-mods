using System;
using System.IO;
using Xunit;

namespace FireDepartment.Tests
{
    // The rules of a drill that live in the game classes, which cannot run here: the source must keep them.
    public class DrillSourceTests
    {
        private static readonly string Src = Path.Combine(FindModFolder(), "src");

        [Fact]
        public void End_returns_for_a_drill_before_the_damage_and_the_count()
        {
            string runner = Read("Game", "FireRunner.cs");
            string end = Between(runner, "private void End(ActiveFire fire", "// ---------- survey");
            int drill = end.IndexOf("if (fire.Drill)", StringComparison.Ordinal);
            Assert.True(drill >= 0, "End has no check for a drill");
            Assert.True(drill < end.IndexOf("State.Damages.Add", StringComparison.Ordinal), "the drill check comes after the damage");
            Assert.True(drill < end.IndexOf("State.History.Count", StringComparison.Ordinal), "the drill check comes after the count");
            Assert.True(drill < end.IndexOf("State.Scars.Add", StringComparison.Ordinal), "the drill check comes after the scar");
            Assert.True(drill < end.IndexOf("State.History.AddEvent", StringComparison.Ordinal), "the drill check comes after the event");
        }

        [Fact]
        public void No_new_fire_starts_while_a_drill_runs()
        {
            Assert.Contains("if (!DrillRuns && State.Active.Count < FireState.MaxSavedFires", Read("Game", "FireRunner.cs"));
        }

        [Fact]
        public void The_option_fires_off_does_not_remove_a_drill()
        {
            Assert.Contains("(!fire.Drill && Settings.Current.fires == FireFrequency.Off)", Read("Game", "FireRunner.cs"));
        }

        [Fact]
        public void A_drill_makes_no_smoke_on_the_walls()
        {
            Assert.Contains("if (fire == null || fire.Drill) return soot;", Read("Game", "FireRunner.cs"));
        }

        [Fact]
        public void A_drill_is_not_remembered_in_the_history_and_is_forecast_as_saved()
        {
            string runner = Read("Game", "FireRunner.cs");
            Assert.Contains("if (!drill) State.History.RememberFire(index, City.Month);", runner);
            Assert.Contains("if (drill) forecast = Drills.Forecast(forecast);", runner);
            Assert.Contains("if (drill) fire.AsDrill();", runner);
        }

        [Fact]
        public void The_drill_shows_its_own_messages_and_the_result_is_shown_with_only_losses()
        {
            string messages = Read("UI", "FireMessages.cs");
            Assert.Contains("\"fd_drill_start\"", messages);
            Assert.Contains("\"fd_drill_end\"", messages);
            Assert.Contains("outcome == FireOutcome.Saved && !fire.Drill", messages);
        }

        [Fact]
        public void The_drill_result_gets_its_number_of_seconds()
        {
            Assert.Contains("Texts.Get(key, Math.Round(bound.Fire.Arrival))", Read("UI", "FireMessages.cs"));
        }

        [Fact]
        public void There_is_no_request_for_a_vote_on_steam()
        {
            Assert.DoesNotContain("OpenItemPage", Read("UI", "NoticeWindow.cs"));
            Assert.DoesNotContain("Vote", Read("UI", "FireUi.cs"));
            Assert.DoesNotContain("voteAsked", Read("Game", "Settings.cs"));
        }

        [Fact]
        public void The_other_source_note_is_saved_when_the_window_opens()
        {
            Assert.Contains("public bool otherSourceSeen;", Read("Game", "Settings.cs"));
            Assert.Contains("Settings.Current.otherSourceSeen = true;", Read("UI", "NoticeWindow.cs"));
            Assert.Contains("!Settings.Current.otherSourceSeen", Read("UI", "FireUi.cs"));
        }

        [Fact]
        public void New_players_start_with_losses_only_alarm_radio_and_no_report_card()
        {
            string settings = Read("Game", "Settings.cs");
            Assert.Contains("public MessageMode messages = MessageMode.LossesOnly;", settings);
            Assert.Contains("public RadioCalls radioCalls = RadioCalls.AlarmOnly;", settings);
            Assert.Contains("public int radioVolume = 1;", settings);
            Assert.Contains("public bool fireReport;", settings);
        }

        [Fact]
        public void The_report_card_is_off_unless_the_player_turns_it_on()
        {
            Assert.Contains("!Settings.Current.fireReport", Read("UI", "FireReport.cs"));
            Assert.Contains("ui.AddToggle(Texts.Get(\"fd_opt_report\")", Read("UI", "OptionsPage.cs"));
        }

        [Fact]
        public void The_drill_button_has_its_answers_and_the_other_source_line()
        {
            string panel = Read("UI", "SafetyPanel.cs");
            Assert.Contains("\"fd_drill_button\"", panel);
            Assert.Contains("\"fd_drill_running\"", panel);
            Assert.Contains("\"fd_other_line\"", panel);
            Assert.Contains("ModLog.Try(\"Fire drill\"", panel);
        }

        private static string Read(params string[] parts)
        {
            string[] path = new string[parts.Length + 1];
            path[0] = Src;
            Array.Copy(parts, 0, path, 1, parts.Length);
            return File.ReadAllText(Path.Combine(path));
        }

        private static string Between(string text, string start, string end)
        {
            int from = text.IndexOf(start, StringComparison.Ordinal);
            Assert.True(from >= 0, "not found: " + start);
            int to = text.IndexOf(end, from, StringComparison.Ordinal);
            Assert.True(to > from, "not found after: " + start);
            return text.Substring(from, to - from);
        }

        private static string FindModFolder()
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "src", "FireDepartment");
                if (Directory.Exists(Path.Combine(mod, "Loc"))) return mod;
            }
            throw new DirectoryNotFoundException("The Loc folder is not above " + AppContext.BaseDirectory);
        }
    }
}
