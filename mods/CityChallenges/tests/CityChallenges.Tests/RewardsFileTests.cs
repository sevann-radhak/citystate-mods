using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The city-rewards.json format: the values, the refusals, and the safe write.</summary>
    public class RewardsFileTests
    {
        private const string Sample = "{ \"format\": \"city-rewards\", \"version\": 1,"
            + " \"highestLevel\": 5, \"path\": \"industry\", \"pathMonth\": 768, \"askedPath\": true,"
            + " \"lastPaidMonth\": 790, \"lastPath\": 1240.0, \"lastInterest\": 310.0, \"lastFestival\": 0 }";

        private static RewardsState Read(string text)
        {
            RewardsState state;
            string error;
            RewardsSave.TryRead(text, out state, out error);
            return state;
        }

        [Fact]
        public void The_sample_file_reads_into_its_values()
        {
            RewardsState state;
            string error;
            Assert.True(RewardsSave.TryRead(Sample, out state, out error));
            Assert.Null(error);
            Assert.Equal(5, state.HighestLevel);
            Assert.Equal(PathIds.Industry, state.Path);
            Assert.Equal(768, state.PathMonth);
            Assert.True(state.AskedPath);
            Assert.Equal(790, state.LastPaidMonth);
            Assert.Equal(1240, state.LastPath, 6);
            Assert.Equal(310, state.LastInterest, 6);
            Assert.Equal(0, state.LastFestival, 6);
            Assert.True(state.Usable);
        }

        [Fact]
        public void A_written_file_reads_back_with_the_same_values()
        {
            var state = new RewardsState
            {
                HighestLevel = 7, Path = PathIds.Traffic, PathMonth = 300, AskedPath = true, LastPaidMonth = 301,
                LastPath = 12.5, LastInterest = 3, LastFestival = 99.25
            };
            string text = RewardsSave.Write(state);
            RewardsState back = Read(text);

            Assert.Equal(7, back.HighestLevel);
            Assert.Equal(PathIds.Traffic, back.Path);
            Assert.Equal(300, back.PathMonth);
            Assert.True(back.AskedPath);
            Assert.Equal(301, back.LastPaidMonth);
            Assert.Equal(12.5, back.LastPath, 6);
            Assert.Equal(3, back.LastInterest, 6);
            Assert.Equal(99.25, back.LastFestival, 6);
        }

        [Fact]
        public void A_new_state_writes_no_path_and_reads_back_as_none()
        {
            string text = RewardsSave.Write(new RewardsState());
            Assert.Contains("\"path\":null", text.Replace(" ", string.Empty));

            RewardsState back = Read(text);
            Assert.Null(back.Path);
            Assert.Equal(-1, back.PathMonth);
            Assert.Equal(-1, back.LastPaidMonth);
            Assert.False(back.AskedPath);
            Assert.True(back.Usable);
        }

        [Fact]
        public void A_file_with_only_the_format_and_version_is_a_city_with_no_path()
        {
            RewardsState state = Read("{\"format\":\"city-rewards\",\"version\":1}");
            Assert.True(state.Usable);
            Assert.Equal(0, state.HighestLevel);
            Assert.Null(state.Path);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{\"format\":\"city-challenges\",\"version\":1}")]
        [InlineData("{\"format\":\"city-rewards\"}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":0}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":\"1\"}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"path\":\"moon\"}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"path\":5}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"highestLevel\":2.5}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"highestLevel\":-1}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"pathMonth\":-2}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"askedPath\":\"yes\"}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"lastPaidMonth\":1e300}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"lastPath\":-5}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"lastInterest\":\"12\"}")]
        [InlineData("{\"format\":\"city-rewards\",\"version\":1,\"lastFestival\":-0.5}")]
        public void A_file_that_cannot_be_used_is_kept_unchanged(string text)
        {
            RewardsState state;
            string error;
            Assert.False(RewardsSave.TryRead(text, out state, out error));
            Assert.NotNull(error);
            Assert.False(state.Usable);
            Assert.Equal(text, state.Unreadable);
            Assert.Equal(text, RewardsSave.Write(state));
        }

        [Fact]
        public void A_newer_version_is_kept_as_it_is_and_gives_no_benefits()
        {
            string newer = "{\"format\":\"city-rewards\",\"version\":3,\"path\":\"moon\",\"newField\":true}";
            RewardsState state;
            string error;
            Assert.False(RewardsSave.TryRead(newer, out state, out error));
            Assert.Contains("newer", error);
            Assert.False(state.Usable);
            Assert.Equal(newer, RewardsSave.Write(state));
        }

        [Fact]
        public void A_value_that_is_not_finite_is_written_as_zero()
        {
            string text = RewardsSave.Write(new RewardsState { LastPath = double.NaN, LastInterest = -3, LastFestival = double.PositiveInfinity });
            RewardsState back = Read(text);

            Assert.True(back.Usable);
            Assert.Equal(0, back.LastPath, 6);
            Assert.Equal(0, back.LastInterest, 6);
            Assert.Equal(0, back.LastFestival, 6);
        }

        [Fact]
        public void A_file_that_could_not_be_opened_is_not_written()
        {
            var state = new RewardsState { NotOpened = true, HighestLevel = 4 };
            Assert.False(state.Usable);
            Assert.Null(RewardsSave.Write(state));
        }

        [Fact]
        public void A_wonder_round_trips_and_a_city_with_one_is_version_2()
        {
            var state = new RewardsState { HighestLevel = 4, Path = PathIds.Industry };
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 803 });
            state.AskedWonders.Add("lighthouse");

            string text = RewardsSave.Write(state);
            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error));
            Assert.Null(error);
            Assert.Contains("\"version\": 2", text);
            Assert.Contains("\"wonders\": [", text);
            Assert.Contains("\"startMonth\": 803", text);
            Assert.Contains("\"askedWonders\": [", text);
            Assert.Single(back.Wonders);
            Assert.Equal("lighthouse", back.Wonders[0].Id);
            Assert.Equal(803, back.Wonders[0].StartMonth);
            Assert.Equal(new[] { "lighthouse" }, back.AskedWonders.ToArray());
        }

        [Fact]
        public void Two_monuments_and_a_wonder_round_trip_in_one_file()
        {
            var state = new RewardsState { HighestLevel = 4, Path = PathIds.Industry };
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 700 });
            state.Wonders.Add(new WonderRecord { Id = "stonehenge", StartMonth = 710 });
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 803 });
            state.AskedWonders.Add("obelisk");
            state.AskedWonders.Add("stonehenge");

            string text = RewardsSave.Write(state);
            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error));
            Assert.Null(error);
            Assert.Equal(3, back.Wonders.Count);
            Assert.Equal("obelisk", back.Wonders[0].Id);
            Assert.Equal(700, back.Wonders[0].StartMonth);
            Assert.Equal("stonehenge", back.Wonders[1].Id);
            Assert.Equal(710, back.Wonders[1].StartMonth);
            Assert.Equal("lighthouse", back.Wonders[2].Id);
            Assert.Equal(803, back.Wonders[2].StartMonth);
            Assert.Equal(new[] { "obelisk", "stonehenge" }, back.AskedWonders.ToArray());
        }

        [Fact]
        public void A_city_without_a_wonder_is_written_as_version_1()
        {
            string text = RewardsSave.Write(new RewardsState { HighestLevel = 3 });
            Assert.Contains("\"version\": 1", text);
            Assert.DoesNotContain("wonders", text);
            Assert.DoesNotContain("askedWonders", text);
        }

        [Fact]
        public void A_version_1_file_with_a_wonder_list_is_read()
        {
            RewardsState state = Read("{\"format\":\"city-rewards\",\"version\":1,\"wonders\":[{\"id\":\"lighthouse\",\"startMonth\":-1}],\"askedWonders\":[\"lighthouse\"]}");
            Assert.True(state.Usable);
            Assert.Equal(-1, state.Wonders[0].StartMonth);
            Assert.Single(state.AskedWonders);
        }

        [Fact]
        public void An_unknown_wonder_id_is_kept_and_written_back()
        {
            string text = "{\"format\":\"city-rewards\",\"version\":2,\"wonders\":[{\"id\":\"moonbase\",\"startMonth\":10}],\"askedWonders\":[\"moonbase\"]}";
            RewardsState state;
            string error;
            Assert.True(RewardsSave.TryRead(text, out state, out error));
            Assert.Equal("moonbase", state.Wonders[0].Id);
            Assert.Contains("moonbase", RewardsSave.Write(state));
        }

        [Theory]
        [InlineData("\"wonders\":5")]
        [InlineData("\"wonders\":[5]")]
        [InlineData("\"wonders\":[{\"startMonth\":3}]")]
        [InlineData("\"wonders\":[{\"id\":\"\",\"startMonth\":3}]")]
        [InlineData("\"wonders\":[{\"id\":\"lighthouse\"}]")]
        [InlineData("\"wonders\":[{\"id\":\"lighthouse\",\"startMonth\":2.5}]")]
        [InlineData("\"wonders\":[{\"id\":\"lighthouse\",\"startMonth\":-2}]")]
        [InlineData("\"wonders\":[{\"id\":\"lighthouse\",\"startMonth\":1},{\"id\":\"lighthouse\",\"startMonth\":2}]")]
        [InlineData("\"askedWonders\":\"lighthouse\"")]
        [InlineData("\"askedWonders\":[3]")]
        public void A_wonder_value_that_is_not_right_refuses_the_file(string field)
        {
            string text = "{\"format\":\"city-rewards\",\"version\":2," + field + "}";
            RewardsState state;
            string error;
            Assert.False(RewardsSave.TryRead(text, out state, out error));
            Assert.False(state.Usable);
            Assert.Equal(text, RewardsSave.Write(state));
        }

        [Fact]
        public void A_1_2_file_reads_as_before()
        {
            RewardsState state = Read(Sample);
            Assert.True(state.Usable);
            Assert.Empty(state.Wonders);
            Assert.Empty(state.AskedWonders);
            Assert.Equal(5, state.HighestLevel);
        }

        [Fact]
        public void The_file_has_its_name()
        {
            Assert.Equal("city-rewards.json", RewardsSave.FileName);
            Assert.Equal("city-challenges.json", CitySave.FileName);
        }

        [Fact]
        public void The_rewards_file_is_written_into_its_own_name_with_the_safe_save()
        {
            string folder = Path.Combine(Path.GetTempPath(), "cc-rewards-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string text = RewardsSave.Write(new RewardsState { HighestLevel = 3 });
                SaveResult result = SaveWriter.Save(folder, text, null, null, RewardsSave.FileName, File.WriteAllText);

                Assert.Equal(SaveOutcome.Written, result.Outcome);
                Assert.True(File.Exists(Path.Combine(folder, "city-rewards.json")));
                Assert.False(File.Exists(Path.Combine(folder, "city-challenges.json")));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void When_the_paths_cannot_be_written_the_previous_paths_file_is_copied()
        {
            string folder = Path.Combine(Path.GetTempPath(), "cc-rewards-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string previous = Path.Combine(folder, "previous.json");
                File.WriteAllText(previous, "{\"format\":\"city-rewards\",\"version\":1,\"highestLevel\":4}");
                string target = Path.Combine(folder, "target");
                Directory.CreateDirectory(target);

                SaveResult result = SaveWriter.Save(target, "{}", previous, null, RewardsSave.FileName,
                    (path, text) => { throw new IOException("disk full"); });

                Assert.Equal(SaveOutcome.KeptPrevious, result.Outcome);
                Assert.Equal("IOException", result.WriteError);
                Assert.Equal(File.ReadAllText(previous), File.ReadAllText(Path.Combine(target, RewardsSave.FileName)));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
