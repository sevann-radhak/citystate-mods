using System;
using System.IO;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FireDepartment.UI
{
    /// <summary>
    /// The welcome guide: three cards with a picture, 30 s at most (GuideRules). It opens by itself in the first city, and later from
    /// the options. It closes when the player does something else in the game, and can then come back.
    /// </summary>
    internal sealed class GuideWindow
    {
        private const int Cards = 3;

        private const float PictureWidth = 1120f;
        private const float PictureHeight = 630f;
        private const float TextTop = PictureHeight + 24f;
        private const float TextHeight = 220f;
        private const float ButtonTop = TextTop + TextHeight + 16f;
        private const float ButtonWidth = 320f;
        private const float ButtonHeight = 72f;
        private const float FrameWidth = 96f; // of a window of the game, both sides
        private const float FrameHeight = 168f;

        private static GuideWindow current;
        private static int firstCard, returns; // of a guide that gave way

        private readonly RectTransform window;
        private readonly GameScreen openedWith = GameScreen.Now();
        private readonly Sprite[] pictures = new Sprite[Cards];
        private readonly Image picture;
        private readonly TextMeshProUGUI text, counter, next;
        private int card = firstCard;
        private bool gaveWay;

        private GuideWindow(SGCodeMod mod)
        {
            for (int i = 0; i < Cards; i++) pictures[i] = SGModAPI.LoadSprite(Path.Combine(mod.Folder, "Images", "guide" + (i + 1) + ".jpg"));
            SGModUIResources kit = SGModUIResources._;
            window = kit.CreateWindow(mod.Name, PictureWidth + FrameWidth, ButtonTop + ButtonHeight + FrameHeight, out RectTransform content,
                () => ModLog.Try("Guide", OnClosed));
            Texts.FitTitle(window);
            picture = kit.CreateImage(content, pictures[0], 0f, 0f, PictureWidth, PictureHeight);
            text = kit.CreateLabel(content, "", 0f, TextTop, PictureWidth, TextHeight, 44f, TextAlignmentOptions.TopLeft, true);
            Texts.Fit(text);
            counter = kit.CreateLabel(content, "", 0f, ButtonTop, 200f, ButtonHeight, 32f);
            Texts.Fit(counter, soft: true);
            Button button = kit.CreateButton(content, "", PictureWidth - ButtonWidth, ButtonTop, ButtonWidth, ButtonHeight, () => ModLog.Try("Guide", Next));
            next = button.GetComponentInChildren<TextMeshProUGUI>(true);
            Texts.Fit(button);
            Show();
        }

        /// <summary>True when the player did not finish the guide, and nothing of the game and no window of a mod is open.</summary>
        internal static bool CanOpen => !Settings.Current.guideSeen && MainInterface.loadingTime < 0f && DataUI._.cityApproved
            && GameScreen.Now().Equals(GameScreen.City) && !AnyModWindow();

        internal static void Open(SGCodeMod mod)
        {
            if (!IsOpen) current = new GuideWindow(mod);
        }

        /// <summary>Each frame.</summary>
        internal static void Tick()
        {
            if (IsOpen && !GameScreen.Now().Equals(current.openedWith)) GiveWay();
        }

        /// <summary>The player does something else in the game.</summary>
        internal static void GiveWay()
        {
            if (!IsOpen) return;
            current.gaveWay = true;
            current.Close();
        }

        private static bool IsOpen => current != null && current.window != null; // null window: its city is closed

        private static bool AnyModWindow()
        {
            foreach (Transform child in SGModUIResources._.parent)
            {
                if (child.gameObject.activeInHierarchy && child.name.StartsWith("Window ", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void Show()
        {
            picture.sprite = pictures[card];
            text.text = Texts.Get("fd_guide_" + (card + 1));
            counter.text = card + 1 + "/" + Cards;
            next.text = Texts.Get(card == Cards - 1 ? "fd_guide_close" : "fd_guide_next");
        }

        private void Next()
        {
            card++;
            if (card < Cards) Show();
            else Close();
        }

        private void Close() => SGModUIResources.CloseWindow(window.gameObject, OnClosed);

        private void OnClosed()
        {
            current = null;
            bool comesBack = gaveWay && !Settings.Current.guideSeen && GuideRules.ComesBack(card, Cards, returns);
            firstCard = comesBack ? card : 0;
            if (comesBack)
            {
                returns++;
            }
            else
            {
                Settings.Current.guideSeen = true;
                Settings.Save();
            }
            foreach (Sprite shown in pictures)
            {
                if (shown == null) continue; // the file is missing
                Object.Destroy(shown.texture);
                Object.Destroy(shown);
            }
        }
    }
}
