using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.City;
using UnityEngine;

namespace CityAdvisor.src.UI
{
    /// <summary>What one 12-month chart shows: its title, the value now, the series, the scale and the labels.</summary>
    internal sealed class ChartData
    {
        public string Title { get; init; }

        /// <summary>The value now, written at the right of the title.</summary>
        public string Now { get; init; }

        /// <summary>The series, one per line (or one per bar set). Each has 13 points, null for a month without a sample.</summary>
        public double?[][] Series { get; init; }

        public Color[] Colours { get; init; }

        /// <summary>Bars from 0: green above 0, red below. Otherwise lines.</summary>
        public bool Bars { get; init; }

        public double Min { get; init; }

        public double Max { get; init; }

        /// <summary>The two values written at the left, at their height: real values, not the margin of the scale.</summary>
        public double LabelMin { get; init; }

        public double LabelMax { get; init; }

        public Func<double, string> Format { get; init; }

        public string Wait { get; init; }

        /// <summary>The label under the left end: "12 months ago".</summary>
        public string Ago { get; init; }

        /// <summary>The label under the right end: "now".</summary>
        public string NowLabel { get; init; }
    }

    /// <summary>
    /// 2.1.0: the 12-month charts of the City tab, drawn with the panel's own boxes and texts (no game chart: it draws 0 to 100 only).
    /// One segment is a thin box turned to the two points. A missing month breaks the line; a single point is a disc.
    /// </summary>
    internal static class LineChart
    {
        private const float PointDisc = 8f;
        private const float LastDisc = 12f;
        private const float LineThickness = 3f;
        private const float ScaleMinWidth = 84f;
        private const float ScaleMaxWidth = 190f;

        /// <summary>Draws one chart in a box of w by h at (x, y) of the parent.</summary>
        public static void Draw(RectTransform parent, float x, float y, float w, float h, ChartData d)
        {
            _ = ServicePanel.Box(parent, x, y, w, h, Palette.RowBackground);
            _ = ServicePanel.Text(parent, "<b>" + d.Title + "</b>", x + 16f, y + 8f, (int)(w - 292f), 40, 28);
            _ = ServicePanel.Text(parent, "<b>" + d.Now + "</b>", x + w - 272f, y + 8f, 256, 40, 28, TMPro.TextAlignmentOptions.TopRight);

            int points = d.Series.Length > 0 ? CountPoints(d.Series[0]) : 0;
            if (points < 2)
            {
                _ = ServicePanel.Text(parent, ServicePanel.Muted(d.Wait), x + 16f, y + 80f, (int)(w - 32f), 80, 26);
                return;
            }

            float top = y + 64f;
            float bottom = y + h - 48f;
            float highY = Y(d.LabelMax, top, bottom, d);
            float lowY = Y(d.LabelMin, top, bottom, d);
            // The column of the scale is as wide as its longest number (84 to 190), so the text keeps its size.
            float scaleW = ScaleLabel(parent, d.Format(d.LabelMax), x + 12f, highY);
            if (lowY - highY >= 30f)
            {
                scaleW = Mathf.Max(scaleW, ScaleLabel(parent, d.Format(d.LabelMin), x + 12f, lowY));
            }

            float left = x + 12f + scaleW + 14f;
            float right = x + w - 16f;

            if (d.Bars)
            {
                Bars(parent, left, right, top, bottom, d);
            }
            else
            {
                for (int s = 0; s < d.Series.Length; s++)
                {
                    Lines(parent, left, right, top, bottom, d, d.Series[s], d.Colours[s]);
                }
            }

            _ = ServicePanel.Text(parent, ServicePanel.Muted(d.Ago), left, y + h - 36f, (int)Mathf.Min(220f, right - left - 110f), 30, 24);
            _ = ServicePanel.Text(parent, ServicePanel.Muted(d.NowLabel), right - 100f, y + h - 36f, 100, 30, 24, TMPro.TextAlignmentOptions.TopRight);
        }

        /// <summary>One number of the scale, centred on its height. Returns the width of its column.</summary>
        private static float ScaleLabel(RectTransform parent, string value, float x, float middle)
        {
            string text = ServicePanel.Muted(value);
            TMPro.TextMeshProUGUI label = ServicePanel.Text(parent, text, x, middle - 15f, (int)ScaleMaxWidth, 30, 24);
            return Mathf.Clamp(Mathf.Ceil(label.GetPreferredValues(text, 10000f, 0f).x) + 2f, ScaleMinWidth, ScaleMaxWidth);
        }

        private static int CountPoints(double?[] line)
        {
            int count = 0;
            foreach (double? v in line)
            {
                if (v.HasValue)
                {
                    count++;
                }
            }
            return count;
        }

        private static float X(int point, float left, float right) => left + (point * (right - left) / (CityCharts.Points - 1));

        private static float Y(double value, float top, float bottom, ChartData d)
        {
            double t = (value - d.Min) / (d.Max - d.Min);
            return (float)(bottom - (t * (bottom - top)));
        }

        private static void Bars(RectTransform parent, float left, float right, float top, float bottom, ChartData d)
        {
            float zero = Mathf.Clamp(Y(0.0, top, bottom, d), top, bottom);
            double?[] line = d.Series[0];
            for (int p = 0; p < line.Length; p++)
            {
                if (!line[p].HasValue)
                {
                    continue;
                }
                double v = line[p].Value;
                float yv = Y(v, top, bottom, d);
                float barTop = Mathf.Min(yv, zero);
                float barHeight = Mathf.Max(1f, Mathf.Abs(yv - zero));
                Color colour = v >= 0.0 ? Palette.InkGreen : Palette.InkRed;
                _ = ServicePanel.Box(parent, X(p, left, right) - 10f, barTop, 20f, barHeight, colour);
            }
        }

        private static void Lines(RectTransform parent, float left, float right, float top, float bottom, ChartData d, double?[] line, Color colour)
        {
            for (int p = 0; p < line.Length; p++)
            {
                if (!line[p].HasValue)
                {
                    continue;
                }
                float px = X(p, left, right);
                float py = Y(line[p].Value, top, bottom, d);
                bool before = p > 0 && line[p - 1].HasValue;
                bool after = p < line.Length - 1 && line[p + 1].HasValue;
                if (before)
                {
                    Segment(parent, X(p - 1, left, right), Y(line[p - 1].Value, top, bottom, d), px, py, LineThickness, colour);
                }
                if (!before && !after)
                {
                    Disc(parent, px, py, PointDisc, colour);
                }
                if (p == line.Length - 1)
                {
                    Disc(parent, px, py, LastDisc, colour);
                }
            }
        }

        private static void Disc(RectTransform parent, float cx, float cy, float size, Color colour)
        {
            _ = ServicePanel.Box(parent, cx - (size / 2f), cy - (size / 2f), size, size, colour, null, UiSprites.Disc);
        }

        /// <summary>A straight segment from (x1, y1) to (x2, y2): a thin box turned to the two points (y grows down).</summary>
        private static void Segment(RectTransform parent, float x1, float y1, float x2, float y2, float thickness, Color colour)
        {
            float dx = x2 - x1, dy = y2 - y1;
            float length = Mathf.Sqrt((dx * dx) + (dy * dy));
            RectTransform r = ServicePanel.Box(parent, x1, y1, length, thickness, colour).rectTransform;
            r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(x1, -y1);
            r.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        }
    }
}
