using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CityAdvisor.src.Game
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

        /// <summary>
        /// A right click on the map (not on a panel) clears the selection. It uses the game's own secondary click
        /// (SGInput.GetSecondaryClick: on release, not after a drag of more than 8 px, with the key the player chose), so a
        /// right drag to move the camera keeps the selection. If that call fails, the plain mouse button is used (never both).
        /// Escape goes through SGModAPI.EscapeHandlers (see CityAdvisorMod.ConsumeEscape), so the game does not also open its menu.
        /// </summary>
        public static bool ClearRequested()
        {
            bool overUi;
            try
            {
                overUi = Raycaster.overUI;
            }
            catch (Exception)
            {
                overUi = UnityEngine.EventSystems.EventSystem.current != null
                    && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            }

            try
            {
                return SGInput._.GetSecondaryClick() && !overUi;
            }
            catch (Exception)
            {
                try
                {
                    return Input.GetMouseButtonDown(1) && !overUi;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// True when the only thing open is one of the game's build tools (road, service, zone...): no menu, window, loading
        /// screen, confirmation, tool of another mod, or hidden interface. The plan pin stays on the map in this state.
        /// </summary>
        public static bool ToolOnly()
        {
            try
            {
                ToolManager tools = ToolManager._;
                if (tools == null || tools.openMainTool == null || tools.overlayOpen || tools.optionsOpen)
                {
                    return false;
                }

                return !(ConsoleOpen() || ModsWindowOpen() || BudgetOpen() || StatsOpen() || EscMenuOpen() == "true"
                    || DataMenuOpen() == "true" || LoadingScreenOpen() || ConfirmationOpen())
                    && SGModAPI.ActiveTool == null && !GameUiHidden();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// The game's Escape menu (tabs Graphics, Audio, Controls). PlayerSettings.settingsPanelOpened is set by
        /// OpenSettings and CloseSettings. The panel itself only slides (SlidePanelX), so its size does not tell.
        /// "true" / "false" / "n/a".
        /// </summary>
        public static string EscMenuOpen()
        {
            try
            {
                PlayerSettings settings = PlayerSettings._;
                return settings == null ? "n/a" : settings.settingsPanelOpened ? "true" : "false";
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        private static System.Reflection.FieldInfo dataOpenField;
        private static bool dataOpenLooked;

        /// <summary>
        /// The game's save and load window (DataUI, also opened by Escape). Reads the private bool dataPanelOpened.
        /// "true" / "false" / "n/a".
        /// </summary>
        public static string DataMenuOpen()
        {
            try
            {
                DataUI ui = DataUI._;
                if (ui == null)
                {
                    return "n/a";
                }
                if (!dataOpenLooked)
                {
                    dataOpenLooked = true;
                    dataOpenField = ui.GetType().GetField("dataPanelOpened",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                }
                if (dataOpenField == null)
                {
                    return "n/a";
                }
                return (bool)dataOpenField.GetValue(ui) ? "true" : "false";
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        /// <summary>True while the player hid the game's UI (key U: MainInterface.uiCanvas disabled). The mod hides too.</summary>
        public static bool GameUiHidden()
        {
            try
            {
                MainInterface ui = MainInterface._;
                return ui != null && ui.uiCanvas != null && !ui.uiCanvas.enabled;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The raw state of the game's tool flags, for the log. Helps to find menus the mod does not see.</summary>
        public static string Describe()
        {
            try
            {
                ToolManager tools = ToolManager._;
                if (tools == null)
                {
                    return "tools=null";
                }

                return "main=" + (tools.openMainTool != null) + " bottomLeft=" + tools.bottomLeftOpen
                    + " escMenu=" + EscMenuOpen() + " dataMenu=" + DataMenuOpen()
                    + " overlay=" + tools.overlayOpen + " activeTool=" + (SGModAPI.ActiveTool != null)
                    + " console=" + ConsoleOpen() + " modsWindow=" + ModsWindowOpen() + " budget=" + BudgetOpen() + " stats=" + StatsOpen()
                    + " loading=" + LoadingScreenOpen() + " confirm=" + ConfirmationOpen();
            }
            catch (Exception e)
            {
                return "error " + e.GetType().Name;
            }
        }

        /// <summary>
        /// True while a game tool or menu is open. The budget and stats panels are checked with the game's own
        /// test (MainInterface.IsCenterPanelOpen on the panel): the component objects read active while closed.
        /// </summary>
        public static bool IsBusy()
        {
            try
            {
                ToolManager tools = ToolManager._;
                // bottomLeftOpen is not a menu: it reads True all the time (the bottom-left bar), so it is not used.
                // 1.5.0: optionsOpen is the game's options column (button at the bottom right: settings, save, load, exit).
                if (tools != null && (tools.openMainTool != null || tools.overlayOpen || tools.optionsOpen))
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // Ignored: this source is unknown after a game update.
            }

            if (ConsoleOpen() || ModsWindowOpen() || BudgetOpen() || StatsOpen() || EscMenuOpen() == "true" || DataMenuOpen() == "true"
                || LoadingScreenOpen() || ConfirmationOpen())
            {
                return true;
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

        /// <summary>
        /// The game's loading screen (MainInterface.loadingParent): shown while a city loads, while "new city" or
        /// "reload" saves behind it, and while the city closes. The mod's layers must not draw over it.
        /// </summary>
        public static bool LoadingScreenOpen()
        {
            try
            {
                MainInterface ui = MainInterface._;
                if (ui != null && ui.loadingParent != null && ui.loadingParent.activeSelf)
                {
                    return true;
                }

                // The game draws its loading background while this counter runs (a new city, a load, the city closing).
                return MainInterface.loadingTime >= 0f;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 1.8.1: the rectangles, in screen pixels, of every open window on the mod's UI parent: City Advisor's, the game's and other
        /// mods'. A hidden window does not count. A failure gives no rectangles. Never throws.
        /// </summary>
        public static List<Rect> OpenWindowRects()
        {
            var rects = new List<Rect>();
            try
            {
                Transform parent = SGModUIResources._?.parent;
                if (parent == null)
                {
                    return rects;
                }
                Canvas canvas = parent.GetComponentInParent<Canvas>();
                Canvas root = canvas != null ? canvas.rootCanvas : null;
                Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
                var corners = new Vector3[4];
                for (int i = 0; i < parent.childCount; i++)
                {
                    if (!(parent.GetChild(i) is RectTransform child) || !child.gameObject.activeInHierarchy
                        || !child.name.StartsWith("Window ", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    child.GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                    rects.Add(Rect.MinMaxRect(low.x, low.y, high.x, high.y));
                }
            }
            catch (Exception)
            {
                rects.Clear();
            }
            return rects;
        }

        /// <summary>
        /// 1.7.0 A5: an active window of the game or of another mod is open on the mod's UI parent. The mod's own windows
        /// (<paramref name="own"/>) are compared by object and never count. The game's list of windows is private, so the
        /// parent's children named "Window " are used. Never throws.
        /// </summary>
        public static bool OtherWindowOpen(IReadOnlyCollection<Transform> own)
        {
            try
            {
                Transform parent = SGModUIResources._?.parent;
                if (parent == null)
                {
                    return false;
                }
                for (int i = 0; i < parent.childCount; i++)
                {
                    Transform child = parent.GetChild(i);
                    if (!child.gameObject.activeInHierarchy || !child.name.StartsWith("Window ", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (own != null && own.Any(o => o != null && o == child))
                    {
                        continue;
                    }
                    return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The game's confirmation dialog (ToolManager.confirmationPanel), for example "start a new city".</summary>
        public static bool ConfirmationOpen()
        {
            try
            {
                ToolManager tools = ToolManager._;
                return tools != null && tools.confirmationPanel != null && tools.confirmationPanel.activeInHierarchy;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The game's Mods window (manage, create, Workshop; SGModUI.IsOpen): the mod's layers hide while it is open.</summary>
        public static bool ModsWindowOpen()
        {
            try
            {
                return SGModUI.IsOpen;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The game's mod console (F7, SGModConsole.IsOpen): the mod's layers hide while it is open (SPEC v8.5).</summary>
        public static bool ConsoleOpen()
        {
            try
            {
                return SGModConsole.IsOpen;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool BudgetOpen()
        {
            try
            {
                MainInterface ui = MainInterface._;
                return ui != null && ui.budgetPanel != null && MainInterface.IsCenterPanelOpen(ui.budgetPanel);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool StatsOpen()
        {
            try
            {
                MainInterface ui = MainInterface._;
                return ui != null && ui.statsPanel != null && MainInterface.IsCenterPanelOpen(ui.statsPanel);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
