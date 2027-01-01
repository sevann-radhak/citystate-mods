using System;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The card that opens a monument or a landmark shows Images/unlock_id.jpg. Without the file the card has an empty place.</summary>
    public class UnlockPictureTests
    {
        [Fact]
        public void Every_monument_and_landmark_has_its_unlock_picture_of_912_by_513()
        {
            string images = Path.Combine(AppContext.BaseDirectory, "Images");
            foreach (string list in Directory.GetFiles(AppContext.BaseDirectory, "wonders*.json"))
            {
                foreach (string id in WonderCatalog.Parse(File.ReadAllText(list)).Wonders.Select(w => w.Id))
                {
                    string file = Path.Combine(images, "unlock_" + id + ".jpg");
                    Assert.True(File.Exists(file), "No picture for " + id + ": Images/unlock_" + id + ".jpg");
                    Assert.Equal((912, 513), SizeOf(File.ReadAllBytes(file)));
                }
            }
        }

        [Fact]
        public void No_unlock_picture_is_left_without_a_monument()
        {
            var ids = Directory.GetFiles(AppContext.BaseDirectory, "wonders*.json")
                .SelectMany(list => WonderCatalog.Parse(File.ReadAllText(list)).Wonders).Select(w => "unlock_" + w.Id + ".jpg").ToHashSet();
            Assert.All(Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Images"), "unlock_*.jpg"), file => Assert.Contains(Path.GetFileName(file), ids));
        }

        /// <summary>Width and height from the frame header of a JPEG file.</summary>
        private static (int, int) SizeOf(byte[] data)
        {
            int at = 2;
            while (at + 9 < data.Length)
            {
                int mark = data[at + 1];
                if (mark >= 0xC0 && mark <= 0xC3) return (data[at + 7] << 8 | data[at + 8], data[at + 5] << 8 | data[at + 6]);
                at += 2 + (data[at + 2] << 8 | data[at + 3]);
            }
            return (0, 0);
        }
    }
}
