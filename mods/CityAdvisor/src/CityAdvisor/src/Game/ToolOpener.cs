using System;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// 2.3.0 §8.1: presses the game's own "Edit Lane Connections" button, as a click of the player. It opens a tool and changes nothing
    /// in the city. Kept apart so that it can be removed on its own.
    /// </summary>
    public static class ToolOpener
    {
        private static Button LaneButton()
        {
            GameObject menu = ToolManager._?.transportParent;
            if (menu == null)
            {
                return null;
            }
            foreach (ToolTipTrigger tip in menu.GetComponentsInChildren<ToolTipTrigger>(true))
            {
                if (tip.locKey == "laneeditor" && tip.TryGetComponent(out Button button))
                {
                    return button;
                }
            }
            return null;
        }

        public static bool CanOpenLaneEditor()
        {
            try
            {
                return ToolManager._ != null && ToolManager._.openMainTool == null && LaneButton() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void OpenLaneEditor()
        {
            if (!CanOpenLaneEditor())
            {
                return;
            }
            ToolManager._.SwitchTool("Road");   // The menu first: the same order as the player
            LaneButton()?.onClick.Invoke();
        }
    }
}
