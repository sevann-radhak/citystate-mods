using System;
using FireDepartment.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FireDepartment.UI
{
    /// <summary>
    /// The button of the fire safety map: the first one in the maps menu of the game, above its own maps.
    /// Below them, the panel at the bottom left hides it when it is open.
    /// </summary>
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

        // A copy of the lowest button, which has no dial at its side, one step above the highest one. The menu has no layout.
        private static void AddToMenu(string tooltip, UnityAction onClick)
        {
            ButtonSpriteGroup menu = Overlays._.overlaySpriteGroup;
            Transform first = null, below = null, last = null;
            foreach (ButtonSpriteGroup.GroupButton map in menu.buttons)
            {
                Transform place = map.button.transform;
                if (last == null || place.localPosition.y < last.localPosition.y) last = place;
                if (first == null || place.localPosition.y > first.localPosition.y)
                {
                    below = first;
                    first = place;
                }
                else if (below == null || place.localPosition.y > below.localPosition.y)
                {
                    below = place;
                }
            }

            Vector3 step = first.localPosition - below.localPosition;
            Transform copy = Object.Instantiate(last, last.parent);
            try
            {
                copy.name = Id;
                copy.localPosition = first.localPosition + step;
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
                ModLog.Try("Background of the maps menu", () => MakeRoom((RectTransform)first.parent, step.y));
            }
            catch
            {
                Object.Destroy(copy.gameObject);
                throw;
            }
        }

        // The background of the menu grows at the top. The buttons stay in their places.
        private static void MakeRoom(RectTransform menu, float height)
        {
            var places = new Vector3[menu.childCount];
            for (int i = 0; i < places.Length; i++) places[i] = menu.GetChild(i).localPosition;
            Vector3 origin = menu.localPosition;
            float bottom = menu.rect.yMin;
            menu.sizeDelta += Vector2.up * height;
            Vector3 shift = Vector3.up * (bottom - menu.rect.yMin); // zero when the menu hangs from its bottom
            menu.localPosition = origin + shift;
            for (int i = 0; i < places.Length; i++) menu.GetChild(i).localPosition = places[i] - shift;
        }
    }
}
