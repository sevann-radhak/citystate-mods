using System;
using System.Runtime.CompilerServices;
using SaveGuard.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SaveGuard.UI
{
    public sealed class GuideWindow
    {
        private const int Cards = 3;

        private readonly RectTransform root;
        private readonly Action<bool> onClose;
        private readonly TextMeshProUGUI heading;
        private readonly TextMeshProUGUI text;
        private readonly TextMeshProUGUI counter;
        private readonly Button next;
        private int page;
        private bool closed;

        public GuideWindow(Action<string> logError, Action<bool> onClose)
        {
            this.onClose = onClose;
            SGModUIResources kit = SGModUIResources._;
            root = kit.CreateWindow(Texts.Get("sg_title"), 1000, 600, out RectTransform content, () => Finish(true));
            Fit.Readable(root);
            heading = kit.CreateLabel(content, "", 0, 0, 904, 60, 40f, TextAlignmentOptions.MidlineLeft, true);
            text = kit.CreateLabel(content, "", 0, 76, 904, 250, 34f, TextAlignmentOptions.TopLeft, true);
            counter = kit.CreateLabel(content, "", 0, 352, 200, 72, 28f);
            next = Fit.Label(kit.CreateButton(content, "", 604, 352, 300, 72, () => Guard.Run(NextStep, logError)));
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
            heading.text = SGModUIResources.Gold + Texts.Get("sg_head_" + (page + 1)) + "</color>";
            text.text = Texts.Get("sg_guide_" + (page + 1));
            counter.text = (page + 1) + "/" + Cards;
            next.GetComponentInChildren<TextMeshProUGUI>(true).text =
                Texts.Get(page == Cards - 1 ? "sg_close" : "sg_next");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void NextStep()
        {
            if (page == Cards - 1)
            {
                SGModUIResources.CloseWindow(root.gameObject, () => Finish(true));
                return;
            }
            page++;
            Show();
        }
    }
}
