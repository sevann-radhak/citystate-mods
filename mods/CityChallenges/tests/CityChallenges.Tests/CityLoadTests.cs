using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The load and save rules of one city.</summary>
    public class CityLoadTests
    {
        [Fact]
        public void NoFile_IsANewCity_AndIsWritten()
        {
            LoadResult loaded = CityLoad.Read(null, null);
            Assert.True(loaded.CanCount);
            Assert.Null(loaded.Problem);
            Assert.Null(loaded.State.Unreadable);
            Assert.NotNull(CityLoad.Text(loaded.State, loaded.CanCount));
        }

        [Theory]
        [InlineData("{\"format\":\"city-challenges\",\"version\":99}")]
        [InlineData("not json at all {")]
        [InlineData("{\"format\":\"other\",\"version\":1}")]
        public void UnreadableSave_WritesBackTheSameText(string text)
        {
            LoadResult loaded = CityLoad.Read(text, null);
            Assert.True(loaded.CanCount);
            Assert.NotNull(loaded.Problem);
            Assert.Equal(text, loaded.State.Unreadable);
            Assert.Equal(text, CityLoad.Text(loaded.State, loaded.CanCount));
        }

        [Fact]
        public void FileThatCannotBeOpened_CountsNothingAndWritesNothing()
        {
            LoadResult loaded = CityLoad.Read(null, "IOException: the file is in use");
            Assert.False(loaded.CanCount);
            Assert.NotNull(loaded.Problem);
            Assert.Null(CityLoad.Text(loaded.State, loaded.CanCount));
        }

        [Fact]
        public void ReadableSave_RoundTrips()
        {
            var state = new CityState { HistoryChecked = true, LastMonth = 42 };
            state.Medals["settlers"] = new MedalRecord { ChallengeId = "settlers", Level = MedalLevel.Bronze, Month = 3 };
            string text = CityLoad.Text(state, true);

            LoadResult loaded = CityLoad.Read(text, null);
            Assert.True(loaded.CanCount);
            Assert.Null(loaded.Problem);
            Assert.True(loaded.State.HistoryChecked);
            Assert.Equal(42, loaded.State.LastMonth);
            Assert.Equal(MedalLevel.Bronze, loaded.State.LevelOf("settlers"));
        }

        [Fact]
        public void Text_NullState_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() => CityLoad.Text(null, true));
        }
    }
}
