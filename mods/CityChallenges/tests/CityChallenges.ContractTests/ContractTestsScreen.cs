using Xunit;

namespace CityChallenges.ContractTests
{
    /// <summary>The game members that show which windows and tools are open (GameScreen), checked against the installed game.</summary>
    public partial class ContractTests
    {
        [Fact]
        public void Game_screen_the_open_tools_and_windows_have_the_members_used()
        {
            WithGame("Game screen", check =>
            {
                NeedMembers("screen", "ToolManager", "_", "openMainTool", "optionsOpen", "overlayOpen");
                NeedMembers("screen", "PlayerSettings", "_", "settingsPanelOpened");
                NeedMembers("screen", "SGModUI", "IsOpen");
                NeedMembers("screen", "MainInterface", "_", "budgetPanel", "statsPanel", "IsCenterPanelOpen");
                NeedMembers("screen", "Census", "_");
                NeedMembers("screen", "CensusAgent", "_");
            });
        }
    }
}
