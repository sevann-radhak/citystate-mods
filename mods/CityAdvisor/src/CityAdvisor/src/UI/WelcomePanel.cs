using System;
using System.Collections.Generic;
using System.IO;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The welcome tour: a small centred window with eight steps (Next, Back, Skip). It is built like the options
    /// window: the whole window is rebuilt on each step, and its height follows the content.
    /// The same window shows "What's new" (<see cref="OpenNews"/>): one card per step, with its own button (Show, Try) and
    /// no Skip. Finish, Skip and the close cross (X) call onFinished; Close() does not (the window is then shown again later).
    /// </summary>
    public sealed class WelcomePanel
    {
        private const float Width = 760f;
        private const float Margin = -24f;     // The window content starts 48 px in: -24 puts the text 24 px from the edge
        private const float InnerWidth = 712f;
        private const float Gap = 12f;
        private const float TitleAndFooter = 168f;   // Kit window: title bar above the content, margin below

        private const float IconSize = 128f;
        private const float TitleHeight = 96f;       // Two lines of the bold title
        private const float BodyHeight = 264f;       // Six lines of the body (the longest steps need five)
        private const float DotSize = 14f;
        private const float DotGap = 10f;
        private const float ButtonHeight = 60f;
        private const float CounterHeight = 32f;
        // One row of buttons with a gap between each: Skip (or the card button) + Back + Next fill the inner width exactly
        // (220 + 12 + 180 + 12 + 288 = 712), so Back never runs under Next.
        private const float SkipWidth = 220f;
        private const float BackWidth = 180f;
        private const float NextWidth = InnerWidth - SkipWidth - BackWidth - (2f * Gap);

        private static readonly string[] TitleKeys =
        {
            TextKeys.WelcomeStep1Title, TextKeys.WelcomeStep2Title, TextKeys.WelcomeStep3Title, TextKeys.WelcomeStep4Title,
            TextKeys.WelcomeStep5Title, TextKeys.WelcomeStep6Title, TextKeys.WelcomeStep7Title, TextKeys.WelcomeStep8Title,
        };

        private static readonly string[] BodyKeys =
        {
            TextKeys.WelcomeStep1Body, TextKeys.WelcomeStep2Body, TextKeys.WelcomeStep3Body, TextKeys.WelcomeStep4Body,
            TextKeys.WelcomeStep5Body, TextKeys.WelcomeStep6Body, TextKeys.WelcomeStep7Body, TextKeys.WelcomeStep8Body,
        };

        private readonly WelcomeTour tour = new();
        private IReadOnlyList<WhatsNewCard> news;          // Not null: the window shows these cards, not the tour
        private string newsTitle;
        private Func<WhatsNewAction, bool> onAction;
        private int newsIndex;
        private GameObject window;
        private Func<string, string> text;
        private Action onFinished;
        private Sprite icon;
        private bool iconLoaded;

        public bool IsOpen => window != null;

        /// <summary>The step (or card) shown now.</summary>
        public int Step => news != null ? newsIndex : tour.Step;

        /// <summary>True when the window shows "What's new" and not the tour.</summary>
        public bool IsNews => news != null;

        /// <summary>Opens the tour at a step. Does nothing when it is open already or the game's UI is not ready.</summary>
        /// <param name="text">Gets the text of a key, in the mod's language.</param>
        /// <param name="onFinished">Runs when the tour is finished: Start playing, Skip, or the close cross.</param>
        /// <param name="step">The first step to show (0 = the welcome).</param>
        /// <param name="iconPath">The mod's icon, shown on the first step. No picture when the file is missing.</param>
        public void Open(Func<string, string> text, Action onFinished, int step, string iconPath)
        {
            if (window != null || SGModUIResources._ == null)
            {
                return;
            }

            this.text = text;
            this.onFinished = onFinished;
            news = null;
            if (!iconLoaded)
            {
                iconLoaded = true;   // Loaded once; a missing file leaves no picture
                icon = !string.IsNullOrEmpty(iconPath) && File.Exists(iconPath) ? SGModAPI.LoadSprite(iconPath) : null;
            }

            tour.GoTo(step);
            Build();
        }

        /// <summary>Opens "What's new" at a card. Does nothing when a window is open already or the game's UI is not ready.</summary>
        /// <param name="title">The window title, e.g. "What's new in 1.2.1".</param>
        /// <param name="onFinished">Runs on the last card's Close and on the close cross (X).</param>
        /// <param name="onAction">Runs when the button of a card is pressed; returns true when the window must close (the news count as seen).</param>
        public void OpenNews(Func<string, string> text, string title, IReadOnlyList<WhatsNewCard> cards, Action onFinished,
            Func<WhatsNewAction, bool> onAction, int card)
        {
            if (window != null || SGModUIResources._ == null || cards == null || cards.Count == 0)
            {
                return;
            }

            this.text = text;
            this.onFinished = onFinished;
            this.onAction = onAction;
            news = cards;
            newsTitle = title;
            newsIndex = Math.Max(0, Math.Min(cards.Count - 1, card));
            Build();
        }

        /// <summary>Closes the window without finishing the tour: it is not marked as done.</summary>
        public void Close()
        {
            if (window == null)
            {
                return;
            }

            GameObject closing = window;
            window = null;
            SGModUIResources.CloseWindow(closing);
        }

        /// <summary>Builds the window for the current step. The height follows the content.</summary>
        private void Build()
        {
            if (window != null)
            {
                GameObject old = window;
                window = null;
                SGModUIResources.CloseWindow(old);
            }

            SGModUIResources kit = SGModUIResources._;
            bool isNews = news != null;
            int step = isNews ? newsIndex : tour.Step;
            int count = isNews ? news.Count : WelcomeTour.StepCount;
            bool isFirst = step == 0;
            bool isLast = step == count - 1;
            WhatsNewCard card = isNews ? news[step] : null;
            string titleKey = isNews ? card.TitleKey : TitleKeys[step];
            string bodyKey = isNews ? card.BodyKey : BodyKeys[step];
            bool showIcon = !isNews && isFirst && icon != null;

            // Vertical layout, computed from the content so nothing overlaps or leaves the window.
            float pictureTop = 24f;
            float titleTop = showIcon ? pictureTop + IconSize + 12f : 24f;
            float bodyTop = titleTop + TitleHeight + 8f;
            float dotsTop = bodyTop + BodyHeight + 12f;
            float buttonsTop = dotsTop + DotSize + 24f;
            float counterTop = buttonsTop + ButtonHeight + 10f;
            float contentHeight = counterTop + CounterHeight + 24f;

            GameObject shown = null;
            RectTransform w = kit.CreateWindow(isNews ? newsTitle : text(TextKeys.WelcomeTitle), Width, contentHeight + TitleAndFooter, out RectTransform content,
                () => Dismissed(shown));
            shown = w.gameObject;
            window = shown;
            ServicePanel.StyleTitle(w);
            _ = ServicePanel.Box(content, -48f, -12f, Width, contentHeight + 24f, Palette.Sheet);
            w.anchorMin = new Vector2(0.5f, 0.5f);
            w.anchorMax = new Vector2(0.5f, 0.5f);
            w.pivot = new Vector2(0.5f, 0.5f);
            w.anchoredPosition = Vector2.zero;

            if (showIcon)
            {
                _ = ServicePanel.Box(content, Margin + ((InnerWidth - IconSize) / 2f), pictureTop, IconSize, IconSize, Color.white, null, icon);
            }

            ServicePanel.Text(content, "<b>" + text(titleKey) + "</b>", Margin, titleTop, (int)InnerWidth, (int)TitleHeight, 36,
                TMPro.TextAlignmentOptions.Center, wrap: true);
            ServicePanel.Text(content, text(bodyKey), Margin, bodyTop, (int)InnerWidth, (int)BodyHeight, 28,
                TMPro.TextAlignmentOptions.TopLeft, wrap: true);

            // One dot per step, centred: the current step is dark.
            float dotsWidth = (count * DotSize) + ((count - 1) * DotGap);
            float dotLeft = Margin + ((InnerWidth - dotsWidth) / 2f);
            for (int i = 0; i < count; i++)
            {
                _ = ServicePanel.Box(content, dotLeft + (i * (DotSize + DotGap)), dotsTop, DotSize, DotSize,
                    i == step ? Palette.ActiveButton : Palette.Track);
            }

            // Buttons: Skip (the tour) or the card button (the news) and Back on the left, Next (or Start playing, Close) on the right.
            float x = Margin;
            if (!isNews && !isLast)
            {
                Image skip = ServicePanel.Box(content, x, buttonsTop, SkipWidth, ButtonHeight, Palette.ButtonBackground, Finish);
                Button(skip, text(TextKeys.WelcomeSkip));
                x += SkipWidth + Gap;
            }
            else if (isNews && card.ButtonKeyFor(Palette.IsDark) != null)
            {
                WhatsNewAction action = card.Action;
                Image act = ServicePanel.Box(content, x, buttonsTop, SkipWidth, ButtonHeight, Palette.ButtonBackground, () =>
                {
                    if (onAction != null && onAction(action))
                    {
                        Finish();
                    }
                });
                Button(act, text(card.ButtonKeyFor(Palette.IsDark)));
                x += SkipWidth + Gap;
            }

            if (!isFirst)
            {
                Image back = ServicePanel.Box(content, x, buttonsTop, BackWidth, ButtonHeight, Palette.ButtonBackground, GoBack);
                Button(back, text(TextKeys.WelcomeBack));
            }

            string nextKey = isLast ? (isNews ? TextKeys.WhatsNewClose : TextKeys.WelcomeDone) : TextKeys.WelcomeNext;
            Image next = ServicePanel.Box(content, Margin + InnerWidth - NextWidth, buttonsTop, NextWidth, ButtonHeight, Palette.ActiveButton, GoNext);
            Button(next, text(nextKey), Palette.InkOnActive);

            // Step counter, under the buttons, at the left.
            TMPro.TextMeshProUGUI counter = ServicePanel.Text(content, string.Format(text(TextKeys.WelcomeStep), step + 1, count),
                Margin, counterTop, 200, (int)CounterHeight, 24, TMPro.TextAlignmentOptions.Right);
            counter.color = Palette.InkMuted;
        }

        private void GoNext()
        {
            if (news != null)
            {
                if (newsIndex >= news.Count - 1)
                {
                    Finish();
                    return;
                }

                newsIndex++;
                Build();
                return;
            }

            if (tour.IsLast)
            {
                Finish();
                return;
            }

            _ = tour.Next();
            Build();
        }

        private void GoBack()
        {
            if (news != null)
            {
                if (newsIndex > 0)
                {
                    newsIndex--;
                    Build();
                }
                return;
            }

            if (tour.Back())
            {
                Build();
            }
        }

        /// <summary>Start playing or Skip: the window closes and the tour is finished.</summary>
        private void Finish()
        {
            if (window == null)
            {
                return;
            }

            GameObject closing = window;
            window = null;
            SGModUIResources.CloseWindow(closing);
            onFinished?.Invoke();
        }

        /// <summary>The close cross (X). A window closed by the mod is not the player's choice: window is null then.</summary>
        private void Dismissed(GameObject shown)
        {
            if (shown == null || shown != window)
            {
                return;
            }

            window = null;
            onFinished?.Invoke();
        }

        /// <summary>A centred label on a button, shrunk and cut with an ellipsis so it never leaves the button.</summary>
        private static void Button(Image bg, string label, Color? color = null)
        {
            TMPro.TextMeshProUGUI t = ServicePanel.Text((RectTransform)bg.transform, "<b>" + label + "</b>",
                8, 0, (int)bg.rectTransform.sizeDelta.x - 16, (int)bg.rectTransform.sizeDelta.y, 30, TMPro.TextAlignmentOptions.Center);
            t.color = color ?? Palette.Ink;
        }
    }
}
