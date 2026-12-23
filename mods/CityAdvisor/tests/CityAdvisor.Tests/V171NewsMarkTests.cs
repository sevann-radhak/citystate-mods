using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// 1.7.1: the "What's new" version is stored as seen only when the window is really on screen. A window that did not open (the
    /// game's UI kit not ready, another window of the mod) must come back, and not be lost after a restart.
    /// </summary>
    public class V171NewsMarkTests
    {
        [Fact]
        public void TheVersionIsStoredOnlyOnceTheWindowIsOnScreen()
        {
            var session = new NewsSession();
            Assert.Equal(StartupWindow.News, session.Decide(true, "1.7.0", out _, out string decided));
            Assert.Equal(WhatsNew.CurrentVersion, decided);
            Assert.Null(session.TakeMark(false));                            // Not on screen: nothing is stored
            Assert.Equal(WhatsNew.CurrentVersion, session.TakeMark(true));   // On screen: stored once
            Assert.Null(session.TakeMark(true));
        }

        [Fact]
        public void AWindowThatDidNotOpenComesBackAtTheNextCity()
        {
            var session = new NewsSession();
            Assert.Equal(StartupWindow.News, session.Decide(true, "1.7.0", out _, out _));
            Assert.Null(session.TakeMark(false));
            session.Reset();   // The city unloads before the window ever opened
            Assert.Equal(StartupWindow.News, session.Decide(true, "1.7.0", out _, out string again));
            Assert.Equal(WhatsNew.CurrentVersion, again);
            Assert.Equal(WhatsNew.CurrentVersion, session.TakeMark(true));
        }

        [Fact]
        public void APlayerWithNoNewsGetsNoMark()
        {
            var session = new NewsSession();
            Assert.Equal(StartupWindow.None, session.Decide(true, WhatsNew.CurrentVersion, out _, out _));
            Assert.Null(session.TakeMark(true));
        }
    }
}
