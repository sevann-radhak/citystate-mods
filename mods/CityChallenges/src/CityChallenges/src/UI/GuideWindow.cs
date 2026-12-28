using System;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityChallenges.UI
{
    /// <summary>
    /// One window for the welcome guide and for "What's new": a picture, one text, the number of the card and a button
    /// (Next, and Close on the last card). Without a picture file the text starts at the top, without an error.
    /// The version counts as seen when the player closes the window, not when it opens. It closes by itself when the
    /// player opens another screen of the game.
    /// </summary>
    internal static class GuideWindow
    {
        private const float PictureWidth = 1120f;
        private const float PictureHeight = 630f;
        private const float PictureGap = 24f;
        private const float TextHeight = 220f;
        private const float ButtonGap = 16f;
        private const float ButtonWidth = 320f;
        private const float ButtonHeight = 72f;
        private const float FrameWidth = 96f;  // the kit's window frame, both sides
        private const float FrameHeight = 168f; // the kit's window frame, title and bottom

        private static RectTransform window;
        private static TextMeshProUGUI text;
        private static TextMeshProUGUI counter;
        private static TextMeshProUGUI next;
        private static UnityEngine.UI.Image picture;
        private static string[] textKeys;
        private static string[] pictures;
        private static float textTop;
        private static int card;
        private static Action onSeen;
        private static GameScreen start;

        /// <summary>True while the window is on screen.</summary>
        internal static bool IsOpen
        {
            get { return window != null; }
        }

        /// <summary>
        /// Opens the window with one card for each text key and each picture file (in the same order).
        /// <paramref name="seen"/> runs once, when the player closes the window; not when the scene unloads.
        /// </summary>
        internal static void Open(string title, string[] keys, string[] files, Action seen)
        {
            if (IsOpen || keys == null || keys.Length == 0) return;
            textKeys = keys;
            pictures = files;
            card = 0;
            onSeen = seen;

            // The window always keeps the room of the picture. A card without its picture file starts its text at the top.
            textTop = PictureHeight + PictureGap;
            float buttonTop = textTop + TextHeight + ButtonGap;

            SGModUIResources kit = SGModUIResources._;
            window = kit.CreateWindow(title, PictureWidth + FrameWidth, buttonTop + ButtonHeight + FrameHeight, out RectTransform content, OnClosed);
            // The picture is made from the first card that has a file. Show() sets each card's picture after this.
            picture = kit.CreateImage(content, FirstPicture(files), 0f, 0f, PictureWidth, PictureHeight);
            text = kit.CreateLabel(content, "", 0f, textTop, PictureWidth, TextHeight, 44f, TextAlignmentOptions.TopLeft, true);
            Fit.MainText(text);
            counter = kit.CreateLabel(content, "", 0f, buttonTop, 200f, ButtonHeight, 32f);
            Fit.SmallText(counter);
            Button button = kit.CreateButton(content, "", PictureWidth - ButtonWidth, buttonTop, ButtonWidth, ButtonHeight,
                () => ModLog.Try("Guide", Next));
            next = button.GetComponentInChildren<TextMeshProUGUI>(true);
            Fit.Label(button);

            // The game screen is read after the window exists, so the window itself is part of the start.
            start = GameScreen.Now();
            Show();
        }

        /// <summary>Closes the window when it is open. True only when this call closed it (for Escape).</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            Close();
            return true;
        }

        /// <summary>Each frame: closes the window when the player opened another screen of the game.</summary>
        internal static void Watch()
        {
            if (!IsOpen) return;
            if (!GameScreen.Now().Equals(start)) Close();
        }

        /// <summary>The scene unloads: close the window. It does not count as seen, so it comes back next time.</summary>
        internal static void Forget()
        {
            onSeen = null;
            if (IsOpen) Close();
        }

        /// <summary>The first picture of the cards that has a file. Null when no card has one.</summary>
        private static Sprite FirstPicture(string[] files)
        {
            if (files == null) return null;
            foreach (string file in files)
            {
                Sprite sprite = Pictures.Guide(file);
                if (sprite != null) return sprite;
            }
            return null;
        }

        private static void Show()
        {
            DestroyPicture();
            Sprite sprite = Pictures.Guide(GuideCards.PictureOf(pictures, card));
            if (picture != null)
            {
                picture.sprite = sprite;
                // Set on every card: a picture that was missing on the card before must not leave the box faded or blank.
                picture.color = Color.white;
                picture.enabled = sprite != null;
            }
            // A card without its picture file starts at the top. The kit places labels with positive values; a direct move is not.
            text.rectTransform.anchoredPosition = new Vector2(0f, sprite != null ? -textTop : 0f);
            text.text = ModTexts.Get(textKeys[card]);
            counter.text = (card + 1) + "/" + textKeys.Length;
            next.text = ModTexts.Get(card >= textKeys.Length - 1 ? TextKeys.GuideClose : TextKeys.GuideNext);
        }

        private static void Next()
        {
            if (!IsOpen) return;
            card++;
            if (card < textKeys.Length) Show();
            else Close();
        }

        private static void Close()
        {
            SGModUIResources.CloseWindow(window.gameObject, OnClosed);
        }

        private static void DestroyPicture()
        {
            if (picture == null || picture.sprite == null) return;
            if (picture.sprite.texture != null) UnityEngine.Object.Destroy(picture.sprite.texture);
            UnityEngine.Object.Destroy(picture.sprite);
            picture.sprite = null;
        }

        /// <summary>Called when the window closes, by the close button, by Next, by Escape or by Watch.</summary>
        private static void OnClosed()
        {
            DestroyPicture();
            if (picture != null) UnityEngine.Object.Destroy(picture.gameObject);
            picture = null;
            window = null;
            text = null;
            counter = null;
            next = null;
            Action seen = onSeen;
            onSeen = null;
            if (seen != null) ModLog.Try("Guide seen", seen);
        }
    }
}
