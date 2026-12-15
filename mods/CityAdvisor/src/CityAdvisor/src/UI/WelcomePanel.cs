using System;
using System.IO;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The welcome tour: a small centred window with five steps (Next, Back, Skip). It is built like the options
    /// window: the whole window is rebuilt on each step, and its height follows the content.
    /// Finish, Skip and the close cross (X) call onFinished; Close() does not (the tour is then shown again later).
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
        private const float BodyHeight = 176f;       // Four lines of the body
        private const float DotSize = 14f;
        private const float DotGap = 10f;
        private const float ButtonHeight = 60f;
        private const float CounterHeight = 32f;
        private const float SkipWidth = 260f;
        private const float BackWidth = 180f;
        private const float NextWidth = 280f;

        private static readonly string[] TitleKeys =
        {
            TextKeys.WelcomeStep1Title, TextKeys.WelcomeStep2Title, TextKeys.WelcomeStep3Title,
            TextKeys.WelcomeStep4Title, TextKeys.WelcomeStep5Title,
        };

        private static readonly string[] BodyKeys =
        {
            TextKeys.WelcomeStep1Body, TextKeys.WelcomeStep2Body, TextKeys.WelcomeStep3Body,
            TextKeys.WelcomeStep4Body, TextKeys.WelcomeStep5Body,
        };

        private readonly WelcomeTour tour = new();
        private GameObject window;
        private Func<string, string> text;
        private Action onFinished;
        private Sprite icon;
        private bool iconLoaded;

        public bool IsOpen => window != null;

        /// <summary>The step shown now (0 .. 4).</summary>
        public int Step => tour.Step;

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
            if (!iconLoaded)
            {
                iconLoaded = true;   // Loaded once; a missing file leaves no picture
                icon = !string.IsNullOrEmpty(iconPath) && File.Exists(iconPath) ? SGModAPI.LoadSprite(iconPath) : null;
            }

            tour.GoTo(step);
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
            int step = tour.Step;
            bool showIcon = tour.IsFirst && icon != null;

            // Vertical layout, computed from the content so nothing overlaps or leaves the window.
            float pictureTop = 24f;
            float titleTop = showIcon ? pictureTop + IconSize + 12f : 24f;
            float bodyTop = titleTop + TitleHeight + 8f;
            float dotsTop = bodyTop + BodyHeight + 12f;
            float buttonsTop = dotsTop + DotSize + 24f;
            float counterTop = buttonsTop + ButtonHeight + 10f;
            float contentHeight = counterTop + CounterHeight + 24f;

            GameObject shown = null;
            RectTransform w = kit.CreateWindow(text(TextKeys.WelcomeTitle), Width, contentHeight + TitleAndFooter, out RectTransform content,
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

            ServicePanel.Text(content, "<b>" + text(TitleKeys[step]) + "</b>", Margin, titleTop, (int)InnerWidth, (int)TitleHeight, 36,
                TMPro.TextAlignmentOptions.Center, wrap: true);
            ServicePanel.Text(content, text(BodyKeys[step]), Margin, bodyTop, (int)InnerWidth, (int)BodyHeight, 28,
                TMPro.TextAlignmentOptions.TopLeft, wrap: true);

            // Five dots, centred: the current step is dark.
            float dotsWidth = (WelcomeTour.StepCount * DotSize) + ((WelcomeTour.StepCount - 1) * DotGap);
            float dotLeft = Margin + ((InnerWidth - dotsWidth) / 2f);
            for (int i = 0; i < WelcomeTour.StepCount; i++)
            {
                _ = ServicePanel.Box(content, dotLeft + (i * (DotSize + DotGap)), dotsTop, DotSize, DotSize,
                    i == step ? Palette.ActiveButton : Palette.Track);
            }

            // Buttons: Skip and Back on the left, Next (or Start playing) on the right.
            float x = Margin;
            if (!tour.IsLast)
            {
                Image skip = ServicePanel.Box(content, x, buttonsTop, SkipWidth, ButtonHeight, Palette.ButtonBackground, Finish);
                Button(skip, text(TextKeys.WelcomeSkip));
                x += SkipWidth + Gap;
            }

            if (!tour.IsFirst)
            {
                Image back = ServicePanel.Box(content, x, buttonsTop, BackWidth, ButtonHeight, Palette.ButtonBackground, GoBack);
                Button(back, text(TextKeys.WelcomeBack));
            }

            string nextKey = tour.IsLast ? TextKeys.WelcomeDone : TextKeys.WelcomeNext;
            Image next = ServicePanel.Box(content, Margin + InnerWidth - NextWidth, buttonsTop, NextWidth, ButtonHeight, Palette.ActiveButton, GoNext);
            Button(next, text(nextKey), Palette.InkOnActive);

            // Step counter, under the buttons, at the left.
            TMPro.TextMeshProUGUI counter = ServicePanel.Text(content, string.Format(text(TextKeys.WelcomeStep), step + 1, WelcomeTour.StepCount),
                Margin, counterTop, 200, (int)CounterHeight, 24, TMPro.TextAlignmentOptions.Right);
            counter.color = Palette.InkMuted;
        }

        private void GoNext()
        {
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
