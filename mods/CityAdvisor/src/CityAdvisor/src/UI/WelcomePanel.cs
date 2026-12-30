using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Game;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The welcome tour: a small centred window with five steps (Next, Back, Skip). It is built like the options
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

        private const float PictureWidth = 564f;     // The picture zone of a step (2.0.0 mock-up: 564 x 340)
        private const float PictureHeight = 340f;
        private const float PictureTop = 24f;
        private const float PictureGauge = 164f;     // The sample gauges in the picture zone
        private const float PictureGaugeGap = 24f;
        private const float IconSize = 220f;         // The mod's icon, on the first step
        private const float IconDiscSize = 300f;
        private const float TitleHeight = 112f;      // Two lines of the bold title (44)
        private const float BodyHeight = 264f;       // Six lines of the body (the longest steps need five)
        private const float NewsBodyHeight = 190f;   // The news are shorter: four lines with the largest text
        private const float DotSize = 14f;
        private const float DotPill = 40f;           // The current step is a copper pill, the others are dots
        private const float DotGap = 10f;
        private const float ButtonHeight = 60f;
        private const float CounterHeight = 32f;
        private const float CounterWidth = 240f;
        // One row of buttons with a gap between each: Skip (or the card button) + Back + Next fill the inner width exactly
        // (220 + 12 + 180 + 12 + 288 = 712), so Back never runs under Next.
        private const float SkipWidth = 220f;
        private const float BackWidth = 180f;
        private const float NextWidth = InnerWidth - SkipWidth - BackWidth - (2f * Gap);

        private static readonly string[] TitleKeys =
        {
            TextKeys.WelcomeStep1Title, TextKeys.WelcomeStep2Title, TextKeys.WelcomeStep3Title, TextKeys.WelcomeStep4Title,
            TextKeys.WelcomeStep5Title,
        };

        private static readonly string[] BodyKeys =
        {
            TextKeys.WelcomeStep1Body, TextKeys.WelcomeStep2Body, TextKeys.WelcomeStep3Body, TextKeys.WelcomeStep4Body,
            TextKeys.WelcomeStep5Body,
        };

        /// <summary>One sample gauge of the picture zone: a building (or service), its use from 0 to 1, and its name when it has one.</summary>
        private readonly struct Sample
        {
            public Sample(Category category, ServiceKind kind, float share, string nameKey)
            {
                Category = category;
                Kind = kind;
                Share = share;
                NameKey = nameKey;
            }

            public Category Category { get; }
            public ServiceKind Kind { get; }
            public float Share { get; }
            public string NameKey { get; }
        }

        /// <summary>The sample sets: three gauges each. A step (or a card) shows one set, in turn. Sample values only, not city data.</summary>
        private static readonly Sample[][] SampleSets =
        {
            new[]
            {
                new Sample(Category.Education, ServiceKind.Elementary, 0.72f, TextKeys.KindElementary),
                new Sample(Category.Education, ServiceKind.HighSchool, 0.98f, TextKeys.KindHighSchool),
                new Sample(Category.Education, ServiceKind.University, 0.43f, TextKeys.KindUniversity),
            },
            new[]
            {
                new Sample(Category.Health, ServiceKind.None, 0.77f, null),
                new Sample(Category.Security, ServiceKind.Police, 0.83f, null),
                new Sample(Category.Security, ServiceKind.Fire, 0.43f, null),
            },
            new[]
            {
                new Sample(Category.Water, ServiceKind.None, 0.60f, null),
                new Sample(Category.Energy, ServiceKind.None, 0.50f, null),
                new Sample(Category.Waste, ServiceKind.Recycling, 0.90f, null),
            },
            new[]
            {
                new Sample(Category.Transport, ServiceKind.None, 0.80f, null),
                new Sample(Category.Transport, ServiceKind.None, 0.50f, null),
                new Sample(Category.Nature, ServiceKind.None, 0.30f, null),
            },
        };

        private readonly Dictionary<string, Sprite> sampleIcons = new();

        /// <summary>2.5.1: the pictures of the news cards, by full path. Loaded once; null when the file is missing.</summary>
        private readonly Dictionary<string, Sprite> cardPictures = new();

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

        /// <summary>1.7.0 A5/A7: the window's transform, or null when it is closed.</summary>
        public RectTransform WindowRect => window != null ? window.transform as RectTransform : null;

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
            float titleTop = PictureTop + PictureHeight + 20f;
            float bodyTop = titleTop + TitleHeight + 8f;
            float bodyHeight = isNews ? NewsBodyHeight : BodyHeight;
            float dotsTop = bodyTop + bodyHeight + 12f;
            float buttonsTop = dotsTop + DotSize + 24f;
            float contentHeight = buttonsTop + ButtonHeight + 24f;

            GameObject shown = null;
            RectTransform w = kit.CreateWindow(isNews ? newsTitle : text(TextKeys.WelcomeTitle), Width, contentHeight + TitleAndFooter, out RectTransform content,
                () => Dismissed(shown));
            shown = w.gameObject;
            window = shown;
            ServicePanel.StyleTitle(w);
            w.anchorMin = new Vector2(0.5f, 0.5f);
            w.anchorMax = new Vector2(0.5f, 0.5f);
            w.pivot = new Vector2(0.5f, 0.5f);
            w.anchoredPosition = Vector2.zero;

            // The picture zone: the mod's icon on the first step, then three sample gauges with their icons.
            float zoneLeft = Margin + ((InnerWidth - PictureWidth) / 2f);
            _ = ServicePanel.RoundedBox(content, zoneLeft, PictureTop, PictureWidth, PictureHeight, Palette.ListBackground, ServicePanel.CornerRadius);
            if (showIcon)
            {
                // A white disc behind the mod's icon: its dark blue does not read on the dark theme.
                _ = ServicePanel.Box(content, zoneLeft + ((PictureWidth - IconDiscSize) / 2f), PictureTop + ((PictureHeight - IconDiscSize) / 2f),
                    IconDiscSize, IconDiscSize, Color.white, null, UiSprites.GaugeDisc);
                _ = ServicePanel.Box(content, zoneLeft + ((PictureWidth - IconSize) / 2f), PictureTop + ((PictureHeight - IconSize) / 2f),
                    IconSize, IconSize, Color.white, null, icon);
            }
            else if (isNews || !isFirst)
            {
                // 2.5.1: a card with a picture shows it whole; without the file it keeps its sample gauges.
                Sprite picture = isNews ? CardPicture(card.Picture) : null;
                if (picture != null)
                {
                    DrawPicture(content, zoneLeft, picture);
                }
                else
                {
                    DrawSamples(content, zoneLeft, step, card);
                }
            }

            ServicePanel.Text(content, "<b>" + text(titleKey) + "</b>", Margin, titleTop, (int)InnerWidth, (int)TitleHeight, 44,
                TMPro.TextAlignmentOptions.BottomLeft, wrap: true);
            ServicePanel.Text(content, text(bodyKey), Margin, bodyTop, (int)InnerWidth, (int)bodyHeight, 30,
                TMPro.TextAlignmentOptions.TopLeft, wrap: true);

            // Progress, at the left: the current step is a copper pill, the others are dots.
            float dotX = Margin;
            for (int i = 0; i < count; i++)
            {
                if (i == step)
                {
                    Image pill = ServicePanel.RoundedBox(content, dotX, dotsTop, DotPill, DotSize, Color.white, DotSize / 2f);
                    Ui.Shade(pill, Palette.AccentTop, Palette.AccentBottom);
                    dotX += DotPill + DotGap;
                }
                else
                {
                    _ = ServicePanel.RoundedBox(content, dotX, dotsTop, DotSize, DotSize, Palette.Track, DotSize / 2f);
                    dotX += DotSize + DotGap;
                }
            }

            // Buttons: Skip (the tour) or the card button (the news) and Back on the left, Next (or Start playing, Close) on the right.
            float x = Margin;
            if (!isNews && !isLast)
            {
                _ = ServicePanel.SecondaryButton(content, text(TextKeys.WelcomeSkip), x, buttonsTop, SkipWidth, ButtonHeight, 30, Finish);
                x += SkipWidth + Gap;
            }
            else if (isNews && card.ButtonKeyFor(Palette.IsDark) != null)
            {
                WhatsNewAction action = card.Action;
                _ = ServicePanel.PrimaryButton(content, text(card.ButtonKeyFor(Palette.IsDark)), x, buttonsTop, SkipWidth, ButtonHeight, 30, () =>
                {
                    if (onAction != null && onAction(action))
                    {
                        Finish();
                    }
                });
                x += SkipWidth + Gap;
            }

            if (!isFirst)
            {
                _ = ServicePanel.SecondaryButton(content, text(TextKeys.WelcomeBack), x, buttonsTop, BackWidth, ButtonHeight, 30, GoBack);
            }

            string nextKey = isLast ? (isNews ? TextKeys.WhatsNewClose : TextKeys.WelcomeDone) : TextKeys.WelcomeNext;
            _ = ServicePanel.PrimaryButton(content, text(nextKey), Margin + InnerWidth - NextWidth, buttonsTop, NextWidth, ButtonHeight, 30, GoNext);

            // Step counter, on the line of the dots, at the right.
            TMPro.TextMeshProUGUI counter = ServicePanel.Text(content, string.Format(text(TextKeys.WelcomeStep), step + 1, count),
                Margin + InnerWidth - CounterWidth, dotsTop + ((DotSize - CounterHeight) / 2f), (int)CounterWidth, (int)CounterHeight, 26,
                TMPro.TextAlignmentOptions.MidlineRight);
            counter.color = Palette.TextInk(Palette.InkMuted);
        }

        /// <summary>Three gauges of a sample set with their icons, centred in the picture zone. Step 0 (no news) has none.</summary>
        private void DrawSamples(RectTransform content, float zoneLeft, int step, WhatsNewCard card)
        {
            // A card shows the set of its subject (bus, school, fire); a card with no subject, and the tour, turn by step.
            int set = SetOf(card?.Theme ?? WhatsNewTheme.None, news != null ? step : step - 1);
            Sample[] samples = SampleSets[set];
            float rowWidth = (samples.Length * PictureGauge) + ((samples.Length - 1) * PictureGaugeGap);
            float x = zoneLeft + ((PictureWidth - rowWidth) / 2f);
            // Centred in the zone, with the names under the gauges when the set has them.
            const float nameHeight = 48f;
            bool named = samples.Any(s => s.NameKey != null);
            float top = PictureTop + ((PictureHeight - PictureGauge - (named ? nameHeight : 0f)) / 2f);
            for (int i = 0; i < samples.Length; i++)
            {
                Sample sample = samples[i];
                Color state = ServicePanel.UsageInk(sample.Share, sample.Category);
                _ = Ui.Gauge(content, x, top, PictureGauge, sample.Share, state, SampleIcon(sample.Category, sample.Kind),
                    Palette.IconOnDisc(sample.Category, sample.Kind));
                if (sample.NameKey != null)
                {
                    TMPro.TextMeshProUGUI name = ServicePanel.Text(content, "<b>" + text(sample.NameKey) + "</b>", x - 10f, top + PictureGauge + 8f,
                        (int)PictureGauge + 20, 40, 28, TMPro.TextAlignmentOptions.Center);
                    name.color = Palette.Ink;
                }
                x += PictureGauge + PictureGaugeGap;
            }
        }

        /// <summary>2.5.1: the whole picture, not cropped nor stretched, centred in the picture zone with 8 units of margin on each side.</summary>
        private static void DrawPicture(RectTransform content, float zoneLeft, Sprite sprite)
        {
            const float margin = 8f;
            float scale = Math.Min((PictureWidth - (2f * margin)) / sprite.rect.width, (PictureHeight - (2f * margin)) / sprite.rect.height);
            float w = sprite.rect.width * scale;
            float h = sprite.rect.height * scale;
            _ = ServicePanel.Box(content, zoneLeft + ((PictureWidth - w) / 2f), PictureTop + ((PictureHeight - h) / 2f), w, h, Color.white, null, sprite);
        }

        /// <summary>2.5.1: a picture of a news card, from the Images folder next to the Icons folder. Null for no name, a missing file or any failure.</summary>
        private Sprite CardPicture(string file)
        {
            if (string.IsNullOrEmpty(file))
            {
                return null;
            }
            try
            {
                string folder = GameServices.IconsFolder;
                if (string.IsNullOrEmpty(folder))
                {
                    return null;
                }
                string parent = Path.GetDirectoryName(folder.TrimEnd('\\', '/'));
                if (string.IsNullOrEmpty(parent))
                {
                    return null;
                }
                string path = Path.Combine(parent, "Images", file);
                if (!cardPictures.TryGetValue(path, out Sprite sprite))
                {
                    sprite = File.Exists(path) ? GameServices.LoadSmoothSprite(path) : null;   // Mipmaps: see GameServices
                    cardPictures[path] = sprite;
                }
                return sprite;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The index in <see cref="SampleSets"/> of a theme; None turns by step.</summary>
        private static int SetOf(WhatsNewTheme theme, int step)
        {
            switch (theme)
            {
                case WhatsNewTheme.Education: return 0;
                case WhatsNewTheme.Safety: return 1;
                case WhatsNewTheme.Transport: return 3;
                default: return step % SampleSets.Length;
            }
        }

        /// <summary>The solid icon of a sample, from the mod's Icons folder, with mipmaps. Loaded once; null when the file is missing.</summary>
        private Sprite SampleIcon(Category category, ServiceKind kind)
        {
            string folder = GameServices.IconsFolder;
            if (string.IsNullOrEmpty(folder))
            {
                return null;
            }

            string file = Path.Combine(folder, IconNames.For(category, kind));
            if (!sampleIcons.TryGetValue(file, out Sprite sprite))
            {
                sprite = File.Exists(file) ? GameServices.LoadSmoothSprite(file) : null;   // Mipmaps: see GameServices
                sampleIcons[file] = sprite;
            }
            return sprite;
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
    }
}
