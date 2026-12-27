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
        private const float CardHeight = 242f;
        private const float CardGap = 12f;
        private const float KindWidth = 250f; // the "Monument" or "World wonder" label at the right of the name row
        private const float CardWidth = 1060f; // leaves room for the scroll bar
        private const float Margin = 20f;
        private const float PictureWidth = 336f;
        private const float PictureHeight = 189f;
        private const float ButtonWidth = 260f;
        private const float ButtonHeight = 44f;
        private const float ButtonGap = 12f;
        private const float ButtonTop = 186f; // the price row

        private static RectTransform root;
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
            openAt = WondersView.ScrollTop(WondersView.ShownIndex(cards), cards.Count, CardHeight + CardGap, BodyHeight);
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
            ScrollRect scroll = SGModUIResources._.CreateScrollList(body, 0f, 0f, BodyWidth, BodyHeight, out RectTransform list);
            listContent = scroll.content;
            foreach (WonderCard card in cards) AddCard(list, card);

            if (scrollAt.HasValue)
            {
                Canvas.ForceUpdateCanvases();
                listContent.anchoredPosition = scrollAt.Value;
            }
            Fit.Readable(root);
        }

        /// <summary>One card. The picture is at the left; without a picture file the texts use its place.</summary>
        private static void AddCard(RectTransform list, WonderCard card)
        {
            SGModUIResources kit = SGModUIResources._;
            RectTransform slot = SGModUIResources.AddRow(list, CardHeight + CardGap);
            RectTransform panel = kit.CreatePanel(slot, 0f, 0f, CardWidth, CardHeight);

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
                Fit.SmallText(kit.CreateLabel(panel, card.StatusText, x, 64f, width, 40f, 28f));
            Fit.SmallText(kit.CreateLabel(panel, card.EffectText, x, 108f, width, 80f, 26f, TextAlignmentOptions.MidlineLeft, true));
            float priceWidth = width;
            float right = CardWidth - Margin;
            string id = card.Id;
            if (card.Status == WonderStatus.Building || card.Status == WonderStatus.Complete)
            {
                Fit.Label(kit.CreateButton(panel, ModTexts.Get(TextKeys.WonderMove), right - ButtonWidth, ButtonTop, ButtonWidth, ButtonHeight,
                    () => ModLog.Try("Wonder move", () => WonderTool.Move(id)), 26f));
                Fit.Label(kit.CreateButton(panel, ModTexts.Get(TextKeys.WonderShow), right - 2 * ButtonWidth - ButtonGap, ButtonTop,
                    ButtonWidth, ButtonHeight, () => ModLog.Try("Wonder show", () => ShowMonument(id)), 26f));
                priceWidth = width - 2 * ButtonWidth - ButtonGap - Margin;
            }
            else
            {
                Button choose = Fit.Label(kit.CreateButton(panel, ModTexts.Get(TextKeys.WonderChoosePlace), right - ButtonWidth, ButtonTop,
                    ButtonWidth, ButtonHeight, () => ModLog.Try("Wonder build", () => WonderTool.Build(id)), 26f));
                choose.interactable = card.Status == WonderStatus.Ready;
                priceWidth = width - ButtonWidth - Margin;
            }
            if (!string.IsNullOrEmpty(card.PriceText))
                Fit.SmallText(kit.CreateLabel(panel, card.PriceText, x, 190f, priceWidth, 36f, 26f));
        }

        /// <summary>Show: the window closes, and the camera looks at the monument from a distance that fits its size.</summary>
        private static void ShowMonument(string id)
        {
            PropEntry entry;
            MonumentModel row = MonumentModel.Find(id);
            if (row == null || !WonderSlabs.TryFind(id, out entry) || entry.go == null) return;

            Close();
            PathWindow.CloseIfOpen();
            ChallengeWindow.CloseIfOpen();
            Metropolis_Camera camera = Metropolis_Camera._;
            // The game keeps the look-at point at this height over the ground, so start there.
            Vector3 at = entry.go.transform.position + Vector3.up * camera.cameraRadius;
            float width = Mathf.Max(row.MaxX - row.MinX, row.MaxZ - row.MinZ);
            float fieldOfView = ShowView.FieldOfView(Metropolis_Camera.cam != null ? Metropolis_Camera.cam.projectionMatrix.m11 : 0f);
            float distance = ShowView.Distance(row.Height, width, camera.cameraRadius, fieldOfView, ShowView.TiltDegrees);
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
