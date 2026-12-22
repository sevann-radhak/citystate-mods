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
        private readonly Action onClose;
        private readonly TextMeshProUGUI text;
        private readonly TextMeshProUGUI counter;
        private readonly Button next;
        private int page;

        public GuideWindow(Action<string> logError, Action onClose)
        {
            this.onClose = onClose;
            SGModUIResources kit = SGModUIResources._;
            root = kit.CreateWindow(Texts.Get("sg_title"), 900, 520, out RectTransform content, onClose);
            text = kit.CreateLabel(content, "", 0, 0, 804, 240, 34f, TextAlignmentOptions.TopLeft, true);
            counter = kit.CreateLabel(content, "", 0, 280, 200, 72, 26f);
            next = Fit.Text(kit.CreateButton(content, "", 504, 280, 300, 72, () => Guard.Run(NextStep, logError)));
            Fit.MainText(text);
            Show();
        }

        private void Show()
        {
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
                SGModUIResources.CloseWindow(root.gameObject, onClose);
                return;
            }
            page++;
            Show();
        }
    }
}
