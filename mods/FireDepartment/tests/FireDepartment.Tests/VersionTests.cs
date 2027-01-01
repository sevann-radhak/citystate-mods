using System.IO;
using System.Text.RegularExpressions;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class VersionTests
    {
        [Fact]
        public void The_cards_of_1_9_1_and_1_9_0_have_their_pictures_and_the_others_have_none()
        {
            Assert.Equal("whatsnew-191.jpg", GuideRules.NewsPicture(GuideRules.ReleaseKey));
            Assert.Equal("whatsnew-190.jpg", GuideRules.NewsPicture(GuideRules.ExplosionsKey));
            foreach (string key in new[] { GuideRules.ReleaseKey, GuideRules.ExplosionsKey })
            {
                Assert.True(File.Exists(Path.Combine(FindModFolder(), "Images", GuideRules.NewsPicture(key))), key);
            }
            Assert.Null(GuideRules.NewsPicture(GuideRules.FiresKey));
            Assert.Null(GuideRules.NewsPicture(GuideRules.AdvisorNewsKey));
            Assert.Null(GuideRules.NewsPicture("fd_new_sum"));
        }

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
        [InlineData("1.0.0", true)]
        [InlineData("1.7.2", true)]
        [InlineData("1.8.0", true)]
        [InlineData("1.8.1", true)]
        [InlineData("1.9.0", true)]
        [InlineData("1.9.1", false)]
        public void A_seen_version_below_1_9_1_gets_a_card(string seen, bool card)
        {
            Assert.Equal(card, GuideRules.IsOlder(seen, GuideRules.NewsVersion()));
        }

        [Fact]
        public void Players_of_1_9_0_get_only_the_card_of_1_9_1()
        {
            Assert.Equal(new[] { "fd_new_191" }, GuideRules.NewsTexts("1.9.0", true, true));
            Assert.Empty(GuideRules.NewsTexts("1.9.1", true, true));
        }

        [Theory]
        [InlineData("1.8.0")]
        [InlineData("1.8.1")]
        public void Players_of_1_8_0_and_1_8_1_get_only_the_card_of_1_9_0(string seen)
        {
            Assert.Equal(new[] { "fd_new_190" }, GuideRules.NewsTexts(seen, true, true));
            Assert.Equal(new[] { "fd_new_190" }, GuideRules.NewsTexts(seen));
        }

        [Theory]
        [InlineData("1.7.3", false, false, "fd_new_190,fd_new_180")]
        [InlineData("1.7.2", false, false, "fd_new_190,fd_new_180")]
        [InlineData("1.7.1", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.7.0", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.6.0", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.5.0", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.4.0", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.2.0", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.0.0", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("", false, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.7.2", true, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.7.3", true, false, "fd_new_190,fd_new_180")]
        [InlineData("1.6.0", true, false, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.6.0", false, true, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.6.0", true, true, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.7.1", false, true, "fd_new_190,fd_new_180,fd_new_sum")]
        [InlineData("1.7.2", false, true, "fd_new_190,fd_new_180,fd_new_180_news")]
        [InlineData("1.7.3", false, true, "fd_new_190,fd_new_180,fd_new_180_news")]
        [InlineData("1.7.2", true, true, "fd_new_190,fd_new_180,fd_new_sum")]
        public void Older_players_get_the_card_of_1_9_0_then_the_cards_they_missed(string seen, bool landmarks, bool advisor, string expected)
        {
            Assert.Equal(expected.Split(','), GuideRules.NewsTexts(seen, landmarks, advisor));
        }

        [Fact]
        public void The_news_version_is_1_9_1_and_the_guide_window_uses_it()
        {
            Assert.Equal("1.9.1", GuideRules.NewsVersion());
            string window = File.ReadAllText(Path.Combine(FindModFolder(), "src", "UI", "GuideWindow.cs"));
            Assert.Contains("GuideRules.IsOlder(settings.seenVersion, GuideRules.NewsVersion())", window);
            Assert.Contains("GuideRules.NewsTexts(Settings.Current.seenVersion, City.LandmarkOffers, City.AdvisorPresent)", window);
            Assert.Contains("Texts.Get(\"fd_new_title\", GuideRules.CurrentVersion)", window);
        }

        [Fact]
        public void The_code_is_1_9_1()
        {
            Assert.Equal("1.9.1", GuideRules.CurrentVersion);
        }

        [Fact]
        public void From_1_9_1_no_news_window_opens()
        {
            Assert.False(GuideRules.IsOlder("1.9.1", GuideRules.NewsVersion()));
        }

        [Fact]
        public void The_city_advisor_check_uses_its_id_and_version_2_5_0()
        {
            string city = File.ReadAllText(Path.Combine(FindModFolder(), "src", "Game", "City.cs"));
            Assert.Contains("\"923bdccd9c6f465c97aee269d51ba38a\"", city);
            Assert.Contains("new System.Version(2, 5, 0)", city);
        }

        [Fact]
        public void Guide_and_news_never_come_back_by_themselves()
        {
            Assert.Equal(0, GuideRules.MostReturns);
            Assert.False(GuideRules.ComesBack(0, 4, GuideRules.MostReturns));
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
    }
}
