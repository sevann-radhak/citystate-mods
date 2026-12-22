using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class WindowRulesTests
    {
        [Fact]
        public void Nothing_changed_is_not_a_move()
        {
            var screen = new GameScreen(GamePanels.Menu, "Roads");
            Assert.False(WindowRules.MovedOn(screen, screen));
        }

        [Fact]
        public void A_panel_opened_is_a_move()
        {
            Assert.True(WindowRules.MovedOn(new GameScreen(GamePanels.None, ""), new GameScreen(GamePanels.SaveLoad, "")));
        }

        [Fact]
        public void A_panel_closed_is_a_move()
        {
            Assert.True(WindowRules.MovedOn(new GameScreen(GamePanels.Budget, ""), new GameScreen(GamePanels.None, "")));
        }

        [Fact]
        public void A_tool_chosen_is_a_move()
        {
            Assert.True(WindowRules.MovedOn(new GameScreen(GamePanels.None, ""), new GameScreen(GamePanels.None, "Roads")));
        }

        [Fact]
        public void Another_tool_chosen_is_a_move()
        {
            Assert.True(WindowRules.MovedOn(new GameScreen(GamePanels.None, "Roads"), new GameScreen(GamePanels.None, "Lots")));
        }

        [Fact]
        public void A_tool_closed_is_not_a_move()
        {
            Assert.False(WindowRules.MovedOn(new GameScreen(GamePanels.None, "Roads"), new GameScreen(GamePanels.None, "")));
        }

        [Fact]
        public void Null_tool_is_the_same_as_an_empty_tool()
        {
            Assert.Equal("", new GameScreen(GamePanels.None, null).Tool);
            Assert.False(WindowRules.MovedOn(new GameScreen(GamePanels.None, null), new GameScreen(GamePanels.None, "")));
        }
    }
}
