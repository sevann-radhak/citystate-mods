using System.Linq;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityChallenges.UI
{
    /// <summary>
    /// The window: a chapter list on the left and the challenge cards of the chosen chapter on the right.
    /// The rules are in ViewBuilder (Core); this class only draws the rows it gives.
    /// It is rebuilt when it opens, at each month change while it is open, and after a chapter or follow click.
    /// </summary>
    internal static class ChallengeWindow
    {
        private const float WindowWidth = 1500f;
        private const float WindowHeight = 1320f;
        private const float BodyWidth = 1404f;
        private const float BodyHeight = 1152f;
        private const float ColumnWidth = 420f;
        private const float ListX = 440f;
        private const float ListWidth = 964f;
        private const float ListTop = 276f;
        private const float PathTop = 178f;
        private const float WonderTop = 222f;
        private const float PathWidth = 1100f;
        private const float PathButtonX = 1160f;
        private const float PathButtonWidth = 244f;
        private const float LevelTop = 60f;
        private const float BarTop = 106f;
        private const float BarHeight = 20f;
        private const float NextTop = 134f;
        private const float CardHeight = 440f;
        private const float CardGap = 12f;
        private const float TileWidth = 304f;

        /// <summary>The chapter that the cheated city cannot earn stars in.</summary>
        private const string StarsChapter = "race-to-stars";

        private static readonly Color Bar = new Color(0.2f, 0.2f, 0.2f);
        private static readonly Color BarFill = new Color(0.9f, 0.9f, 0.9f);

        private static RectTransform root;
        private static RectTransform body;
        private static string chosen;

        /// <summary>The scroll content of the card list in the current window. Null before the first build.</summary>
        private static RectTransform listContent;

        /// <summary>The chapter the card list was built for. Its scroll position is kept only when the chapter stays the same.</summary>
        private static string shownChapter;

        /// <summary>True while the window is on screen.</summary>
        internal static bool IsOpen
        {
            get { return root != null; }
        }

        /// <summary>The medal button and the key: open when closed, close when open.</summary>
        internal static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Escape: closes the window when it is open. True only when this call closed it.</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            Close();
            return true;
        }

        /// <summary>Called at each month change. Rebuilds the window only when it is open.</summary>
        internal static void Refresh()
        {
            if (IsOpen) Rebuild();
        }

        /// <summary>The scene unloads: close the window and drop its objects.</summary>
        internal static void Forget()
        {
            if (IsOpen) Close();
            root = null;
            body = null;
            listContent = null;
            shownChapter = null;
        }

        private static void Open()
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.Run == null || CityChallengesMod.Catalog == null) return;

            runner.ForgetDisplaySample();
            root = SGModUIResources._.CreateWindow(ModTexts.Get(TextKeys.ModName), WindowWidth, WindowHeight,
                out RectTransform content, OnClosed);
            body = SGModUIResources.CreateContainer(content, "Challenges", 0f, 0f, BodyWidth, BodyHeight);
            WindowFront.Attach(root);
            Rebuild();
        }

        private static void Close()
        {
            SGModUIResources.CloseWindow(root.gameObject, OnClosed);
        }

        /// <summary>Called by the game's close button, by Escape, or by our own Close.</summary>
        private static void OnClosed()
        {
            root = null;
            body = null;
            listContent = null;
            shownChapter = null;
        }

        private static void Rebuild()
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (!IsOpen) return;
            if (runner == null || runner.Run == null)
            {
                Close();
                return;
            }

            // The scroll position of the old card list, read before the list is removed.
            Vector2? scrollAt = listContent != null ? (Vector2?)listContent.anchoredPosition : null;
            string previousChapter = shownChapter;

            ClearChildren(body);
            CityRun run = runner.Run;
            CitySample sample = runner.ViewSample();
            WindowView view = ViewBuilder.Build(CityChallengesMod.Catalog, run.Engine, run.State, sample, ModTexts.Table, TransitReader.Present(), LotReader.Present());

            if (view.Chapters.All(c => c.Id != chosen))
                chosen = view.Chapters.Count > 0 ? view.Chapters[0].Id : null;

            BuildHeader(view, run.State, runner.PathState, runner.MedalLevel(), runner);
            BuildChapters(view);
            BuildCards(view, run.State, sample != null && sample.WithHelp);

            // The same chapter keeps its scroll position (a monthly refresh or a Follow click). A new chapter starts at the top.
            if (scrollAt.HasValue && listContent != null && previousChapter == chosen)
            {
                Canvas.ForceUpdateCanvases();
                listContent.anchoredPosition = scrollAt.Value;
            }

            Fit.Readable(root);
        }

        private static void BuildHeader(WindowView view, CityState state, RewardsState rewards, int medalLevel, ChallengeRunner runner)
        {
            SGModUIResources kit = SGModUIResources._;
            Fit.MainText(kit.CreateLabel(body, view.Header, 0f, 0f, 700f, 56f, 40f));
            // 1.7: the chronicle sits in the level row, above the Monuments button, in the same column (x PathButtonX).
            Fit.Label(kit.CreateButton(body, ModTexts.Get(TextKeys.ChronicleOpen), PathButtonX, LevelTop, PathButtonWidth, 40f,
                () => ModLog.Try("Chronicle window", ChronicleWindow.Toggle), 26f));
            Fit.SmallText(kit.CreateLabel(body, view.MedalCounts, 700f, 0f, 704f, 56f, 32f, TextAlignmentOptions.MidlineRight));

            string note = null;
            if (state.Unreadable != null) note = ModTexts.Get(TextKeys.WindowUnreadable);
            else if (!state.HistoryChecked) note = ModTexts.Get(TextKeys.WindowWaiting);

            // An unreadable save shows only the note. Without a level table there is no level part.
            LevelTable table = CityChallengesMod.Levels;
            LevelView level = null;
            if (table != null && state.Unreadable == null)
            {
                LevelStatus status = Levels.StatusOf(table, CityChallengesMod.Catalog, state);
                level = ViewBuilder.BuildLevel(table, status, ModTexts.Table);
                BuildLevel(kit, level);
            }

            // A note takes the place of the next reward line.
            string below = note ?? (level != null ? level.NextLine : null);
            if (below != null) Fit.SmallText(kit.CreateLabel(body, below, 0f, NextTop, BodyWidth, 40f, 26f));

            // The path line: under the level line, with the "Paths" button when the paths can be used.
            PathLine path = PathsView.Line(rewards, medalLevel, ModTexts.Table);
            if (!string.IsNullOrEmpty(path.Text)) Fit.SmallText(kit.CreateLabel(body, path.Text, 0f, PathTop, PathWidth, 40f, 26f));
            if (path.ShowButton)
            {
                Fit.Label(kit.CreateButton(body, ModTexts.Get(TextKeys.PathOpen), PathButtonX, PathTop, PathButtonWidth, 40f,
                    () => ModLog.Try("Paths window", PathWindow.Toggle), 26f));
            }

            // The wonder line: under the path line, with the "Wonders" button. No line and no button without wonder cards.
            string wonderLine = WondersView.Line(runner.WonderCards());
            if (wonderLine != null)
            {
                float lineWidth = runner.HasNewWonders ? PathWidth - 80f : PathWidth;
                Fit.SmallText(kit.CreateLabel(body, wonderLine, 0f, WonderTop, lineWidth, 40f, 26f));
                Fit.Label(kit.CreateButton(body, ModTexts.Get(TextKeys.WonderOpen), PathButtonX, WonderTop, PathButtonWidth, 40f,
                    () => ModLog.Try("Wonders window", WonderWindow.Toggle), 26f));
                // 1.7: a wonder that is ready and not opened yet gives the button its "New" mark.
                if (runner.HasNewWonders)
                {
                    Fit.SmallText(kit.CreateLabel(body, ModTexts.Get(TextKeys.UnlockNew), PathButtonX - 130f, WonderTop, 120f, 40f, 26f,
                        TextAlignmentOptions.MidlineRight));
                }
            }
        }

        private static void BuildLevel(SGModUIResources kit, LevelView level)
        {
            // 1.7: the title and the points stop before the Chronicle button (x PathButtonX).
            Fit.MainText(kit.CreateLabel(body, level.Title, 0f, LevelTop, 624f, 40f, 32f));
            Fit.SmallText(kit.CreateLabel(body, level.Progress, 640f, LevelTop, 504f, 40f, 28f, TextAlignmentOptions.MidlineRight));

            SetColor(kit.CreatePanel(body, 0f, BarTop, BodyWidth, BarHeight), Bar);
            if (level.Fraction > 0f) SetColor(kit.CreatePanel(body, 0f, BarTop, BodyWidth * level.Fraction, BarHeight), BarFill);
        }

        private static void BuildChapters(WindowView view)
        {
            SGModUIResources kit = SGModUIResources._;
            float y = ListTop;
            foreach (ChapterRow chapter in view.Chapters)
            {
                string id = chapter.Id;
                bool selected = id == chosen;
                Button button = kit.CreateButton(body, chapter.Title + "   " + chapter.CountText, 0f, y, ColumnWidth, 64f,
                    () => ChooseChapter(id), 28f);
                kit.SetButtonColors(button, selected);
                Fit.Label(button, selected);
                y += 76f;
            }

            Fit.SmallText(kit.CreateLabel(body, ModTexts.Get(TextKeys.ChaptersLater), 0f, y, ColumnWidth, 110f, 26f,
                TextAlignmentOptions.MidlineLeft, true));
        }

        private static void BuildCards(WindowView view, CityState state, bool cheated)
        {
            SGModUIResources kit = SGModUIResources._;
            ScrollRect scroll = kit.CreateScrollList(body, ListX, ListTop, ListWidth, BodyHeight - ListTop, out RectTransform list);
            listContent = scroll.content;
            shownChapter = chosen;
            if (cheated && chosen == StarsChapter)
            {
                Fit.MainText(kit.CreateLabel(SGModUIResources.AddRow(list, 80f), ModTexts.Get(TextKeys.ChapterClosed),
                    0f, 0f, ListWidth, 80f, 28f, TextAlignmentOptions.MidlineLeft, true));
            }

            foreach (ChallengeRow row in view.Challenges.Where(r => r.ChapterId == chosen))
            {
                AddCard(list, row, state);
            }
        }

        private static void AddCard(RectTransform list, ChallengeRow row, CityState state)
        {
            SGModUIResources kit = SGModUIResources._;
            RectTransform slot = SGModUIResources.AddRow(list, CardHeight + CardGap);
            RectTransform card = kit.CreatePanel(slot, 0f, 0f, ListWidth, CardHeight);

            Fit.MainText(kit.CreateLabel(card, row.Title, 20f, 12f, 596f, 48f, 36f));
            Fit.SmallText(kit.CreateLabel(card, row.StatusText, 20f, 60f, 904f, 36f, 26f));
            Fit.SmallText(kit.CreateLabel(card, row.Description, 20f, 98f, 904f, 36f, 26f));

            // A value that does not exist yet shows as a dash, never as the fail value.
            string now = row.Value.HasValue ? FormatValue(row.Value.Value) : FollowLines.NoValue;
            if (row.Value.HasValue && row.IsPercent) now = ModTexts.Get(TextKeys.ValuePercent, now);
            Fit.MainText(kit.CreateLabel(card, ModTexts.Get(TextKeys.WindowNow, now), 20f, 138f, 480f, 40f, 28f));
            AddProgress(kit, card, row);

            for (int i = 0; i < row.Tiers.Length; i++) AddTier(kit, card, row.Tiers[i], i);

            if (!string.IsNullOrEmpty(row.MedalNote))
                Fit.SmallText(kit.CreateLabel(card, row.MedalNote, 20f, 374f, 904f, 36f, 26f));

            AddFollowButton(kit, card, row, state);
        }

        private static void AddProgress(SGModUIResources kit, RectTransform card, ChallengeRow row)
        {
            if (!row.NextLevel.HasValue) return;
            TierRow next = row.Tiers[(int)row.NextLevel.Value - 1];
            if (next.Hold <= 1) return;

            float fraction = Mathf.Clamp01(next.Counter / (float)next.Hold);
            RectTransform back = kit.CreatePanel(card, 20f, 182f, 480f, 22f);
            RectTransform fill = kit.CreatePanel(card, 20f, 182f, 480f * fraction, 22f);
            SetColor(back, Bar);
            SetColor(fill, BarFill);
            if (!string.IsNullOrEmpty(row.ProgressText))
                Fit.SmallText(kit.CreateLabel(card, row.ProgressText, 520f, 174f, 384f, 40f, 28f));
        }

        private static void AddTier(SGModUIResources kit, RectTransform card, TierRow tier, int index)
        {
            float x = 20f + index * TileWidth;
            Image picture = kit.CreateImage(card, Pictures.For(tier.Level), x, 222f, 96f, 96f);
            picture.color = PictureColor(tier.Status);

            string requirement;
            string status;
            if (tier.IsComeback)
            {
                // 1.7: a comeback tier says its time limit; its third line is only "won" (no crisis may be running).
                requirement = tier.Within.HasValue
                    ? ModTexts.Get(TextKeys.TierWithin, tier.Within.Value)
                    : ModTexts.Get(TextKeys.TierAnyTime);
                if (tier.Status == TierStatus.Won) status = StatusName(tier.Status);
                else if (tier.Status == TierStatus.YearPassed) status = ModTexts.Get(TextKeys.TierTooLate);
                else status = string.Empty;
            }
            else
            {
                if (tier.GoalOfEach) requirement = ModTexts.Get(TextKeys.TierEach, (int)tier.Goal);
                else requirement = tier.BeforeYear.HasValue
                    ? ModTexts.Get(TextKeys.TierBefore, tier.BeforeYear.Value)
                    : ModTexts.Get(TextKeys.TierAnyYear);
                if (tier.Hold > 1) requirement += "\n" + ModTexts.Get(TextKeys.TierMonths, tier.Hold);
                status = StatusName(tier.Status);
            }
            string text = NoticeText.LevelName(tier.Level) + "\n" + requirement + (status.Length > 0 ? "\n" + status : string.Empty);

            TMP_Text label = kit.CreateLabel(card, text, x + 104f, 222f, TileWidth - 116f, 140f, 26f,
                TextAlignmentOptions.MidlineLeft, true);
            if (tier.Status == TierStatus.Won) Fit.MainText(label);
            else Fit.SmallText(label);
        }

        /// <summary>A followed ferry challenge that is hidden now (no City Transit), or null.</summary>
        private static string HiddenFollow(CityState state)
        {
            // 1.7: the ferry chapter is hidden without City Transit; "rebuilt" is hidden without Fire Department.
            bool ferryHidden = !TransitReader.Present();
            bool rebuiltHidden = !LotReader.Present();
            return state.Followed.FirstOrDefault(id =>
            {
                ChallengeDefinition def = CityChallengesMod.Catalog.Find(id);
                if (def == null) return false;
                if (ferryHidden && def.Chapter == TransitRules.Chapter) return true;
                return rebuiltHidden && def.Metric == Metric.RebuiltLots;
            });
        }

        private static void AddFollowButton(SGModUIResources kit, RectTransform card, ChallengeRow row, CityState state)
        {
            bool followed = state.Followed.Contains(row.Id);
            bool canFollow = followed || state.Followed.Count < CityState.MaxFollowed || HiddenFollow(state) != null;
            string id = row.Id;
            Button button = Fit.Label(kit.CreateButton(card, ModTexts.Get(followed ? TextKeys.FollowRemove : TextKeys.FollowAdd),
                630f, 8f, 280f, 48f, () => ToggleFollow(id), 26f));
            button.interactable = canFollow;
        }

        private static void ChooseChapter(string id)
        {
            chosen = id;
            Rebuild();
        }

        private static void ToggleFollow(string id)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.Run == null) return;
            CityState state = runner.Run.State;
            if (state.Followed.Contains(id)) state.Unfollow(id);
            else
            {
                string hidden = state.Followed.Count >= CityState.MaxFollowed ? HiddenFollow(state) : null;
                if (hidden != null) state.Unfollow(hidden);
                state.Follow(id);
            }
            FollowPanel.Refresh();
            Rebuild();
        }

        /// <summary>Won: full colour. In progress: faded. Year passed: grey. The number of stars tells them apart too.</summary>
        private static Color PictureColor(TierStatus status)
        {
            switch (status)
            {
                case TierStatus.Won: return Color.white;
                case TierStatus.InProgress: return new Color(1f, 1f, 1f, 0.35f);
                default: return new Color(0.45f, 0.45f, 0.45f, 0.6f);
            }
        }

        private static string StatusName(TierStatus status)
        {
            switch (status)
            {
                case TierStatus.Won: return ModTexts.Get(TextKeys.TierWon);
                case TierStatus.InProgress: return ModTexts.Get(TextKeys.TierInProgress);
                default: return ModTexts.Get(TextKeys.TierYearPassed);
            }
        }

        private static string FormatValue(double value)
        {
            return System.Math.Abs(value) >= 100 ? value.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)
                : value.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
        }

        private static void SetColor(RectTransform panel, Color color)
        {
            Image image = panel.GetComponent<Image>();
            if (image != null) image.color = color;
        }

        private static void ClearChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }
    }
}
