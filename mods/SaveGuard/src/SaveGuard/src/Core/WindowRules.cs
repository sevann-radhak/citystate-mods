using System;

namespace SaveGuard.Core
{
    [Flags]
    public enum GamePanels { None = 0, SaveLoad = 1, Menu = 2, Settings = 4, Budget = 8, Statistics = 16, Overlays = 32, Census = 64, Mods = 128 }

    // What the player has open in the game.
    public readonly struct GameScreen
    {
        public readonly GamePanels Panels;
        public readonly string Tool;

        public GameScreen(GamePanels panels, string tool)
        {
            Panels = panels;
            Tool = tool ?? "";
        }
    }

    public static class WindowRules
    {
        // The player went to another part of the game: a panel opened or closed, or a tool was chosen. Closing a tool does not count.
        public static bool MovedOn(GameScreen before, GameScreen now) =>
            before.Panels != now.Panels || (now.Tool.Length > 0 && now.Tool != before.Tool);
    }
}
