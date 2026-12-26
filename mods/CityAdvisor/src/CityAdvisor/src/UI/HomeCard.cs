using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Layout;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Zoning;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The wealth card of a home (P1), beside the game's own info panel, on the canvas of the map markers. The same look as the
    /// <see cref="VehicleCard"/>: a title bar that drags the card, then the wealth and its bar, the state, the risk of now (P3), the
    /// five rows and the main brake with its solution. All the texts come from the <see cref="HomeCardModel"/>.
    /// </summary>
    public sealed class HomeCard
    {
        /// <summary>Canvas units: 360 px at the panel's 2 × scale.</summary>
        public const float Width = 720f;

        private const float Pad = 24f;
        private const float Inner = Width - (2f * Pad);
        private const float BlockGap = 8f;
        private const float TitleHeight = 68f;
        private const float RowHeight = 52f;
        private const float RowGap = 6f;
        private const float CensusGap = 36f;    // 18 px, free space between the two panels
        private const float CensusOverhang = 0.065f;   // The art of the game's panel goes past its rectangle on each side, by this share of its width
        private const float EdgeMargin = 48f;   // 24 px
        private static readonly int[] Marks = { 41, 71 };

        /// <summary>1.9.0 A: the folded card is a square button with the mod's icon.</summary>
        public const float FoldSize = 56f;

        private RectTransform root;
        private Action onFold;
        private Action onHide;
        private Action onUnfold;
        private Action<HomeClass> onSeeClass;
        private bool dragged;
        private bool folded;
        private string shownKey;
        private float height = 400f;

        public bool IsShown => root != null && root.gameObject.activeSelf;

        /// <summary>True while the card is the folded button (<see cref="SetFolded"/>), not the full card.</summary>
        public bool IsFolded => IsShown && folded;

        /// <param name="foldClicked">The "–" of the title bar: the card folds to its button.</param>
        /// <param name="hideClicked">The button "See its class": the card hides for this home only.</param>
        /// <param name="seeClassClicked">The button "See its class": opens the outlook of the class.</param>
        /// <param name="unfoldClicked">The folded button: the card opens again.</param>
        public void Create(RectTransform canvas, Action foldClicked, Action hideClicked, Action<HomeClass> seeClassClicked, Action unfoldClicked)
        {
            Destroy();
            if (canvas == null)
            {
                return;
            }

            onFold = foldClicked;
            onHide = hideClicked;
            onSeeClass = seeClassClicked;
            onUnfold = unfoldClicked;
            GameObject go = new("CA Home Card", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            root = (RectTransform)go.transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 1f);   // The top stays where it is when the height changes
            root.sizeDelta = new Vector2(Width, height);
            go.SetActive(false);
        }

        public void Destroy()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }

            root = null;
            dragged = false;
            shownKey = null;
        }

        /// <summary>Fills the card and shows it. Built again only when something it shows changes.</summary>
        /// <param name="model">The texts and numbers of the home.</param>
        /// <param name="text">For the labels that are not in the model.</param>
        /// <param name="seeClass">True: the button to the outlook of the class.</param>
        public void Set(HomeCardModel model, TextFormatter text, bool seeClass)
        {
            if (root == null || model == null)
            {
                return;
            }

            folded = false;
            string key = model.Key + "|" + ListKey(model.LotList) + "|" + seeClass + "|" + ServicePanel.TextScale.ToString("0.00") + (int)Palette.Theme;
            if (key != shownKey)
            {
                Build(model, text, seeClass);
                shownKey = key;
            }
            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
            }
        }

        /// <summary>1.9.0 A: the folded card: only its button, beside the game's panel. Built again only when the icon or the scale changes.</summary>
        /// <param name="icon">The mod's icon.</param>
        /// <param name="tooltip">The floating help of the button ("Ver riqueza del edificio").</param>
        public void SetFolded(Sprite icon, string tooltip)
        {
            if (root == null)
            {
                return;
            }

            folded = true;
            string key = "folded|" + (icon != null ? icon.GetInstanceID() : 0) + "|" + ServicePanel.TextScale.ToString("0.00") + (int)Palette.Theme;
            if (key != shownKey)
            {
                BuildFolded(icon, tooltip);
                shownKey = key;
            }
            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            if (root != null && root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(false);
            }
        }

        /// <summary>The game's panel closed: the next card opens beside it again.</summary>
        public void ResetPlace()
        {
            dragged = false;
        }

        private static Box BoxOf(Rect r) => new(r.xMin, r.yMin, r.xMax, r.yMax);

        /// <summary>
        /// Beside the game's census (tops aligned): on its right, or on its left, or at the right edge of the screen. Without a census:
        /// at the right edge, centred. A card the player dragged stays. Always inside the screen.
        /// 1.7.0 A6: the card never covers the game's panel (<paramref name="panelScreen"/>, screen pixels, null when closed): the first
        /// spot that is clear of it, else the spot that covers least (CardSlot). The card is on its own canvas (MapMarkers.CardRect).
        /// </summary>
        public void Place(MapMarkers map, Rect? census, Rect? panelScreen)
        {
            if (!IsShown)
            {
                return;
            }

            Rect rect = map.CanvasRect.rect;
            // 1.9.0 A: the folded button has its own size; the card keeps its place rules.
            float cardWidth = folded ? FoldSize : Width;
            float cardHeight = folded ? FoldSize : height;
            float half = cardWidth / 2f;
            Vector2 at = root.anchoredPosition;
            if (!dragged)
            {
                float edge = rect.xMax - EdgeMargin - half;
                float minX = rect.xMin + EdgeMargin + half;
                // Preference order: right of the census, left of it, then the right edge.
                List<Vector2> spots = new();
                float y = cardHeight / 2f;
                if (census.HasValue && map.ToCanvas(new Vector3(census.Value.xMin, census.Value.yMax, 0f), out Vector2 left)
                    && map.ToCanvas(new Vector3(census.Value.xMax, census.Value.yMax, 0f), out Vector2 right))
                {
                    float gap = CensusGap + ((right.x - left.x) * CensusOverhang);
                    float onRight = right.x + gap + half;
                    float onLeft = left.x - gap - half;
                    y = right.y;
                    if (onRight <= edge)
                    {
                        spots.Add(new Vector2(onRight, y));
                    }
                    if (onLeft >= minX)
                    {
                        spots.Add(new Vector2(onLeft, y));
                    }
                }
                spots.Add(new Vector2(edge, y));

                // S6: each spot is moved inside the screen first, so the choice uses the place the card really takes.
                const float fitMargin = 20f;
                Box screen = BoxOf(rect);
                List<Vector2> fitted = new();
                List<Box> boxes = new();
                foreach (Vector2 spot in spots)
                {
                    (float fx, float fy) = CardSlot.FitInside(spot.x, spot.y, half, cardHeight, screen, fitMargin);
                    fitted.Add(new Vector2(fx, fy));
                    boxes.Add(new Box(fx - half, fy - cardHeight, fx + half, fy));
                }
                Box? obstacle = panelScreen.HasValue ? BoxOf(map.ScreenToCanvas(panelScreen.Value)) : (Box?)null;
                at = fitted[Math.Max(0, CardSlot.Choose(boxes, obstacle))];
            }

            const float margin = 20f;
            at.x = Mathf.Clamp(at.x, rect.xMin + half + margin, rect.xMax - half - margin);
            at.y = Mathf.Min(Mathf.Max(at.y, rect.yMin + cardHeight + margin), rect.yMax - margin);   // The title bar is always on the screen
            root.anchoredPosition = at;
            root.SetAsLastSibling();
        }

        private void Build(HomeCardModel model, TextFormatter text, bool seeClass)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            }

            // Title bar: it is the handle to drag the card.
            Image bar = ServicePanel.Box(root, 0f, 0f, Width, TitleHeight, Palette.Header);
            bar.preserveAspect = false;
            bar.raycastTarget = true;
            VehicleCard.CardDrag drag = bar.gameObject.AddComponent<VehicleCard.CardDrag>();
            drag.Target = root;
            drag.Moved = () => dragged = true;
            TMPro.TextMeshProUGUI title = ServicePanel.Text(bar.transform, "<b>" + model.Title + "</b>", Pad, 12f, (int)(Width - Pad - 80f), 46, 30);
            title.color = Palette.HeaderInk;
            title.raycastTarget = false;
            _ = ServicePanel.SecondaryButton(bar.transform, "–", Width - 58f, 10f, 48f, 48f, 28, () => onFold?.Invoke());   // 1.9.0 A: folds, not hides

            float y = TitleHeight + 14f;
            if (model.Hidden)
            {
                y += Wrapped(model.HiddenText, Pad, y, Inner, 30, Palette.Ink);
            }
            else if (model.Wealthless)
            {
                y = LotBlock(model, text, y);   // An empty lot: no wealth, only its list
            }
            else
            {
                y = Head(model, y);
                y = State(model, text, y);
                y = Rows(model, text, y);
                y = Brake(model, text, y);
                y = LotBlock(model, text, y);
                if (seeClass)
                {
                    y += BlockGap;
                    HomeClass home = model.Class;
                    _ = ServicePanel.SecondaryButton(root, text.Get(WealthKeys.HomeSeeClass), Pad, y, 320f, 52f, 28, () =>
                    {
                        onHide?.Invoke();   // The card of this home steps aside: the panel that opens is not covered
                        onSeeClass?.Invoke(home);
                    });
                    y += 52f;
                }
            }

            height = y + Pad;
            root.sizeDelta = new Vector2(Width, height);
            Image sheet = ServicePanel.BorderedBox(root, 0f, 0f, Width, height, Palette.Sheet, Palette.Border);
            sheet.raycastTarget = true;   // Clicks on the card do not reach the map
            sheet.transform.parent.SetAsFirstSibling();
        }

        /// <summary>1.9.0 A: the folded card: a square button with the mod's icon. A click opens the card again.</summary>
        private void BuildFolded(Sprite icon, string tooltip)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            }
            root.sizeDelta = new Vector2(FoldSize, FoldSize);
            height = FoldSize;
            Image button = ServicePanel.BorderedBox(root, 0f, 0f, FoldSize, FoldSize, Palette.Header, Palette.Border, () => onUnfold?.Invoke());
            button.raycastTarget = true;
            SGModUIResources.SetTooltip(button, tooltip);
            if (icon != null)
            {
                Image glyph = ServicePanel.Box(root, 8f, 8f, FoldSize - 16f, FoldSize - 16f, Color.white, null, icon);
                glyph.raycastTarget = false;
            }
        }

        /// <summary>The class and the wealth, then the bar from 0 to 100 with its two marks.</summary>
        private float Head(HomeCardModel model, float y)
        {
            _ = ServicePanel.Text(root, model.ClassLabel, Pad, y + 4f, (int)(Inner - 250f), 40, 28);
            _ = ServicePanel.Text(root, "<b>" + model.Wealth + "</b>", Pad + Inner - 240f, y, 240, 48, 35, TMPro.TextAlignmentOptions.TopRight);
            y += 48f + BlockGap;

            const float barHeight = 20f;
            Image track = ServicePanel.BorderedBox(root, Pad, y, Inner, barHeight, Palette.Track, Palette.Border);
            float room = Inner - (2f * ServicePanel.BorderWidth);
            float fill = room * Mathf.Clamp01(model.WealthValue / 100f);
            if (fill >= 1f)
            {
                ServicePanel.Box(track.transform, 0f, 0f, fill, barHeight - (2f * ServicePanel.BorderWidth), Palette.ActiveButton).preserveAspect = false;
            }
            foreach (int mark in Marks)
            {
                float x = Pad + ServicePanel.BorderWidth + (room * mark / 100f);
                ServicePanel.Box(root, x - 1.5f, y - 6f, 3f, 32f, Palette.Ink).preserveAspect = false;
                string label = model.UpMark == mark ? "<b>" + mark + "</b>" : mark.ToString();
                ServicePanel.Text(root, label, x - 40f, y + 26f, 80, 34, 26, TMPro.TextAlignmentOptions.Top).color = Palette.TextInk(Palette.InkMuted);
            }
            return y + barHeight + 40f + BlockGap;
        }

        /// <summary>The chip with the state, the note of the sum, and the risk of now.</summary>
        private float State(HomeCardModel model, TextFormatter text, float y)
        {
            float x = Pad;
            if (model.Chip != CardChip.None)
            {
                Severity level = model.Chip == CardChip.Low ? Severity.Warning : Severity.Ok;
                string word = text.Get(model.Chip == CardChip.Ok ? TextKeys.CardOk : model.Chip == CardChip.Ready ? WealthKeys.HomeChipReady : WealthKeys.HomeChipLow);
                x += Chip(root, word, x, y, 40f, 200f, Palette.ChipOf(level), Palette.ChipInkOf(level)) + 12f;
            }
            float h = Mathf.Max(44f, Wrapped(model.Status, x, y + 3f, Pad + Inner - x, 28, Palette.Ink) + 6f);
            Image area = ServicePanel.Box(root, Pad, y, Inner, h, Color.clear);
            area.raycastTarget = true;
            SGModUIResources.SetTooltip(area, model.StatusTooltip);
            y += h + BlockGap;

            if (model.SumNote != null)
            {
                y += Wrapped(model.SumNote, Pad, y, Inner, 26, Palette.TextInk(Palette.InkMuted)) + BlockGap;
            }
            if (model.RiskLevel.HasValue)
            {
                string risk = "<b>" + model.RiskText + "</b>";
                float boxHeight = Mathf.Max(RowHeight, Preferred(risk, Inner - 64f, 28, true).y + 18f);
                Image box = ServicePanel.BorderedBox(root, Pad, y, Inner, boxHeight, Palette.RowBackground, Palette.Border);
                _ = ServicePanel.Box(box.transform, 14f, 14f, 20f, 20f, Palette.ChipOf(model.RiskLevel.Value), null, UiSprites.Disc);
                _ = Wrapped(risk, Pad + 48f, y + 8f, Inner - 64f, 28, Palette.Ink);
                y += boxHeight + BlockGap;
            }
            return y;
        }

        /// <summary>The five rows: label (and the chip of the main brake), points, and the points it can win.</summary>
        private float Rows(HomeCardModel model, TextFormatter text, float y)
        {
            const float labelX = 20f, pointsWidth = 100f;
            string brake = text.Get(WealthKeys.HomeBrake);
            float brakeWide = Wide("<b>" + brake + "</b>", 26) + 28f;

            // A long language: the last column gets narrower before a label does.
            float canWin = 220f;
            foreach (HomeCardRow r in model.Rows)
            {
                if (Wide(r.Label, 30) + 4f + (r.IsBrake ? brakeWide + 12f : 0f) > LabelRoom(canWin))
                {
                    canWin = 160f;
                    break;
                }
            }

            float labelRoom = LabelRoom(canWin);
            foreach (HomeCardRow r in model.Rows)
            {
                Image row = ServicePanel.BorderedBox(root, Pad, y, Inner, RowHeight, r.IsBrake ? Palette.SelectedRow : Palette.RowBackground, Palette.Border);
                Transform t = row.transform;
                float labelWidth = Mathf.Min(Wide(r.Label, 30) + 4f, labelRoom);
                if (r.IsBrake)
                {
                    ServicePanel.Box(t, 0f, 0f, 6f, RowHeight - (2f * ServicePanel.BorderWidth), Palette.ActiveButton).preserveAspect = false;
                    float chipWidth = Mathf.Min(brakeWide, labelRoom * 0.6f);
                    labelWidth = Mathf.Min(labelWidth, labelRoom - chipWidth - 12f);
                    _ = Chip(t, brake, labelX + labelWidth + 12f, 6f, 36f, chipWidth, Palette.ActiveButton, Palette.InkOnActive);
                }
                _ = ServicePanel.Text(t, r.Label, labelX, 4f, (int)Mathf.Ceil(labelWidth), 40, 30);
                _ = ServicePanel.Text(t, "<b>" + r.Points + "</b>", Inner - 20f - canWin - pointsWidth, 4f, (int)pointsWidth, 40, 30, TMPro.TextAlignmentOptions.TopRight);
                ServicePanel.Text(t, r.CanWin, Inner - canWin - 14f, 7f, (int)canWin, 36, 26, TMPro.TextAlignmentOptions.TopRight).color = Palette.TextInk(Palette.InkMuted);
                y += RowHeight + RowGap;
            }
            return y + BlockGap;

            float LabelRoom(float last) => Inner - 20f - last - pointsWidth - labelX - 12f;
        }

        private float Brake(HomeCardModel model, TextFormatter text, float y)
        {
            if (model.BrakeTitle != null)
            {
                y += Wrapped("<b>" + model.BrakeTitle + "</b>", Pad, y, Inner, 35, Palette.Ink) + BlockGap;
            }
            y += Wrapped(model.Cause, Pad, y, Inner, 30, Palette.Ink) + BlockGap;
            if (model.Fix != null)
            {
                y += Wrapped("<b>" + text.Get(TextKeys.DetailSolution) + "</b> " + model.Fix, Pad, y, Inner, 30, Palette.Ink) + BlockGap;
            }
            return y;
        }

        /// <summary>The list of the lot (1.6.0 §4): one line per fact with its mark, the action of the first line not met, and the note.</summary>
        private float LotBlock(HomeCardModel model, TextFormatter text, float y)
        {
            LotListView list = model.LotList;
            if (list == null)
            {
                return y;
            }
            if (!model.Wealthless)
            {
                y += BlockGap;
                y += Wrapped("<b>" + list.Title + "</b>", Pad, y, Inner, 33, Palette.Ink) + BlockGap;
            }
            // 1.8.0: what happened on the lot (a fire of another mod) first, with a warning mark.
            if (list.Event != null)
            {
                foreach (string ev in list.Event)
                {
                    _ = ServicePanel.Box(root, Pad + 4f, y + 10f, 20f, 20f, Palette.ChipOf(Severity.Warning), null, UiSprites.Disc);
                    y += Wrapped(ev, Pad + 40f, y, Inner - 40f, 28, Palette.Ink) + 6f;
                }
                if (list.Lines.Count > 0)
                {
                    y += BlockGap;
                }
            }
            foreach (LotListLine line in list.Lines)
            {
                Color mark = line.Unknown ? Palette.InkMuted : Palette.ChipOf(line.Met ? Severity.Ok : Severity.Warning);
                Color ink = line.Gray ? Palette.TextInk(Palette.InkMuted) : Palette.Ink;
                _ = ServicePanel.Box(root, Pad + 4f, y + 10f, 20f, 20f, mark, null, UiSprites.Disc);
                y += Wrapped(line.Text, Pad + 40f, y, Inner - 40f, 28, ink) + 6f;
            }
            if (list.Advice != null)
            {
                y += BlockGap;
                y += Wrapped("<b>" + text.Get(TextKeys.DetailSolution) + "</b> " + list.Advice, Pad, y, Inner, 30, Palette.Ink) + BlockGap;
            }
            if (list.Note != null)
            {
                y += Wrapped(list.Note, Pad, y, Inner, 26, Palette.TextInk(Palette.InkMuted)) + BlockGap;
            }
            if (list.Productivity != null)
            {
                // 1.7.0 C3: apart from the list, after its action and its note: the action of the list is not the one of the productivity
                y += BlockGap;
                y += Wrapped(list.Productivity, Pad, y, Inner, 28, Palette.Ink) + BlockGap;
            }
            return y;
        }

        /// <summary>What the list shows, for the rebuild check: a change of a line or of the action builds the card again.</summary>
        private static string ListKey(LotListView list)
        {
            if (list == null)
            {
                return string.Empty;
            }
            return list.Title + "\n" + string.Join("\n", list.Lines.Select(l => (l.Met ? "1" : "0") + (l.Gray ? "g" : "") + (l.Unknown ? "u" : "") + l.Text))
                + "\n" + list.Productivity + "\n" + list.Advice + "\n" + list.Note
                + "\n" + (list.Event == null ? string.Empty : string.Join("\n", list.Event));
        }

        /// <summary>A filled chip with its word. Returns its width (at most <paramref name="max"/>).</summary>
        private float Chip(Transform parent, string word, float x, float y, float h, float max, Color fill, Color ink)
        {
            float width = Mathf.Min(Wide("<b>" + word + "</b>", 26) + 28f, max);
            Image chip = ServicePanel.Box(parent, x, y, width, h, fill);
            chip.preserveAspect = false;
            ServicePanel.Text(chip.transform, "<b>" + word + "</b>", 4f, 0f, (int)width - 8, (int)h, 26, TMPro.TextAlignmentOptions.Center).color = ink;
            return width;
        }

        /// <summary>A text in full at its size. Returns its height.</summary>
        private float Wrapped(string s, float x, float y, float width, int size, Color ink)
        {
            TMPro.TextMeshProUGUI label = ServicePanel.Text(root, s, x, y, (int)width, 40, size, wrap: true);
            label.enableAutoSizing = false;
            label.fontSize = ServicePanel.Scaled(size);
            label.overflowMode = TMPro.TextOverflowModes.Overflow;
            label.color = ink;
            float h = Mathf.Ceil(label.GetPreferredValues(s, width, 0f).y) + 2f;
            label.rectTransform.sizeDelta = new Vector2(width, h);
            return h;
        }

        private float Wide(string s, int size) => Preferred(s, 10000f, size, false).x;

        /// <summary>The size of a text before its box is made. The label that measures it is removed.</summary>
        private Vector2 Preferred(string s, float width, int size, bool wrap)
        {
            TMPro.TextMeshProUGUI probe = ServicePanel.Text(root, string.Empty, 0f, 0f, (int)width, 40, size, wrap: wrap);
            probe.enableAutoSizing = false;
            probe.fontSize = ServicePanel.Scaled(size);
            Vector2 value = probe.GetPreferredValues(s, width, 0f);
            UnityEngine.Object.Destroy(probe.gameObject);
            return new Vector2(Mathf.Ceil(value.x), Mathf.Ceil(value.y));
        }
    }
}
