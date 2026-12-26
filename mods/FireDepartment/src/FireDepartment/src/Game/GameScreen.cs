using System;
using System.Runtime.CompilerServices;

namespace FireDepartment.Game
{
    /// <summary>
    /// What the player has open in the game: a tool, a menu or a window. Two equal values: the player opened and closed nothing.
    /// The windows of the mod use it to give way to the game.
    /// </summary>
    internal readonly struct GameScreen : IEquatable<GameScreen>
    {
        private const int MapsMenu = 1 << 1;
        private const int BuildingPanel = 1 << 6;

        private readonly string tool; // null: none
        private readonly int windows; // one bit for each menu or window

        private GameScreen(string tool, int windows)
        {
            this.tool = tool;
            this.windows = windows;
        }

        /// <summary>Only the city: no tool, no menu and no window of the game.</summary>
        internal static GameScreen City => default;

        /// <summary>Cheap: call it each frame. When a game update removes one of the parts, the answer is always <see cref="City"/>.</summary>
        internal static GameScreen Now()
        {
            try
            {
                return Read();
            }
            catch (Exception ex)
            {
                ModLog.Error("Open windows of the game", ex);
                return City;
            }
        }

        /// <summary>
        /// The same, for the fire safety map: the maps menu does not count, because the button of the map is in it, and neither does
        /// the building panel of the game, which the same click on a building opens: the card of the map stays beside it.
        /// </summary>
        internal static GameScreen NowWithoutMaps()
        {
            GameScreen now = Now();
            return new GameScreen(now.tool, now.windows & ~(MapsMenu | BuildingPanel));
        }

        public bool Equals(GameScreen other) => tool == other.tool && windows == other.windows;

        public override bool Equals(object other) => other is GameScreen screen && Equals(screen);

        public override int GetHashCode() => (tool, windows).GetHashCode();

        // A method of its own: the error of a missing game member is then an error in the call, which the caller catches.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GameScreen Read()
        {
            ToolManager tools = ToolManager._;
            MainInterface main = MainInterface._;
            int windows = Bit(0, tools.optionsOpen)
                | (tools.overlayOpen ? MapsMenu : 0)
                | Bit(2, PlayerSettings._ != null && PlayerSettings._.settingsPanelOpened)
                | Bit(3, SGModUI.IsOpen)
                | Bit(4, MainInterface.IsCenterPanelOpen(main.budgetPanel))
                | Bit(5, MainInterface.IsCenterPanelOpen(main.statsPanel))
                | Bit(6, Census._ != null && Census._.isActiveAndEnabled)
                | Bit(7, CensusAgent._ != null && CensusAgent._.isActiveAndEnabled);
            return new GameScreen(string.IsNullOrEmpty(tools.openMainTool) ? null : tools.openMainTool, windows);
        }

        private static int Bit(int number, bool open) => open ? 1 << number : 0;
    }
}
