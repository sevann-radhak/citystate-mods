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
        public void Players_of_older_versions_get_the_older_card_after_the_card_of_1_7_2(string seen, string key)
        {
            Assert.Equal(new[] { "fd_new_172", key }, GuideRules.NewsTexts(seen));
        }

        [Theory]
        [InlineData("1.7.0")]
        [InlineData("1.7.1")]
        [InlineData("1.7.2")]
        public void Players_of_1_7_0_to_1_7_2_get_only_the_card_of_1_7_2(string seen)
        {
            Assert.Equal(new[] { "fd_new_172" }, GuideRules.NewsTexts(seen));
        }

        [Theory]
        [InlineData("1.0.0", true)]
        [InlineData("1.2.1", true)]
        [InlineData("1.3.2", true)]
        [InlineData("1.4.0", true)]
        [InlineData("1.5.0", true)]
        [InlineData("1.6.0", true)]
        [InlineData("1.7.0", true)]
        [InlineData("1.7.1", true)]
        [InlineData("1.7.2", false)]
        public void A_seen_version_below_1_7_2_gets_the_news_card_of_1_7_2(string seen, bool card)
        {
            Assert.Equal(card, GuideRules.IsOlder(seen, GuideRules.NewsVersion));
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
        public void The_news_version_is_1_7_2_and_the_guide_window_uses_it()
        {
            Assert.Equal("1.7.2", GuideRules.NewsVersion);
            string window = File.ReadAllText(Path.Combine(FindModFolder(), "src", "UI", "GuideWindow.cs"));
            Assert.Contains("GuideRules.IsOlder(settings.seenVersion, GuideRules.NewsVersion)", window);
            Assert.Contains("Texts.Get(\"fd_new_title\", GuideRules.NewsVersion)", window);
        }

        [Fact]
        public void The_code_is_1_7_2()
        {
            Assert.Equal("1.7.2", GuideRules.CurrentVersion);
        }

        [Fact]
        public void From_1_7_2_no_news_window_opens()
        {
            Assert.False(GuideRules.IsOlder("1.7.2", GuideRules.NewsVersion));
        }

        [Fact]
        public void Guide_and_news_never_come_back_by_themselves()
        {
            Assert.Equal(0, GuideRules.MostReturns);
            Assert.False(GuideRules.ComesBack(0, 4, GuideRules.MostReturns));
        }
    }
}
