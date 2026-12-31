using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 C: the reason lines of a place. Pure: keys and rounded numbers.</summary>
    public class V260ReasonTests
    {
        [Fact]
        public void NeutralAndUnknownReasonsGiveNoLine()
        {
            Assert.Null(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Commute, ZoneVote.Neutral, 300f)));
            Assert.Null(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Security, ZoneVote.Unknown, 0f)));
            Assert.Null(ZoneReasonText.Of(null));
        }

        [Fact]
        public void CommuteIsShownInMinutes()
        {
            ZoneReasonLine line = ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Commute, ZoneVote.For, 400f));
            Assert.Equal(LotCheckKeys.ReasonCommuteFor, line.Key);
            Assert.Equal(7, line.Args[0]);   // 400 s is 6.7 min
            Assert.False(line.Against);
            Assert.True(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Commute, ZoneVote.Against, 800f)).Against);
        }

        [Fact]
        public void KindsWithOnlyOneVoteGiveNoOtherVote()
        {
            Assert.Null(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Unemployed, ZoneVote.Against, 3f)));
            Assert.Null(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.HomesNear, ZoneVote.For, 0f)));
            Assert.Null(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Traffic, ZoneVote.For, 0.9f)));
            Assert.Equal(LotCheckKeys.ReasonTrafficAgainst, ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Traffic, ZoneVote.Against, 0.4f)).Key);
        }

        [Fact]
        public void TrafficIsShownAsAPercentOfFreeFlow()
        {
            ZoneReasonLine line = ZoneReasonText.Of(new ZoneReason(ZoneFactKind.Traffic, ZoneVote.Against, 0.42f));
            Assert.Equal(42, line.Args[0]);
        }

        [Fact]
        public void EveryLineKeyIsInTheKeyList()
        {
            var kinds = new[] { ZoneFactKind.Land, ZoneFactKind.Commute, ZoneFactKind.AirAndCalm, ZoneFactKind.Security, ZoneFactKind.Nature,
                ZoneFactKind.SchoolAndHospital, ZoneFactKind.Unemployed, ZoneFactKind.Residents, ZoneFactKind.HomesNear, ZoneFactKind.Traffic };
            foreach (ZoneFactKind kind in kinds)
            {
                foreach (ZoneVote vote in new[] { ZoneVote.For, ZoneVote.Against })
                {
                    ZoneReasonLine line = ZoneReasonText.Of(new ZoneReason(kind, vote, 1f));
                    if (line != null)
                    {
                        Assert.Contains(line.Key, LotCheckKeys.Keys);
                    }
                }
            }
        }

        [Fact]
        public void PlaceLinesAreForThenAgainst()
        {
            var place = new ZonePlace
            {
                For = new[] { new ZoneReason(ZoneFactKind.Land, ZoneVote.For, 46f), new ZoneReason(ZoneFactKind.Nature, ZoneVote.For, 71f) },
                Against = new[] { new ZoneReason(ZoneFactKind.SchoolAndHospital, ZoneVote.Against, 0.6f) },
            };
            List<ZoneReasonLine> lines = ZoneReasonText.LinesOf(place).ToList();
            Assert.Equal(3, lines.Count);
            Assert.Equal(LotCheckKeys.ReasonLand, lines[0].Key);
            Assert.Equal(LotCheckKeys.ReasonNatureFor, lines[1].Key);
            Assert.True(lines[2].Against);
            Assert.Empty(ZoneReasonText.LinesOf(null));
        }
        [Fact]
        public void TheMissingServiceIsAText()
        {
            ZoneReasonLine line = ZoneReasonText.Of(new ZoneReason(ZoneFactKind.SchoolAndHospital, ZoneVote.Against, 0.6f,
                CityAdvisor.src.Core.Coverage.CoverageService.Hospital));
            Assert.Equal(LotCheckKeys.ReasonServicesAgainst, line.Key);
            var reference = Assert.IsType<CityAdvisor.src.Core.Advising.TextRef>(line.Args[0]);
            Assert.Equal(LotCheckKeys.ZoneServiceHospital, reference.Key);
            var school = (CityAdvisor.src.Core.Advising.TextRef)ZoneReasonText.Of(new ZoneReason(ZoneFactKind.SchoolAndHospital, ZoneVote.Against, 0.6f,
                CityAdvisor.src.Core.Coverage.CoverageService.Elementary)).Args[0];
            Assert.Equal(LotCheckKeys.ZoneServiceElementary, school.Key);
            Assert.Null(ZoneReasonText.Of(new ZoneReason(ZoneFactKind.SchoolAndHospital, ZoneVote.Neutral, 0f)));
        }
    }
}
