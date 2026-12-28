using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityChallenges.UI
{
    /// <summary>
    /// The wonder window: one card for each wonder of the catalog, with its name, state, effect and price.
    /// The texts are in WondersView (Core); this class only draws the cards it gives.
    /// The buttons: choose a place (a card that is ready), show and move (a monument in the city). Show moves the camera to it.
    /// </summary>
    internal static class WonderWindow
    {
        private const float WindowWidth = 1200f;
        private const float WindowHeight = 1000f;
        private const float BodyWidth = 1104f;
        private const float BodyHeight = 832f; // the window without its frame (168)
        private const float CardGap = 12f;
        private const float KindWidth = 250f; // the "Monument" or "World wonder" label at the right of the name row
        private const float CardWidth = 1060f; // leaves room for the scroll bar
        private const float Margin = 20f;
        private const float PictureWidth = 336f;
        private const float PictureHeight = 189f;
        private const float ButtonHeight = 44f;
        private const float ButtonGap = 12f;
        private const float ButtonTop = 186f; // the price row
        private const float IncomeLine = 40f; // the line of last month's income, above the list, when there is one

        private static RectTransform root;

        /// <summary>The landmark whose "Back to normal" was pressed once. Cleared by any other press and by the close.</summary>
        private static string pendingBack;
        private static RectTransform body;

        /// <summary>The scroll content of the card list. Null before the first build.</summary>
        private static RectTransform listContent;

        /// <summary>The list position to use at the first build after the window opens. Null after that.</summary>
        private static float? openAt;

        /// <summary>True while the window is on screen.</summary>
        internal static bool IsOpen
        {
            get { return root != null; }
        }

        /// <summary>The "Monuments" button: open when closed, close when open.</summary>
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

        /// <summary>Called when the wonders change and when the language changes. Rebuilds the window only when it is open.</summary>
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
        }

        private static void Open()
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.PathState == null || CityChallengesMod.Wonders == null) return;

            root = SGModUIResources._.CreateWindow(ModTexts.Get(TextKeys.WonderTitle), WindowWidth, WindowHeight,
                out RectTransform content, OnClosed);
            body = SGModUIResources.CreateContainer(content, "Wonders", 0f, 0f, BodyWidth, BodyHeight);
            WindowFront.Attach(root);
            List<WonderCard> cards = runner.WonderCards();
            openAt = WondersView.ScrollTopFor(cards, WondersView.ShownIndex(cards), CardGap, ListHeight(runner.PathState));
            Rebuild();
        }

        private static void Close()
        {
            SGModUIResources.CloseWindow(root.gameObject, OnClosed);
        }

        /// <summary>Called by the game's close button, by Escape, or by our own Close.</summary>
        private static void OnClosed()
        {
            pendingBack = null;
            root = null;
            body = null;
            listContent = null;
        }

        private static void Rebuild()
        {
            if (!IsOpen) return;
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.PathState == null)
            {
                Close();
                return;
            }

            // The list keeps its scroll position at a monthly refresh.
            Vector2? scrollAt = listContent != null ? (Vector2?)listContent.anchoredPosition : null;
            if (openAt.HasValue)
            {
                // The first build after Open starts at the card that the medal window names.
                scrollAt = new Vector2(0f, openAt.Value);
                openAt = null;
            }

            ClearChildren(body);
            List<WonderCard> cards = runner.WonderCards();
            float top = IncomeLineHeight(runner.PathState);
            if (top > 0f)
            {
                // Last month's income from the monuments: one line above the list.
                double income = runner.PathState.LastMonuments;
                Fit.SmallText(SGModUIResources._.CreateLabel(body, ModTexts.Get(TextKeys.WonderLastIncome, WonderMoney.Text(income)),
                    Margin, 0f, BodyWidth - 2 * Margin, top, 26f));
            }
            ScrollRect scroll = SGModUIResources._.CreateScrollList(body, 0f, top, BodyWidth, ListHeight(runner.PathState), out RectTransform list);
            listContent = scroll.content;
            foreach (WonderCard card in cards) AddCard(list, card);

            if (scrollAt.HasValue)
            {
                Canvas.ForceUpdateCanvases();
                listContent.anchoredPosition = scrollAt.Value;
            }
            Fit.Readable(root);
        }

        /// <summary>The height of the income line: 40 units when the monuments paid last month, else none.</summary>
        private static float IncomeLineHeight(RewardsState state)
        {
            return state != null && state.LastMonuments > 0 ? IncomeLine : 0f;
        }

        /// <summary>The height of the card list: the body without the income line above it.</summary>
        private static float ListHeight(RewardsState state)
        {
            return BodyHeight - IncomeLineHeight(state);
        }

        /// <summary>One card. The picture is at the left; without a picture file the texts use its place.</summary>
        private static void AddCard(RectTransform list, WonderCard card)
        {
            SGModUIResources kit = SGModUIResources._;
            float height = card.Height;
            RectTransform slot = SGModUIResources.AddRow(list, height + CardGap);
            RectTransform panel = kit.CreatePanel(slot, 0f, 0f, CardWidth, height);
            CardLayout layout = WondersView.LayoutOf(card);

            float x = Margin;
            Sprite picture = Pictures.Wonder(card.Id);
            if (picture != null)
            {
                kit.CreateImage(panel, picture, Margin, Margin, PictureWidth, PictureHeight);
                x += PictureWidth + Margin;
            }
            float width = CardWidth - x - Margin;

            Fit.MainText(kit.CreateLabel(panel, card.Name, x, 12f, width - KindWidth, 48f, 36f));
            Fit.SmallText(kit.CreateLabel(panel, card.KindText, x + width - KindWidth, 16f, KindWidth, 40f, 26f,
                TextAlignmentOptions.MidlineRight));
            if (!string.IsNullOrEmpty(card.StatusText))
            {
                // A real landmark's status has room for two lines: it wraps.
                if (card.Height == WondersView.LandmarkCardHeight)
                    Fit.SmallText(kit.CreateLabel(panel, card.StatusText, x, layout.StatusTop, width, layout.StatusHeight, 28f,
                        TextAlignmentOptions.MidlineLeft, true));
                else
                    Fit.SmallText(kit.CreateLabel(panel, card.StatusText, x, layout.StatusTop, width, layout.StatusHeight, 28f));
            }
            Fit.SmallText(kit.CreateLabel(panel, card.EffectText, x, layout.EffectTop, width, layout.EffectHeight, 26f, TextAlignmentOptions.MidlineLeft, true));

            string id = card.Id;
            bool real = IsReal(id);
            // The buttons come from the card, in the order of WondersView.ButtonOrder: the first one is at the right edge.
            var buttons = new List<(string Kind, string Label, UnityEngine.Events.UnityAction Press)>();
            foreach (string kind in WondersView.ButtonOrder(card))
            {
                switch (kind)
                {
                    case "build":
                        buttons.Add(("build", card.BuildButton, () => Press(() =>
                        {
                            if (real) LandmarkTool.Choose(id);
                            else WonderTool.Build(id);
                        })));
                        break;
                    case "back":
                        string back = pendingBack == id ? ModTexts.Get(TextKeys.LandmarkBackConfirm) : card.BackButton;
                        buttons.Add(("back", back, () => BackPressed(id)));
                        break;
                    case "move":
                        buttons.Add(("move", card.MoveButton, () => Press(() => WonderTool.Move(id))));
                        break;
                    case "show":
                        buttons.Add(("show", card.ShowButton, () => Press(() => ShowMonument(id))));
                        break;
                }
            }

            // Each button has its own width (WondersView.ButtonWidth). The row is placed from the right edge with the real widths.
            var kinds = new List<string>();
            foreach (var b in buttons) kinds.Add(b.Kind);
            float right = CardWidth - Margin;
            for (int i = 0; i < buttons.Count; i++)
            {
                float buttonWidth = WondersView.ButtonWidth(buttons[i].Kind);
                float left = right - buttonWidth;
                Button button = Fit.Label(kit.CreateButton(panel, buttons[i].Label, left, layout.ButtonTop, buttonWidth, ButtonHeight,
                    buttons[i].Press, 26f));
                if (card.BuildButton != null && i == 0) button.interactable = card.BuildEnabled;
                right = left - ButtonGap;
            }
            float priceWidth = width;
            if (buttons.Count > 0) priceWidth = width - WondersView.RowWidth(kinds, ButtonGap) - Margin;
            if (!string.IsNullOrEmpty(card.PriceText))
                Fit.SmallText(kit.CreateLabel(panel, card.PriceText, x, layout.PriceTop, priceWidth, 36f, 26f));
        }

        /// <summary>The monument of this id is a real landmark (its building is chosen in the city).</summary>
        private static bool IsReal(string id)
        {
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            return def != null && def.IsReal;
        }

        /// <summary>Runs a button's action. Any button other than "Back to normal" cancels a pending confirm.</summary>
        private static void Press(System.Action action)
        {
            pendingBack = null;
            ModLog.Try("Wonder button", action);
        }

        /// <summary>"Back to normal": the first press asks for a confirm, the second one gives the lot back.</summary>
        private static void BackPressed(string id)
        {
            if (pendingBack != id)
            {
                pendingBack = id;
                Rebuild();
                return;
            }
            pendingBack = null;
            ModLog.Try("Landmark back", () => LandmarkTool.Back(id));
        }

        /// <summary>Show: the window closes, and the camera looks at the monument from a distance that fits its size.</summary>
        private static void ShowMonument(string id)
        {
            MonumentModel row = MonumentModel.Find(id);
            if (row == null) return;
            GameObject holder;
            float scale = 1f;
            if (IsReal(id))
            {
                holder = Landmarks.HolderOf(id);
                if (holder != null) scale = holder.transform.localScale.x;
            }
            else
            {
                PropEntry entry;
                holder = WonderSlabs.TryFind(id, out entry) ? entry.go : null;
            }
            if (holder == null) return;

            Close();
            PathWindow.CloseIfOpen();
            ChallengeWindow.CloseIfOpen();
            LookAt(holder.transform.position, row.Height * scale, Mathf.Max(row.MaxX - row.MinX, row.MaxZ - row.MinZ) * scale);
        }

        /// <summary>
        /// The camera looks at a monument: its ground point, the height of the model and its width (both already scaled).
        /// Used by Show and by the landmark tool when it picks a lot.
        /// </summary>
        internal static void LookAt(Vector3 ground, float modelHeight, float width)
        {
            Metropolis_Camera camera = Metropolis_Camera._;
            if (camera == null) return;
            // The game keeps the look-at point at this height over the ground, so start there.
            Vector3 at = ground + Vector3.up * camera.cameraRadius;
            float fieldOfView = ShowView.FieldOfView(Metropolis_Camera.cam != null ? Metropolis_Camera.cam.projectionMatrix.m11 : 0f);
            float distance = ShowView.Distance(modelHeight, width, camera.cameraRadius, fieldOfView, ShowView.TiltDegrees);
            camera.RestoreSavedState(at, at, distance, distance, camera.DesiredRotation, ShowView.TiltDegrees);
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
