using System;
using FireDepartment.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FireDepartment.UI
{
    /// <summary>The button of the fire safety map: the last one in the maps menu of the game, below its own maps.</summary>
    internal static class MapButton
    {
        /// <summary>Overlays selects the button of the open map by this name.</summary>
        internal const string Id = "Fire safety";

        /// <summary>When a game update changes the menu, the button goes to the place that the game gives to mods.</summary>
        internal static void Add(string tooltip, UnityAction onClick)
        {
            try
            {
                AddToMenu(tooltip, onClick);
            }
            catch (Exception ex)
            {
                ModLog.Error("Button in the maps menu", ex);
                SGModAPI.AddToolButton(Sprites.Map, tooltip, onClick);
            }
        }

        // A copy of the lowest button, one step below it. The menu has no layout.
        private static void AddToMenu(string tooltip, UnityAction onClick)
        {
            ButtonSpriteGroup menu = Overlays._.overlaySpriteGroup;
            Transform last = null, above = null;
            foreach (ButtonSpriteGroup.GroupButton map in menu.buttons)
            {
                Transform place = map.button.transform;
                if (last == null || place.localPosition.y < last.localPosition.y)
                {
                    above = last;
                    last = place;
                }
                else if (above == null || place.localPosition.y < above.localPosition.y)
                {
                    above = place;
                }
            }

            Transform copy = Object.Instantiate(last, last.parent);
            try
            {
                copy.name = Id;
                copy.localPosition = last.localPosition + (last.localPosition - above.localPosition);
                foreach (SelectorFrame frame in copy.GetComponentsInChildren<SelectorFrame>(true)) Object.Destroy(frame.gameObject);

                var button = copy.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent(); // the copy has the click of the other map
                button.onClick.AddListener(onClick);
                copy.GetComponent<Image>().sprite = Sprites.Map;
                SGModUIResources.SetTooltip(button, tooltip);

                var entry = new ButtonSpriteGroup.GroupButton { buttonID = Id, button = button, activeSprite = Sprites.MapOpen, inactiveSprite = Sprites.Map };
                var buttons = new ButtonSpriteGroup.GroupButton[menu.buttons.Length + 1];
                menu.buttons.CopyTo(buttons, 0);
                buttons[menu.buttons.Length] = entry;
                menu.buttons = buttons;
            }
            catch
            {
                Object.Destroy(copy.gameObject);
                throw;
            }
        }
    }
}
