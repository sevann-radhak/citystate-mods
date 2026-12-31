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
    /// The welcome guide (four cards with a picture, 30 s at most) and the "What's new" card of the current version (15 s at most).
    /// Both are this window with other cards. A card opens by itself when it is due, and later from the options (the guide only).
    /// It closes when the player does something else in the game, and can then come back.
    /// </summary>
    internal sealed class GuideWindow
    {
        /// <summary>Which cards the window shows.</summary>
        internal enum Kind { Guide = 0, WhatsNew = 1 }

        private static readonly string[] GuideTexts = { "fd_guide_1", "fd_guide_2", "fd_guide_3", "fd_guide_4" };
        private static readonly string[] GuidePictures = { "guide1.jpg", "guide2.jpg", "guide4.jpg", "guide3.jpg" };

        private const float PictureWidth = 1120f;
        private const float PictureHeight = 630f;
        private const float PictureGap = 24f;
        private const float TextHeight = 220f;
        private const float ButtonGap = 16f;
        private const float ButtonWidth = 320f;
        private const float ButtonHeight = 72f;
        private const float FrameWidth = 96f; // of a window of the game, both sides
        private const float FrameHeight = 168f;

        private static GuideWindow current;

        // Of a window that gave way, by kind: the card to start with, and how often it came back.
        private static readonly int[] FirstCard = new int[2];
        private static readonly int[] Returns = new int[2];

        private readonly Kind kind;
        private readonly string[] texts;
        private readonly RectTransform window;
        private readonly GameScreen openedWith = GameScreen.Now();
        private readonly Sprite[] pictures;
        private readonly Image picture;
        private readonly TextMeshProUGUI text, counter, next;
        private int card;
        private bool gaveWay;

        private GuideWindow(SGCodeMod mod, Kind kind)
        {
            this.kind = kind;
            // The "What's new" text depends on the seen version, which is saved only when the card is read.
            texts = kind == Kind.Guide ? GuideTexts : GuideRules.NewsTexts(Settings.Current.seenVersion, City.LandmarkOffers, City.AdvisorPresent);
            card = FirstCard[(int)kind];
            pictures = new Sprite[texts.Length];
            // A card without a picture, or with a file that is missing, keeps a null sprite, and its text starts at the top.
            for (int i = 0; i < texts.Length; i++)
            {
                string file = kind == Kind.Guide ? GuidePictures[i] : GuideRules.NewsPicture(texts[i]);
                if (file == null) continue;
                string path = Path.Combine(mod.Folder, "Images", file);
                pictures[i] = File.Exists(path) ? SGModAPI.LoadSprite(path) : null; // a file is missing: no picture
            }

            // Without a picture, the text starts at the top of the window.
            float pictureHeight = pictures[0] != null ? PictureHeight : 0f;
            float textTop = pictureHeight > 0f ? pictureHeight + PictureGap : 0f;
            float buttonTop = textTop + TextHeight + ButtonGap;

            SGModUIResources kit = SGModUIResources._;
            string title = kind == Kind.Guide ? mod.Name : Texts.Get("fd_new_title", GuideRules.CurrentVersion);
            window = kit.CreateWindow(title, PictureWidth + FrameWidth, buttonTop + ButtonHeight + FrameHeight, out RectTransform content,
                () => ModLog.Try("Guide", OnClosed));
            Texts.FitTitle(window);
            picture = pictureHeight > 0f ? kit.CreateImage(content, pictures[0], 0f, 0f, PictureWidth, PictureHeight) : null;
            text = kit.CreateLabel(content, "", 0f, textTop, PictureWidth, TextHeight, 44f, TextAlignmentOptions.TopLeft, true);
            Texts.Fit(text);
            counter = kit.CreateLabel(content, "", 0f, buttonTop, 200f, ButtonHeight, 32f);
            Texts.Fit(counter, soft: true);
            Button button = kit.CreateButton(content, "", PictureWidth - ButtonWidth, buttonTop, ButtonWidth, ButtonHeight, () => ModLog.Try("Guide", Next));
            next = button.GetComponentInChildren<TextMeshProUGUI>(true);
            Texts.Fit(button);
            Show();
        }

        /// <summary>The card that is due now, if any: the welcome guide first, then the "What's new" card of a new version.</summary>
        internal static Kind? Due
        {
            get
            {
                Settings settings = Settings.Current;
                if (!settings.guideSeen) return Kind.Guide;
                return GuideRules.IsOlder(settings.seenVersion, GuideRules.NewsVersion()) ? Kind.WhatsNew : (Kind?)null;
            }
        }

        /// <summary>True when a due card may open now: the city is on screen, and no window of the game or of a mod is open.</summary>
        internal static bool CanOpen => MainInterface.loadingTime < 0f && DataUI._.cityApproved
            && GameScreen.Now().Equals(GameScreen.City) && !AnyModWindow();

        /// <summary>A guide or "What's new" card was opened in this session of the game.</summary>
        internal static bool ShownThisSession { get; private set; }

        internal static void Open(SGCodeMod mod, Kind kind)
        {
            if (IsOpen) return;
            current = new GuideWindow(mod, kind);
            ShownThisSession = true;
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
            if (picture != null)
            {
                picture.sprite = pictures[card];
                picture.enabled = pictures[card] != null; // a file is missing
            }
            text.text = Texts.Get(texts[card]);
            counter.text = card + 1 + "/" + texts.Length;
            next.text = Texts.Get(card == texts.Length - 1 ? "fd_guide_close" : "fd_guide_next");
        }

        private void Next()
        {
            card++;
            if (card < texts.Length) Show();
            else Close();
        }

        private void Close() => SGModUIResources.CloseWindow(window.gameObject, OnClosed);

        private void OnClosed()
        {
            current = null;
            int index = (int)kind;
            bool comesBack = gaveWay && GuideRules.ComesBack(card, texts.Length, Returns[index]);
            FirstCard[index] = comesBack ? card : 0;
            if (comesBack)
            {
                Returns[index]++;
            }
            else
            {
                // The welcome guide and the "What's new" card both count the version as seen: a new player never sees the card.
                if (kind == Kind.Guide) Settings.Current.guideSeen = true;
                Settings.Current.seenVersion = GuideRules.CurrentVersion;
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
