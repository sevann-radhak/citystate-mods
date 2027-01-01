using System;
using System.IO;
using System.Runtime.CompilerServices;
using SaveGuard.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SaveGuard.UI
{
    public sealed class GuideWindow
    {
        // Canvas units (3840 x 2160). A card with a picture has the size of the cards of my other mods: a screen photo must be readable at 1080p.
        private const float PictureWidth = 1120f, PictureHeight = 630f, PictureGap = 20f;
        private const float FrameWidth = 96f, FrameHeight = 168f, TextWidth = 904f;
        private const float TextTop = 76f, ButtonHeight = 72f;

        private readonly string[] heads;
        private readonly string[] bodies;

        private readonly RectTransform root;
        private readonly Action<bool> onClose;
        private readonly TextMeshProUGUI heading;
        private readonly TextMeshProUGUI text;
        private readonly TextMeshProUGUI counter;
        private readonly Button next;
        private readonly Image picture;
        private readonly Sprite[] pictures;
        private readonly float top;
        private int page;
        private bool closed;

        // news: the "What's new" window of this version, else the welcome guide.
        public GuideWindow(bool news, string seenVersion, string modFolder, Action<string> logError, Action<bool> onClose)
        {
            heads = news ? GuideRules.NewsHeads(seenVersion) : GuideRules.GuideHeads;
            bodies = news ? GuideRules.NewsBodies(seenVersion) : GuideRules.GuideBodies;
            pictures = new Sprite[bodies.Length];
            for (int i = 0; news && i < bodies.Length; i++)
            {
                string file = GuideRules.NewsPicture(bodies[i]);
                if (file == null) continue;
                string path = Path.Combine(modFolder, "Images", file);
                if (!File.Exists(path)) continue;
                pictures[i] = SGModAPI.LoadSprite(path);
                if (pictures[i] != null) top = PictureHeight + PictureGap;
            }
            float width = top > 0f ? PictureWidth : TextWidth;
            float textHeight = top > 0f ? 150f : 250f, textSize = top > 0f ? 40f : 34f;
            float buttonTop = top + TextTop + textHeight + (top > 0f ? 16f : 26f);
            float height = top > 0f ? buttonTop + ButtonHeight + FrameHeight : 600f;
            this.onClose = onClose;
            SGModUIResources kit = SGModUIResources._;
            root = kit.CreateWindow(news ? Texts.Get("sg_new_title", GuideRules.CurrentVersion) : Texts.Get("sg_title"), width + FrameWidth, height, out RectTransform content, () => Finish(true));
            Fit.Readable(root);
            if (top > 0f) picture = kit.CreateImage(content, pictures[0], 0f, 0f, PictureWidth, PictureHeight);
            heading = kit.CreateLabel(content, "", 0, top, width, 60, 40f, TextAlignmentOptions.MidlineLeft, true);
            text = kit.CreateLabel(content, "", 0, top + TextTop, width, textHeight, textSize, TextAlignmentOptions.TopLeft, true);
            counter = kit.CreateLabel(content, "", 0, buttonTop, 200, ButtonHeight, 28f);
            next = Fit.Label(kit.CreateButton(content, "", width - 300, buttonTop, 300, ButtonHeight, () => Guard.Run(NextStep, logError)));
            Fit.MainText(heading);
            Fit.MainText(text);
            Fit.SmallText(counter);
            Show();
        }

        // The player finished or closed it (true), or the game closed it (false). The action runs once.
        private void Finish(bool finished)
        {
            if (closed) return;
            closed = true;
            onClose(finished);
        }

        // The game closed the window: it comes back later, see the runner.
        public void CloseByGame()
        {
            if (closed) return;
            SGModUIResources.CloseWindow(root.gameObject, () => Finish(false));
        }

        private void Show()
        {
            if (picture != null)
            {
                picture.sprite = pictures[page];
                picture.enabled = pictures[page] != null;
                // A card without a picture starts at the top of the window.
                float start = pictures[page] != null ? top : 0f;
                heading.rectTransform.anchoredPosition = new Vector2(0f, -start);
                text.rectTransform.anchoredPosition = new Vector2(0f, -(start + TextTop));
            }
            heading.text = SGModUIResources.Gold + Texts.Get(heads[page]) + "</color>";
            text.text = Texts.Get(bodies[page]);
            counter.text = (page + 1) + "/" + bodies.Length;
            next.GetComponentInChildren<TextMeshProUGUI>(true).text =
                Texts.Get(page == bodies.Length - 1 ? "sg_close" : "sg_next");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void NextStep()
        {
            if (page == bodies.Length - 1)
            {
                SGModUIResources.CloseWindow(root.gameObject, () => Finish(true));
                return;
            }
            page++;
            Show();
        }
    }
}
