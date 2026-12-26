using CityChallenges.Core;
using CityChallenges.Game;

namespace CityChallenges.UI
{
    /// <summary>The medal button in the mods bar. It opens and closes the window.</summary>
    internal static class MedalButton
    {
        internal static void Add()
        {
            SGModAPI.AddToolButton(Pictures.Button, ModTexts.Get(TextKeys.ModName), ChallengeWindow.Toggle);
        }
    }
}
