using System.IO;
using System.Text.RegularExpressions;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class VersionTests
    {
        [Fact]
        public void The_csproj_and_mod_json_have_the_version_of_the_code()
        {
            string mod = FindModFolder();
            string csproj = File.ReadAllText(Path.Combine(mod, "FireDepartment.csproj"));
            string json = File.ReadAllText(Path.Combine(mod, "mod.json"));

            Assert.Equal(GuideRules.CurrentVersion, Regex.Match(csproj, "<Version>([^<]+)</Version>").Groups[1].Value);
            Assert.Equal(GuideRules.CurrentVersion, Regex.Match(json, "\"version\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value);
        }

        [Theory]
        [InlineData("", "1.1.0", true)] // the first version, 1.0.0
        [InlineData("1.0.0", "1.1.0", true)]
        [InlineData("1.0.9", "1.1.0", true)]
        [InlineData("1.1.0", "1.1.0", false)]
        [InlineData("1.2.0", "1.1.0", false)]
        [InlineData("not a version", "1.1.0", true)]
        public void A_seen_version_is_older_when_it_is_below_the_version(string seen, string version, bool older)
        {
            Assert.Equal(older, GuideRules.IsOlder(seen, version));
        }

        [Theory]
        [InlineData("", "fd_new_170_first")] // the first version, 1.0.0
        [InlineData("1.0.0", "fd_new_170_first")]
        [InlineData("1.0.9", "fd_new_170_first")]
        [InlineData("1.1.0", "fd_new_170_older")]
        [InlineData("1.2.0", "fd_new_170_older")]
        [InlineData("1.2.1", "fd_new_170_older")]
        [InlineData("1.3.0", "fd_new_170_140")]
        [InlineData("1.3.1", "fd_new_170_140")]
        [InlineData("1.3.2", "fd_new_170_140")]
        [InlineData("1.4.0", "fd_new_170_140")]
        [InlineData("1.4.2", "fd_new_170_140")]
        [InlineData("1.5.0", "fd_new_170_150")]
        [InlineData("1.6.0", "fd_new_170")]
        public void Players_of_older_versions_get_the_older_card_after_the_fires_card(string seen, string key)
        {
            Assert.Equal(new[] { "fd_new_180", key }, GuideRules.NewsTexts(seen));
        }

        [Theory]
        [InlineData("1.7.0", new[] { "fd_new_180", "fd_new_172" })]
        [InlineData("1.7.1", new[] { "fd_new_180", "fd_new_172" })]
        [InlineData("1.7.2", new[] { "fd_new_180" })]
        [InlineData("1.7.3", new[] { "fd_new_180" })]
        public void Players_of_1_7_2_and_later_get_only_the_fires_card(string seen, string[] cards)
        {
            Assert.Equal(cards, GuideRules.NewsTexts(seen));
        }

        [Theory]
        [InlineData("1.0.0", true)]
        [InlineData("1.7.2", true)]
        [InlineData("1.7.3", true)]
        [InlineData("1.8.0", false)]
        public void A_seen_version_below_1_8_0_gets_the_fires_card(string seen, bool card)
        {
            Assert.Equal(card, GuideRules.IsOlder(seen, GuideRules.NewsVersion()));
        }

        [Theory]
        [InlineData("1.7.1", new[] { "fd_new_180", "fd_new_173" })]
        [InlineData("1.7.2", new[] { "fd_new_180", "fd_new_173" })]
        [InlineData("1.6.0", new[] { "fd_new_180", "fd_new_173" })]
        [InlineData("1.7.3", new[] { "fd_new_180" })]
        public void With_protected_landmarks_the_card_of_1_7_3_comes_after_the_fires_card(string seen, string[] cards)
        {
            Assert.Equal(cards, GuideRules.NewsTexts(seen, true));
        }

        [Theory]
        [InlineData("1.7.1", new[] { "fd_new_180", "fd_new_180_news" })]
        [InlineData("1.7.3", new[] { "fd_new_180", "fd_new_180_news" })]
        [InlineData("1.6.0", new[] { "fd_new_180", "fd_new_180_news" })]
        public void With_city_advisor_the_news_card_comes_after_the_fires_card(string seen, string[] cards)
        {
            Assert.Equal(cards, GuideRules.NewsTexts(seen, false, true));
        }

        [Theory]
        [InlineData("1.7.2", new[] { "fd_new_180", "fd_new_180_news", "fd_new_173" })]
        [InlineData("1.7.3", new[] { "fd_new_180", "fd_new_180_news" })]
        public void With_city_advisor_and_landmarks_the_cards_are_fires_news_then_landmarks(string seen, string[] cards)
        {
            Assert.Equal(cards, GuideRules.NewsTexts(seen, true, true));
        }

        [Fact]
        public void Without_mods_the_older_cards_are_as_before()
        {
            Assert.Equal(new[] { "fd_new_180" }, GuideRules.NewsTexts("1.7.2"));
            Assert.Equal(new[] { "fd_new_180", "fd_new_170" }, GuideRules.NewsTexts("1.6.0"));
        }

        [Fact]
        public void A_player_of_1_8_0_gets_no_card()
        {
            Assert.Empty(GuideRules.NewsTexts("1.8.0", true, true));
        }

        [Fact]
        public void The_city_advisor_check_uses_its_id_and_version_2_5_0()
        {
            string city = File.ReadAllText(Path.Combine(FindModFolder(), "src", "Game", "City.cs"));
            Assert.Contains("\"923bdccd9c6f465c97aee269d51ba38a\"", city);
            Assert.Contains("new System.Version(2, 5, 0)", city);
        }

        private static string FindModFolder()
        {
            for (var folder = new DirectoryInfo(System.AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "src", "FireDepartment");
                if (Directory.Exists(Path.Combine(mod, "Loc"))) return mod;
            }
            throw new DirectoryNotFoundException("The Loc folder is not above " + System.AppContext.BaseDirectory);
        }

        [Fact]
        public void The_news_version_is_1_8_0_and_the_guide_window_uses_it()
        {
            Assert.Equal("1.8.0", GuideRules.NewsVersion());
            string window = File.ReadAllText(Path.Combine(FindModFolder(), "src", "UI", "GuideWindow.cs"));
            Assert.Contains("GuideRules.IsOlder(settings.seenVersion, GuideRules.NewsVersion())", window);
            Assert.Contains("GuideRules.NewsTexts(Settings.Current.seenVersion, City.LandmarkOffers, City.AdvisorPresent)", window);
            Assert.Contains("Texts.Get(\"fd_new_title\", GuideRules.CurrentVersion)", window);
        }

        [Fact]
        public void The_code_is_1_8_0()
        {
            Assert.Equal("1.8.0", GuideRules.CurrentVersion);
        }

        [Fact]
        public void From_1_8_0_no_news_window_opens()
        {
            Assert.False(GuideRules.IsOlder("1.8.0", GuideRules.NewsVersion()));
        }

        [Fact]
        public void Guide_and_news_never_come_back_by_themselves()
        {
            Assert.Equal(0, GuideRules.MostReturns);
            Assert.False(GuideRules.ComesBack(0, 4, GuideRules.MostReturns));
        }
    }
}
