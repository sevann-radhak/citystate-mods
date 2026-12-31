using FireDepartment.Core;
using FireDepartment.Game;
using UnityEngine;

namespace FireDepartment.UI
{
    /// <summary>
    /// Watches the Services menu of the game. When the menu opens, the fire button is checked for a shared place, and a player who
    /// sees no fire button is told once per game session why there is none: another mod already adds the fire stations.
    /// </summary>
    internal static class ServicesMenu
    {
        private const string Path = "SubRight/Services";

        private static Transform menu;
        private static bool wasOpen;
        private static bool reasonShown;

        /// <summary>Each frame: cheap, one comparison while the menu stays closed.</summary>
        internal static void Tick()
        {
            if (!StationContent.Ready) return;
            if (menu == null)
            {
                Tutorial tutorial = Tutorial._;
                if (tutorial == null) return;
                menu = tutorial.transform.Find(Path);
                if (menu == null) return;
            }
            bool open = menu.gameObject.activeInHierarchy;
            if (open && !wasOpen) Opened();
            wasOpen = open;
        }

        private static void Opened()
        {
            ModLog.Try("Services menu places", StationContent.CheckMenuPlaces);
            bool otherSource = StationContent.Official && !StationContent.GameStations;
            if (!ServiceMenu.ReasonDue(otherSource, StationContent.HasOwnButton, reasonShown)) return;
            reasonShown = true;
            NoticeWindow.OpenOtherButton();
        }
    }
}
