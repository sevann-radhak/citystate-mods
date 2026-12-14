using System;
using UnityEngine;

namespace ServiceFinder.src.Game
{
    /// <summary>
    /// True while the player has another game tool or menu open (road tool, budget, stats, overlays).
    /// The building inspector does not count: the "Go" button opens it on purpose.
    /// Each source is checked on its own: a missing or changed game field only drops that source.
    /// </summary>
    public static class GameBusy
    {
        /// <summary>True while the game's own building info panel (Census) is open.</summary>
        public static bool InspectorOpen()
        {
            try
            {
                return Census._ != null && Census._.gameObject.activeInHierarchy;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Escape or a right click on the map (not on a panel) clears the selection.</summary>
        public static bool ClearRequested()
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    return true;
                }

                bool overUi = UnityEngine.EventSystems.EventSystem.current != null
                    && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                return Input.GetMouseButtonDown(1) && !overUi;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsBusy()
        {
            try
            {
                ToolManager tools = ToolManager._;
                if (tools != null && (tools.openMainTool != null || tools.bottomLeftOpen || tools.overlayOpen))
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // Ignored: this source is unknown after a game update.
            }

            try
            {
                if (BudgetUI._ != null && BudgetUI._.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                if (StatsUI._ != null && StatsUI._.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                return SGModAPI.ActiveTool != null;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
