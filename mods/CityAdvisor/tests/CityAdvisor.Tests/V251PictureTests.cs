using System.IO;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.5.1: the picture of a news card. The 2.5.1 and 2.6.0 cards have one, and their files are in the Images folder.</summary>
    public class V251PictureTests
    {
        private static string ImagesFolder() => Path.Combine(Directory.GetParent(LocFiles.Folder()).FullName, "Images");

        [Fact]
        public void OnlyTheVersion251CardHasAPicture()
        {
            // 2.7.0 (achievements and private schools) and 2.6.0 (zones and parks) also have a picture.
            var pictured = WhatsNew.Table.Where(c => c.Picture != null).ToList();
            Assert.Equal(new[] { "2.7.0", "2.6.0", "2.5.1" }, pictured.Select(c => c.Version));
            var card = pictured.Single(c => c.Version == "2.5.1");
            Assert.Equal(WhatsNewTheme.Transport, card.Theme);   // the fallback when the file is missing
        }

        [Fact]
        public void APictureNameHasNoFolderInIt()
        {
            foreach (WhatsNewCard card in WhatsNew.Table.Where(c => c.Picture != null))
            {
                Assert.Equal(Path.GetFileName(card.Picture), card.Picture);
            }
        }

        [Fact]
        public void EveryPictureIsAFileOfAtMost400KB()
        {
            foreach (WhatsNewCard card in WhatsNew.Table.Where(c => c.Picture != null))
            {
                string path = Path.Combine(ImagesFolder(), card.Picture);
                Assert.True(File.Exists(path), "Missing picture: " + path + " (expected until the screenshot is approved)");
                Assert.True(new FileInfo(path).Length <= 400 * 1024, card.Picture + " is larger than 400 KB");
            }
        }
    }
}
