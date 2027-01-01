using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Yearly;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// 2.5.0: the yearly paper of the city: a centred window with two pages (the front page and the year in numbers) and arrows to the
    /// other years. It draws the editions of <see cref="YearArchive"/>; it never reads the game.
    /// </summary>
    public sealed class NewspaperPanel
    {
        /// <summary>What the window needs from the mod.</summary>
        public sealed class Source
        {
            public Func<IReadOnlyList<YearEdition>> Editions;
            public Func<YearEdition, Paper> Write;

            /// <summary>The name of the year of an edition, as the game writes it.</summary>
            public Func<YearEdition, string> YearName;
            public Func<string, string> Text;
            public System.Globalization.CultureInfo Culture;

            /// <summary>The player sees an edition: it is marked as read.</summary>
            public Action<YearEdition> OnShown;

            /// <summary>Opens the first problem of today. Null: no problem, no button.</summary>
            public Func<Action> FirstProblem;

            /// <summary>The window of the panel while it is on screen, or null: the paper goes beside it.</summary>
            public Func<RectTransform> Panel;
        }

        private const float Width = 1400f;
        private const float ListWidth = 1336f;
        private const float Margin = 8f;
        private const float Inner = 1268f;          // Room for the scroll bar at the right
        private const float TitleAndFooter = 168f;  // Kit window: title bar above the content, margin below
        private const float ButtonsHeight = 84f;
        private const float ButtonHeight = 60f;
        private const float Gap = 24f;
        private const float ChartHeight = 260f;
        private const float ChartWidth = 584f;
        private const float RowHeight = 56f;
        private const float MonthWidth = 190f;

        private GameObject window;
        private Source source;
        private int index;            // The edition shown
        private bool numbers;         // The second page
        private TMPro.TextMeshProUGUI measurer;

        public bool IsOpen => window != null;
        public RectTransform WindowRect => window != null ? window.transform as RectTransform : null;

        /// <summary>Opens the newest edition at its front page. Does nothing when it is open already or the game's UI is not ready.</summary>
        public void Open(Source source)
        {
            if (window != null || SGModUIResources._ == null)
            {
                return;
            }
            this.source = source;
            index = Math.Max(0, source.Editions().Count - 1);
            numbers = false;
            Build();
        }

        /// <summary>The language, the theme or the text size changed: the same page again.</summary>
        public void Rebuild()
        {
            if (window != null)
            {
                Build();
            }
        }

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

        /// <summary>The paper in the middle of the screen, or beside the panel when the two would be one over the other.</summary>
        public void Place()
        {
            if (window == null)
            {
                return;
            }
            float screen = GameCanvas.Width;
            float? left = null, right = null;
            RectTransform panel = source.Panel?.Invoke();
            Transform canvas = GameCanvas.Scaler != null ? GameCanvas.Scaler.transform : null;
            if (panel != null && canvas != null)
            {
                Vector3[] corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                left = canvas.InverseTransformPoint(corners[0]).x + (screen / 2f);
                right = canvas.InverseTransformPoint(corners[2]).x + (screen / 2f);
            }
            ((RectTransform)window.transform).anchoredPosition = new Vector2(PaperPlace.CentreX(screen, Width, left, right) - (screen / 2f), 0f);
        }

        private string T(string key) => source.Text(key);

        /// <summary>One piece of the page: its height and how it is drawn at its top.</summary>
        private readonly struct Block
        {
            public Block(float height, Action<RectTransform, float> place)
            {
                Height = height;
                Place = place;
            }

            public float Height { get; }
            public Action<RectTransform, float> Place { get; }
        }

        private void Build()
        {
            Close();
            IReadOnlyList<YearEdition> editions = source.Editions();
            index = Math.Max(0, Math.Min(editions.Count - 1, index));
            YearEdition edition = editions.Count > 0 ? editions[index] : null;
            Paper paper = edition != null ? source.Write(edition) : null;

            // The texts are measured first (a hidden label on the game's canvas): the window is made with its final height.
            SGModUIResources kit = SGModUIResources._;
            float most = GameCanvas.Height - PanelLayout.ScreenMargin;
            List<Block> blocks;
            try
            {
                blocks = paper == null ? Empty() : numbers ? Numbers(edition, paper, editions.Count) : Front(edition, paper, editions.Count);
            }
            finally
            {
                if (measurer != null)
                {
                    UnityEngine.Object.Destroy(measurer.gameObject);
                    measurer = null;
                }
            }
            float contentHeight = blocks.Sum(b => b.Height) + 16f;
            float windowHeight = Mathf.Min(most, contentHeight + 16f + ButtonsHeight + TitleAndFooter);
            float areaHeight = windowHeight - TitleAndFooter - ButtonsHeight;

            GameObject shown = null;
            RectTransform w = kit.CreateWindow(T(PaperKeys.Setting), Width, windowHeight, out RectTransform shell, () =>
            {
                if (window == shown)
                {
                    window = null;
                }
            });
            shown = w.gameObject;
            window = shown;
            ServicePanel.StyleTitle(w);
            w.anchorMin = new Vector2(0.5f, 0.5f);
            w.anchorMax = new Vector2(0.5f, 0.5f);
            w.pivot = new Vector2(0.5f, 0.5f);
            Place();

            ScrollRect scroll = kit.CreateScrollList(shell, 0f, 0f, ListWidth, areaHeight, out RectTransform rows);
            Ui.ClearList(scroll);
            RectTransform content = SGModUIResources.AddRow(rows, contentHeight);
            float y = 0f;
            foreach (Block block in blocks)
            {
                block.Place?.Invoke(content, y);
                y += block.Height;
            }

            // The buttons stay at their place when the page scrolls.
            float top = areaHeight + ((ButtonsHeight - ButtonHeight) / 2f);
            Action problem = edition != null && index == editions.Count - 1 ? source.FirstProblem?.Invoke() : null;
            if (problem != null)
            {
                _ = ServicePanel.SecondaryButton(shell, T(PaperKeys.FirstProblem), Margin, top, 520f, ButtonHeight, 30, () =>
                {
                    Close();
                    problem();
                });
            }
            _ = ServicePanel.PrimaryButton(shell, T(TextKeys.WhatsNewClose), Margin + Inner - 300f, top, 300f, ButtonHeight, 30, Close);

            if (edition != null)
            {
                source.OnShown?.Invoke(edition);
            }
        }

        // ---------- The pages ----------

        private List<Block> Empty()
        {
            string text = T(PaperKeys.None);
            float height = Measure(text, Inner, 32);
            return new List<Block> { new(height + 48f, (c, y) => Para(c, text, Margin, y + 24f, Inner, 32, height)) };
        }

        /// <summary>The name of the paper, the year with its arrows, and the two pages.</summary>
        private void Head(List<Block> blocks, YearEdition edition, Paper paper, int count)
        {
            blocks.Add(new Block(148f, (c, y) =>
            {
                TMPro.TextMeshProUGUI name = ServicePanel.Text(c, "<b>" + paper.Name + "</b>", Margin + 140f, y + 8f, (int)(Inner - 280f), 72, 54, TMPro.TextAlignmentOptions.Center);
                name.color = Palette.TextInk(Palette.Accent);
                _ = ServicePanel.Text(c, ServicePanel.Muted(string.Format(T(PaperKeys.Edition), source.YearName(edition))), Margin + 140f, y + 84f, (int)(Inner - 280f), 40, 28,
                    TMPro.TextAlignmentOptions.Center);
                if (index > 0)
                {
                    _ = Ui.RoundButton(c, Margin, y + 40f, 60f, UiSprites.ArrowLeft, () => Go(index - 1), YearAt(index - 1));
                }
                if (index < count - 1)
                {
                    _ = Ui.RoundButton(c, Margin + Inner - 60f, y + 40f, 60f, UiSprites.ArrowRight, () => Go(index + 1), YearAt(index + 1));
                }
                _ = Ui.Divider(c, Margin, y + 134f, Inner);   // The double line of a paper
                _ = Ui.Divider(c, Margin, y + 140f, Inner);
            }));
            blocks.Add(new Block(ButtonHeight + 24f, (c, y) =>
            {
                float tab = (Inner - 12f) / 2f;
                _ = ServicePanel.MakeButton(c, T(PaperKeys.TabFront), Margin, y + 8f, tab, ButtonHeight, 30, () => Page(false), !numbers);
                _ = ServicePanel.MakeButton(c, T(PaperKeys.TabNumbers), Margin + tab + 12f, y + 8f, tab, ButtonHeight, 30, () => Page(true), numbers);
            }));
        }

        private string YearAt(int at) => source.YearName(source.Editions()[at]);

        private void Go(int to)
        {
            index = to;
            Build();
        }

        private void Page(bool second)
        {
            if (numbers != second)
            {
                numbers = second;
                Build();
            }
        }

        private List<Block> Front(YearEdition edition, Paper paper, int count)
        {
            var blocks = new List<Block>();
            Head(blocks, edition, paper, count);

            // The headline and its sentences, with the chart of the residents at their right.
            float textWidth = paper.HasResidents ? Inner - ChartWidth - Gap : Inner;
            string headline = "<b>" + paper.Headline + "</b>";
            float headlineHeight = Measure(headline, textWidth, 48);
            float leadHeight = paper.Lead.Length > 0 ? Measure(paper.Lead, textWidth, 30) : 0f;
            blocks.Add(new Block(Mathf.Max(headlineHeight + 12f + leadHeight, paper.HasResidents ? ChartHeight : 0f) + Gap, (c, y) =>
            {
                Para(c, headline, Margin, y, textWidth, 48, headlineHeight);
                if (leadHeight > 0f)
                {
                    Para(c, paper.Lead, Margin, y + headlineHeight + 12f, textWidth, 30, leadHeight);
                }
                if (paper.HasResidents)
                {
                    LineChart.Draw(c, Margin + Inner - ChartWidth, y, ChartWidth, ChartHeight, ResidentsChart(edition));
                }
            }));

            // What happened, in the order of the months.
            blocks.Add(new Block(Ui.SectionTitleHeight + 12f, (c, y) => _ = Ui.SectionTitle(c, T(PaperKeys.Happened), Margin, y, Inner)));
            if (paper.Events.Count == 0)
            {
                Paragraph(blocks, ServicePanel.Muted(T(PaperKeys.NoEvents)));
            }
            foreach (PaperLine line in paper.Events)
            {
                PaperLine item = line;
                float height = Mathf.Max(40f, Measure(item.Body, Inner - MonthWidth, 30));
                blocks.Add(new Block(height + 10f, (c, y) =>
                {
                    ServicePanel.Text(c, "<b>" + item.Title + "</b>", Margin, y, (int)MonthWidth - 16, 40, 28).color = Palette.TextInk(Palette.Accent);
                    Para(c, item.Body, Margin + MonthWidth, y, Inner - MonthWidth, 30, height);
                }));
            }
            // 2.7.0: the news of other mods, in their own box. Nothing when there are none.
            if (paper.Others.Count > 0)
            {
                blocks.Add(new Block(Ui.SectionTitleHeight + 12f, (c, y) => _ = Ui.SectionTitle(c, T(PaperKeys.Others), Margin, y, Inner)));
                foreach (PaperLine other in paper.Others)
                {
                    PaperLine item = other;
                    float height = Mathf.Max(40f, Measure(item.Body, Inner - MonthWidth, 30));
                    blocks.Add(new Block(height + 10f, (c, y) =>
                    {
                        ServicePanel.Text(c, "<b>" + item.Title + "</b>", Margin, y, (int)MonthWidth - 16, 40, 28).color = Palette.TextInk(Palette.Accent);
                        Para(c, item.Body, Margin + MonthWidth, y, Inner - MonthWidth, 30, height);
                    }));
                }
            }
            blocks.Add(new Block(16f, null));

            // The best and the concerns, side by side.
            float column = (Inner - 40f) / 2f;
            (float left, Action<RectTransform, float> drawLeft) = Column(T(PaperKeys.Best), paper.Good, T(PaperKeys.NoBest), Palette.InkGreen, Margin, column);
            (float right, Action<RectTransform, float> drawRight) = Column(T(PaperKeys.Concern), paper.Bad, T(PaperKeys.NoConcern), Palette.InkRed, Margin + column + 40f, column);
            blocks.Add(new Block(Mathf.Max(left, right), (c, y) =>
            {
                drawLeft(c, y);
                drawRight(c, y);
            }));
            return blocks;
        }

        private (float Height, Action<RectTransform, float> Draw) Column(string title, IReadOnlyList<PaperLine> lines, string none, Color colour, float x, float width)
        {
            const float bar = 6f, pad = 14f;
            float inner = width - bar - (2f * pad);
            var parts = new List<(string Title, float TitleHeight, string Body, float BodyHeight)>();
            foreach (PaperLine line in lines)
            {
                string head = "<b>" + line.Title + "</b>";
                string body = ServicePanel.Muted(line.Body);
                parts.Add((head, Measure(head, inner, 32), body, Measure(body, inner, 28)));
            }
            float noneHeight = parts.Count == 0 ? Measure(none, width, 28) : 0f;
            float total = Ui.SectionTitleHeight + 12f + noneHeight + parts.Sum(p => p.TitleHeight + p.BodyHeight + (2f * pad) + 12f);
            return (total, (c, y) =>
            {
                _ = Ui.SectionTitle(c, title, x, y, width);
                float at = y + Ui.SectionTitleHeight + 12f;
                if (parts.Count == 0)
                {
                    Para(c, ServicePanel.Muted(none), x, at, width, 28, noneHeight);
                }
                foreach ((string head, float headHeight, string body, float bodyHeight) in parts)
                {
                    float height = headHeight + bodyHeight + (2f * pad);
                    _ = ServicePanel.Box(c, x, at, width, height, Palette.RowBackground);
                    _ = ServicePanel.Box(c, x, at, bar, height, colour);
                    Para(c, head, x + bar + pad, at + pad, inner, 32, headHeight);
                    Para(c, body, x + bar + pad, at + pad + headHeight, inner, 28, bodyHeight);
                    at += height + 12f;
                }
            });
        }

        private List<Block> Numbers(YearEdition edition, Paper paper, int count)
        {
            var blocks = new List<Block>();
            Head(blocks, edition, paper, count);
            float name = Inner * 0.40f;
            float value = Inner * 0.20f;
            void Row(string a, string b, string d, string e, Color ink, bool head)
            {
                blocks.Add(new Block(RowHeight, (c, y) =>
                {
                    string Of(string s) => head ? ServicePanel.Muted("<b>" + s + "</b>") : s;
                    const TMPro.TextAlignmentOptions right = TMPro.TextAlignmentOptions.TopRight;
                    _ = ServicePanel.Text(c, Of(a), Margin, y + 10f, (int)name, 40, 30);
                    _ = ServicePanel.Text(c, Of(b), Margin + name, y + 10f, (int)value - 16, 40, 30, right);
                    _ = ServicePanel.Text(c, Of(d), Margin + name + value, y + 10f, (int)value - 16, 40, 30, right);
                    TMPro.TextMeshProUGUI change = ServicePanel.Text(c, "<b>" + e + "</b>", Margin + name + (2f * value), y + 10f, (int)value - 16, 40, 30, right);
                    change.color = ink;
                    _ = Ui.Divider(c, Margin, y + RowHeight - 2f, Inner);
                }));
            }
            Row(string.Empty, T(PaperKeys.YearStart), T(PaperKeys.YearEnd), T(PaperKeys.Change), Palette.InkMuted, true);
            foreach (PaperRow row in paper.Rows)
            {
                Row(row.Name, row.Start, row.End, row.Change, row.Mood > 0 ? Palette.InkGreen : row.Mood < 0 ? Palette.InkRed : Palette.InkMuted, false);
            }
            blocks.Add(new Block(16f, null));
            Paragraph(blocks, ServicePanel.Muted(paper.Note));
            return blocks;
        }

        private ChartData ResidentsChart(YearEdition edition)
        {
            (double Min, double Max) scale = CityCharts.Range(edition.Residents);
            (double Min, double Max) labels = CityCharts.Extremes(edition.Residents) ?? scale;
            Func<double, string> count = v => Math.Round(v).ToString("N0", source.Culture);
            return new ChartData
            {
                Title = T(TextKeys.ChartResidents), Now = count(edition.ResidentsEnd ?? 0.0), Series = new[] { edition.Residents }, Colours = new[] { Palette.Accent },
                Min = scale.Min, Max = scale.Max, LabelMin = labels.Min, LabelMax = labels.Max, Format = count, Wait = T(TextKeys.ChartWait),
                Ago = T(PaperKeys.YearStart), NowLabel = T(PaperKeys.YearEnd),
            };
        }

        // ---------- Texts ----------

        private void Paragraph(List<Block> blocks, string text)
        {
            float height = Measure(text, Inner, 28);
            blocks.Add(new Block(height + 12f, (c, y) => Para(c, text, Margin, y, Inner, 28, height)));
        }

        /// <summary>The height of a wrapped text, with the text size of the player.</summary>
        private float Measure(string s, float width, int size)
        {
            if (measurer == null)
            {
                measurer = ServicePanel.Text(SGModUIResources._.parent, string.Empty, 0f, 0f, (int)width, 10, size, wrap: true);
                measurer.color = Color.clear;
                measurer.raycastTarget = false;
                measurer.enableAutoSizing = false;
            }
            measurer.fontSize = ServicePanel.Scaled(size);
            return Mathf.Ceil(measurer.GetPreferredValues(s, width, 0f).y) + 2f;
        }

        /// <summary>A text in full: it wraps and keeps its size.</summary>
        private static void Para(RectTransform parent, string s, float x, float y, float width, int size, float height)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(parent, s, x, y, (int)width, (int)Mathf.Ceil(height), size, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = ServicePanel.Scaled(size);
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
        }
    }
}
