using System.Collections.Generic;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 B3: the card line about the wider streets.</summary>
    public class V170WideningTextTests
    {
        private static string Text(string key) => key switch
        {
            var k when k == BusAdviceKeys.WidenServices => "S({0})",
            var k when k == BusAdviceKeys.WidenMore => "{0} +{1}",
            var k when k == BusAdviceKeys.WidenOthers => "O({0})",
            var k when k == BusAdviceKeys.WidenNone => "NONE",
            var k when k == BusAdviceKeys.WidenSameWidth => "SAME",
            var k when k == BusAdviceKeys.WidenUnknown => "U({0})",
            var k when k == BusAdviceKeys.WidenTip => "TIP",
            _ => "?",
        };

        private static WideningBuilding Svc(int id) => new(id, true, 1);

        private static WideningResult Result(IReadOnlyList<WideningBuilding> services, int others, int unknown, bool same) =>
            new(services, others, unknown, same);

        [Fact]
        public void TwoServicesAreNamed()
        {
            var r = Result(new[] { Svc(1), Svc(2) }, 0, 0, false);
            Assert.Equal("S(A, B) TIP", WideningText.Line(r, new[] { "A", "B" }, Text));
        }

        [Fact]
        public void MoreThanThreeServicesNameThreeAndCountTheRest()
        {
            var r = Result(new[] { Svc(1), Svc(2), Svc(3), Svc(4), Svc(5) }, 0, 0, false);
            Assert.Equal("S(A, B, C +2) TIP", WideningText.Line(r, new[] { "A", "B", "C", "D", "E" }, Text));
        }

        [Fact]
        public void HomesAndBusinessesAreCountedOnly()
        {
            var r = Result(new List<WideningBuilding>(), 4, 0, false);
            Assert.Equal("O(4)", WideningText.Line(r, new string[0], Text));
        }

        [Fact]
        public void NoServiceAndNoBuildingGivesNone()
        {
            var r = Result(new List<WideningBuilding>(), 0, 0, false);
            Assert.Equal("NONE", WideningText.Line(r, new string[0], Text));
        }

        [Fact]
        public void SameWidthStreetsSayNothingIsInTheWay()
        {
            var r = Result(new List<WideningBuilding>(), 0, 0, true);
            Assert.Equal("SAME", WideningText.Line(r, new string[0], Text));
        }

        [Fact]
        public void AnUncheckedStreetHidesNoneAndSameWidth()
        {
            var r = Result(new List<WideningBuilding>(), 0, 2, false);
            Assert.Equal("U(2)", WideningText.Line(r, new string[0], Text));
        }

        [Fact]
        public void ServicesAndHomesGiveBothSentencesAndOneTip()
        {
            var r = Result(new[] { Svc(1) }, 4, 1, false);
            Assert.Equal("S(A) O(4) U(1) TIP", WideningText.Line(r, new[] { "A" }, Text));
        }

        [Fact]
        public void TheGeneralWarningStaysUntilEveryStreetIsChecked()
        {
            Assert.False(WideningText.ReplacesWarning(null));
            Assert.False(WideningText.ReplacesWarning(Result(new[] { Svc(1) }, 0, 1, false)));
            Assert.True(WideningText.ReplacesWarning(Result(new[] { Svc(1) }, 0, 0, false)));
            Assert.True(WideningText.ReplacesWarning(Result(new List<WideningBuilding>(), 0, 0, false)));
        }

        /// <summary>1.7.0 B6.3: the short note is the first sentence of the general one, in every language.</summary>
        [Fact]
        public void TheShortNoteIsTheStartOfTheGeneralNote()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                string shortNote = texts[BusAdviceKeys.CorridorNoteShort];
                string note = texts[BusAdviceKeys.CorridorNote];
                Assert.True(note.Length > shortNote.Length && note.StartsWith(shortNote, System.StringComparison.Ordinal), file);
            }
        }

        [Fact]
        public void NoTextMeansEmpty()
        {
            Assert.Equal(string.Empty, WideningText.Line(null, null, Text));
        }
    }
}
