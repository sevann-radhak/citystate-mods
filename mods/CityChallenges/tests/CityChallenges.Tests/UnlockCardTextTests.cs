using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// City Challenges 1.7: the texts of the unlock card are filled in every language (no raw "{" on screen),
    /// and the three notice texts of the old wonder-ready notice are gone from the files.
    /// </summary>
    public class UnlockCardTextTests
    {
        private static readonly string[] Files =
        {
            "English.json", "Dutch.json", "German.json", "French.json", "Italian.json", "Japanese.json", "Korean.json",
            "Polish.json", "Portuguese Brazil.json", "Russian.json", "Simplified Chinese.json", "Spanish.json", "Thai.json", "Turkish.json"
        };

        private static readonly string[] RemovedKeys = { "notice.wonderReady", "notice.monumentReady", "notice.landmarkReady" };

        private static TextTable Table(string file)
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, file)));
        }

        [Fact]
        public void The_card_texts_are_filled_in_every_language()
        {
            foreach (string file in Files)
            {
                TextTable texts = Table(file);
                var lines = new List<string>
                {
                    texts.Get(TextKeys.UnlockTitle, 2),
                    texts.Get(TextKeys.UnlockPath, "Factory", 3, 2),
                    texts.Get(TextKeys.WonderIncome, "2.5"),
                    texts.Get(TextKeys.LandmarkSecond),
                    texts.Get(TextKeys.UnlockBuild),
                    texts.Get(TextKeys.UnlockLater),
                    texts.Get(TextKeys.UnlockNew)
                };
                foreach (string line in lines) Assert.DoesNotContain("{", line);
            }
        }

        [Fact]
        public void The_removed_notice_texts_are_not_in_the_keys_or_the_files()
        {
            foreach (string key in RemovedKeys) Assert.DoesNotContain(key, TextKeys.Fixed);
            foreach (string file in Files)
            {
                string text = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, file));
                foreach (string key in RemovedKeys) Assert.DoesNotContain("cc_" + key, text);
            }
        }

        [Fact]
        public void The_kept_wonder_ready_texts_are_still_in_the_files()
        {
            string english = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json"));
            Assert.Contains("cc_wonder.ready", english);
            Assert.Contains("cc_wonder.readySite", english);
        }
    }
}
