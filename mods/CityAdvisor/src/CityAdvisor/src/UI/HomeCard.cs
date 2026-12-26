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
        private Action<bool> onStory;    // 2.2.0: the tab: true = Story, false = Wealth
        private Action<int> onStep;      // 2.2.0: an arrow: -1 previous, +1 next
        private Action<int> onGo;        // 2.2.0: "See workplace" or "See school": the lot to go to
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
        /// <param name="storyClicked">2.2.0: a tab of the card: true opens Story, false opens Wealth.</param>
        /// <param name="stepClicked">2.2.0: an arrow of the story: -1 the previous household, +1 the next one.</param>
        /// <param name="goClicked">2.2.0: "See workplace" or "See school": the lot the camera goes to.</param>
        public void Create(RectTransform canvas, Action foldClicked, Action hideClicked, Action<HomeClass> seeClassClicked, Action unfoldClicked,
            Action<bool> storyClicked = null, Action<int> stepClicked = null, Action<int> goClicked = null)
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
            onStory = storyClicked;
            onStep = stepClicked;
            onGo = goClicked;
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
        /// <param name="story">2.2.0: the story part of the home (null: no tabs, the card is the Wealth view of 2.1).</param>
        public void Set(HomeCardModel model, TextFormatter text, bool seeClass, HomeStoryView story = null)
        {
            if (root == null || model == null)
            {
                return;
            }

            folded = false;
            string wealthKey = model.Key + "|" + ListKey(model.LotList) + "|" + seeClass;
            string tabs = text.Get(StoryKeys.TabWealth) + "/" + text.Get(StoryKeys.TabStory);
            string key = HomeStoryView.CardKey(story, wealthKey, tabs) + "|" + ServicePanel.TextScale.ToString("0.00") + (int)Palette.Theme;
            if (key != shownKey)
            {
                Build(model, text, seeClass, story);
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

        /// <summary>2.2.0 C1: the card keeps the place the player gave it, with no game panel beside it.</summary>
        public void KeepPlace() => dragged = true;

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

        private void Build(HomeCardModel model, TextFormatter text, bool seeClass, HomeStoryView story)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            }

            // Title bar: transparent, the handle to drag the card. Its only button folds the card.
            Image bar = ServicePanel.Box(root, 0f, 0f, Width, TitleHeight, Color.clear);
            bar.preserveAspect = false;
            bar.raycastTarget = true;
            VehicleCard.CardDrag drag = bar.gameObject.AddComponent<VehicleCard.CardDrag>();
            drag.Target = root;
            drag.Moved = () => dragged = true;
            _ = ServicePanel.SecondaryButton(bar.transform, "–", Width - 58f, 10f, 48f, 48f, 28, () => onFold?.Invoke());   // 1.9.0 A: folds, not hides
            if (story != null)
            {
                Tabs(bar.transform, text, story.Open);   // 2.2.0: Wealth | Story, in the title bar
            }

            float y = TitleHeight + 4f;
            if (story is { Open: true })
            {
                y = Story(story, text, y);   // 2.2.0: the story replaces the wealth view; the tabs stay above
            }
            else if (model.Hidden)
            {
                y += Title(model, y, Inner);
                y += Wrapped(model.HiddenText, Pad, y, Inner, 30, Palette.Ink);
            }
            else if (model.Wealthless)
            {
                y += Title(model, y, Inner);
                y = LotBlock(model, text, y);   // An empty lot: no wealth, only its list
            }
            else
            {
                y = Head(model, text, y);   // The title is in the head, beside the gauge
                y = Rows(model, y);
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
            _ = Ui.Glass(root, Width, height);   // The glass is the back; it takes the clicks, so they do not reach the map
        }

        /// <summary>2.2.0: the two tabs of the title bar. The active one does nothing when pressed.</summary>
        private void Tabs(Transform bar, TextFormatter text, bool storyOpen)
        {
            float x = Pad;
            x += TabButton(bar, text.Get(StoryKeys.TabWealth), x, !storyOpen, false) + 8f;
            _ = TabButton(bar, text.Get(StoryKeys.TabStory), x, storyOpen, true);
        }

        private float TabButton(Transform bar, string label, float x, bool active, bool story)
        {
            float w = Math.Min(Math.Max(140f, Wide("<b>" + label + "</b>", 26) + 40f), 300f);
            Action click = active ? (Action)(() => { }) : () => onStory?.Invoke(story);
            _ = ServicePanel.MakeButton(bar, label, x, 10f, w, 48f, 26, click, active);
            return w;
        }

        /// <summary>
        /// 2.2.0: the story of the household, top to bottom. Every text is wrapped at its full size (no shrink): the card never shrinks a
        /// line below 26. Returns the bottom of the story.
        /// </summary>
        private float Story(HomeStoryView story, TextFormatter text, float y)
        {
            HomeStoryModel s = story.Story;
            bool arrows = s.Count > 1;
            float titleWidth = arrows ? Inner - 120f : Inner;
            float titleHeight = Math.Max(48f, Wrapped("<b>" + s.Title + "</b>", Pad, y, titleWidth, 36, Palette.Ink));
            if (arrows)
            {
                float x = Pad + Inner - 104f;
                StepButton(x, y, -1, text.Get(StoryKeys.Previous), UiSprites.ArrowLeft);
                StepButton(x + 56f, y, 1, text.Get(StoryKeys.Next), UiSprites.ArrowRight);
            }
            y += titleHeight + 4f;

            string line = s.ClassName + (arrows ? " · " + (s.Position + 1) + " / " + s.Count : string.Empty);
            y += Wrapped(line, Pad, y, Inner, 28, Palette.TextInk(Palette.InkMuted)) + BlockGap;
            y += Wrapped(s.Story, Pad, y, Inner, 30, Palette.Ink) + BlockGap;
            if (s.Outcome != null)
            {
                string label = s.OutcomeLabel != null ? "<b>" + s.OutcomeLabel + "</b> " : string.Empty;
                y += Wrapped(label + s.Outcome, Pad, y, Inner, 30, Palette.Ink) + BlockGap;
            }
            if (story.Now != null)
            {
                y += Wrapped("<b>" + text.Get(StoryKeys.Now) + "</b> " + story.Now, Pad, y, Inner, 28, Palette.TextInk(Palette.InkMuted)) + BlockGap;
            }

            // "See workplace" and "See school": the first on the row, the second below it when they do not fit side by side.
            List<(string Label, int Lot)> go = new();
            if (s.WorkLot >= 0)
            {
                go.Add((text.Get(StoryKeys.GoWork), s.WorkLot));
            }
            if (s.SchoolLot >= 0)
            {
                go.Add((text.Get(StoryKeys.GoSchool), s.SchoolLot));
            }
            if (go.Count == 0)
            {
                return y;
            }
            y += BlockGap;
            float at = Pad;
            foreach ((string label, int lot) in go)
            {
                float w = Math.Min(Wide("<b>" + label + "</b>", 28) + 48f, Inner);   // the label is drawn in bold: measure it bold
                if (at > Pad && at + w > Pad + Inner)
                {
                    at = Pad;
                    y += 52f + 12f;
                }
                _ = ServicePanel.SecondaryButton(root, label, at, y, w, 52f, 28, () => onGo?.Invoke(lot));
                at += w + 12f;
            }
            return y + 52f;
        }

        /// <summary>2.2.0: an arrow button of the story. Its glyph is a box on top, not a turned transform (the pivot is a corner).</summary>
        private void StepButton(float x, float y, int delta, string tooltip, Sprite sprite)
        {
            Image button = ServicePanel.SecondaryButton(root, string.Empty, x, y, 48f, 48f, 28, () => onStep?.Invoke(delta));
            SGModUIResources.SetTooltip(button, tooltip);
            Image glyph = ServicePanel.Box(root, x + 14f, y + 14f, 20f, 20f, Palette.Ink, null, sprite);
            glyph.raycastTarget = false;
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
            Image button = ServicePanel.BorderedBox(root, 0f, 0f, FoldSize, FoldSize, Color.white, Palette.Border, () => onUnfold?.Invoke(),
                ServicePanel.BorderWidth, FoldSize / 2f);
            Ui.Shade(button, Palette.GlassTop, Palette.GlassBottom);   // Round glass, like the card
            button.raycastTarget = true;
            SGModUIResources.SetTooltip(button, tooltip);
            if (icon != null)
            {
                Image glyph = ServicePanel.Box(root, 13f, 13f, FoldSize - 26f, FoldSize - 26f, Palette.Accent, null, icon);
                glyph.raycastTarget = false;
            }
        }

        /// <summary>A title in bold, for the cards without a head. Returns its height.</summary>
        private float Title(HomeCardModel model, float y, float width)
        {
            TMPro.TextMeshProUGUI title = ServicePanel.Text(root, "<b>" + model.Title + "</b>", Pad, y, (int)width, 48, 36);
            title.raycastTarget = false;
            return 52f;
        }

        /// <summary>
        /// The wealth as a gauge on the left (its colour by the marks of the class), and beside it the title, the state with its chip,
        /// the note of the sum and the risk of now. Returns the bottom of the head.
        /// </summary>
        private float Head(HomeCardModel model, TextFormatter text, float y)
        {
            const float gauge = 236f;
            float textX = Pad + gauge + 24f;
            float textWidth = Pad + Inner - textX;

            string number = model.Wealth.Split('/')[0].Trim();
            _ = Ui.GaugeText(root, Pad, y, gauge, Mathf.Clamp01(model.WealthValue / 100f), WealthColour(model.WealthValue), number + "\n/ 100");

            float ty = y + 4f;
            TMPro.TextMeshProUGUI title = ServicePanel.Text(root, "<b>" + model.Title + "</b>", textX, ty, (int)textWidth, 48, 36);
            title.raycastTarget = false;
            ty += 52f;

            float x = textX;
            if (model.Chip != CardChip.None)
            {
                Severity level = model.Chip == CardChip.Low ? Severity.Warning : Severity.Ok;
                string word = text.Get(model.Chip == CardChip.Ok ? TextKeys.CardOk : model.Chip == CardChip.Ready ? WealthKeys.HomeChipReady : WealthKeys.HomeChipLow);
                x += Chip(root, word, x, ty, 40f, 200f, Palette.ChipOf(level), Palette.ChipInkOf(level)) + 12f;
            }
            float statusHeight = Mathf.Max(44f, Wrapped(model.Status, x, ty + 3f, textX + textWidth - x, 28, Palette.Ink) + 6f);
            Image area = ServicePanel.Box(root, textX, ty, textWidth, statusHeight, Color.clear);
            area.raycastTarget = true;
            SGModUIResources.SetTooltip(area, model.StatusTooltip);
            ty += statusHeight + BlockGap;

            if (model.SumNote != null)
            {
                ty += Wrapped(model.SumNote, textX, ty, textWidth, 26, Palette.TextInk(Palette.InkMuted)) + BlockGap;
            }
            if (model.RiskLevel.HasValue)
            {
                _ = ServicePanel.Box(root, textX, ty + 8f, 20f, 20f, Palette.ChipOf(model.RiskLevel.Value), null, UiSprites.Disc);
                ty += Wrapped("<b>" + model.RiskText + "</b>", textX + 30f, ty, textWidth - 30f, 28, Palette.Ink) + BlockGap;
            }
            return y + Mathf.Max(gauge, ty - y) + BlockGap;
        }

        /// <summary>Red below the first mark of the class, amber below the second, green from there on (the marks of <see cref="Marks"/>).</summary>
        private static Color WealthColour(float wealth)
        {
            Severity level = wealth < Marks[0] ? Severity.Critical : wealth < Marks[1] ? Severity.Warning : Severity.Ok;
            return Palette.ForSeverity(level);
        }

        /// <summary>
        /// The five rows, without boxes: the label, the points, a bar and what the row can win. The bar fills to the share of the row
        /// (copper for the main brake). A row with no share has no bar: an empty one would read as 0 %.
        /// </summary>
        private float Rows(HomeCardModel model, float y)
        {
            const float labelWidth = 250f, pointsX = 262f, pointsWidth = 96f, barX = 374f, barWidth = 136f, winX = 526f;
            float winWidth = Inner - winX;
            for (int i = 0; i < model.Rows.Count; i++)
            {
                HomeCardRow r = model.Rows[i];
                if (i > 0)
                {
                    _ = Ui.Divider(root, Pad, y - (RowGap / 2f), Inner);
                }

                string label = r.IsBrake ? "<b>" + r.Label + "</b>" : r.Label;
                TMPro.TextMeshProUGUI name = ServicePanel.Text(root, label, Pad, y + 4f, (int)labelWidth, 40, 30);
                name.color = r.IsBrake ? Palette.TextInk(Palette.Accent) : Palette.Ink;
                _ = ServicePanel.Text(root, "<b>" + r.Points + "</b>", Pad + pointsX, y + 4f, (int)pointsWidth, 40, 30, TMPro.TextAlignmentOptions.TopRight);
                if (r.Share.HasValue)
                {
                    _ = ServicePanel.RoundedBox(root, Pad + barX, y + 19f, barWidth, 14f, Palette.Track, 7f);
                }
                if (r.Share is > 0f)
                {
                    _ = ServicePanel.RoundedBox(root, Pad + barX, y + 19f, barWidth * r.Share.Value, 14f, r.IsBrake ? Palette.ActiveButton : Palette.Border, 7f);
                }
                ServicePanel.Text(root, r.CanWin, Pad + winX, y + 7f, (int)winWidth, 36, 26, TMPro.TextAlignmentOptions.TopRight).color = Palette.TextInk(Palette.InkGreen);
                y += RowHeight + RowGap;
            }
            return y + BlockGap;
        }

        private float Brake(HomeCardModel model, TextFormatter text, float y)
        {
            if (model.BrakeTitle != null)
            {
                y += Wrapped("<b>" + model.BrakeTitle + "</b>", Pad, y, Inner, 35, Palette.TextInk(Palette.Accent)) + BlockGap;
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
                y += Wrapped("<b>" + list.Title + "</b>", Pad, y, Inner, 33, Palette.TextInk(Palette.Accent)) + BlockGap;
            }
            // 1.8.0: what happened on the lot (a fire of another mod) first, with a warning mark.
            if (list.Event != null)
            {
                foreach (string ev in list.Event)
                {
                    _ = ServicePanel.Box(root, Pad + 4f, y + 10f, 20f, 20f, Palette.InkAmber, null, UiSprites.Disc);
                    y += Wrapped(ev, Pad + 40f, y, Inner - 40f, 28, Palette.Ink) + 6f;
                }
                if (list.Lines.Count > 0)
                {
                    y += BlockGap;
                }
            }
            foreach (LotListLine line in list.Lines)
            {
                Color mark = line.Unknown ? Palette.InkMuted : line.Met ? Palette.InkGreen : Palette.InkAmber;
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
