using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class VoteRulesTests
    {
        [Theory]
        // asked, card shown in this session, drill, level, saved, messages All
        [InlineData(false, false, false, FireLevel.Large, true, true, true)]
        [InlineData(false, false, false, FireLevel.Moderate, true, true, true)]
        [InlineData(true, false, false, FireLevel.Large, true, true, false)] // asked before
        [InlineData(false, true, false, FireLevel.Large, true, true, false)] // a card was shown in this session
        [InlineData(false, false, true, FireLevel.Large, true, true, false)] // a drill
        [InlineData(false, false, false, FireLevel.Small, true, true, false)] // a small fire
        [InlineData(false, false, false, FireLevel.Large, false, true, false)] // not saved
        [InlineData(false, false, false, FireLevel.Large, true, false, false)] // messages are not All
        public void The_vote_is_asked_once_for_a_real_saved_fire(bool asked, bool card, bool drill, FireLevel level, bool saved, bool messages, bool expected)
        {
            Assert.Equal(expected, VoteRules.Asks(asked, card, drill, level, saved, messages));
        }
    }
}
