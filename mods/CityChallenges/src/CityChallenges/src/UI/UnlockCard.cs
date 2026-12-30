using System;
using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CityChallenges.UI
{
    /// <summary>
    /// The unlock card (1.7): a monument or landmark that can be built now, with its picture, benefit and price.
    /// One card at a time, in queue order. It waits while the city is not on screen, a tool of the game runs or a
    /// window of the mod is open, and goes when the wonder can no longer be built. The queue is not saved: after a
    /// load only the marks stay. The rules are in the monthly step and in the runner; this class only draws them.
    /// Places and sizes are those of the approved mock (1.7).
    /// </summary>
    internal static class UnlockCard
    {
        private const float CardWidth = 1000f;
        private const float CardHeight = 1010f;
        private const float CardRight = 190f;
        private const float CardTop = 250f;

        private const float Pad = 44f;
        private const float RightEdge = 956f;
        private const float PictureWidth = 912f;
        private const float PictureHeight = 513f;

        private const float ModNameTop = 28f;
        private const float TitleTop = 28f;
        private const float PictureTop = 92f;
        private const float NameTop = 618f;
        private const float NameWidth = 640f;
        private const float KindTop = 640f;
        private const float KindWidth = 270f;
        private const float BenefitTop = 704f;
        private const float BenefitHeight = 92f;
        private const float PriceTop = 800f;
        private const float PriceHeight = 44f;
        private const float ButtonsTop = 890f;
        private const float ButtonHeight = 72f;
        private const float LaterWidth = 296f;
        private const float BuildWidth = 560f;

        private static readonly Color Gold = new Color(0.95f, 0.78f, 0.35f);
        private static readonly Color Grey = new Color(0.7f, 0.7f, 0.7f);

        private static readonly List<string> queue = new List<string>();
        private static RectTransform holder;
        private static RectTransform panel;
        private static Sprite picture;
        private static string shownId;
        private static bool broken;

        /// <summary>A wonder that got its card in this month. An id already in the queue is not added twice.</summary>
        internal static void Enqueue(string id)
        {
            if (!string.IsNullOrEmpty(id) && !queue.Contains(id)) queue.Add(id);
        }

        /// <summary>
        /// The monthly step calls this after the window refresh: the card is drawn again with the new price and balance
        /// at the next frame.
        /// </summary>
        internal static void Refresh()
        {
            Hide();
        }

        /// <summary>Each frame: shows the first due card when the city is on screen; hides the card while it cannot show.</summary>
        internal static void Tick()
        {
            if (broken) return;
            try
            {
                ChallengeRunner runner = ChallengeRunner.Current;
                if (!WelcomeGuide.CityOnScreen() || SGModAPI.ToolRunning || InsideView.IsOpen)
                {
                    Hide();
                    return;
                }
                if (panel != null)
                {
                    // A card whose wonder was built or is no longer possible goes at once.
                    if (runner == null || !runner.UnlockDue(shownId))
                    {
                        queue.Remove(shownId);
                        Hide();
                    }
                    return;
                }
                string next = NextDue(runner);
                if (next != null) Show(next);
            }
            catch (Exception error)
            {
                // The card stops for this session; the rest of the mod goes on. A half card does not stay on screen.
                Hide();
                broken = true;
                ModLog.Error("Unlock card", error);
            }
        }

        /// <summary>The scene unloads: the card and the queue go.</summary>
        internal static void Forget()
        {
            Hide();
            queue.Clear();
            broken = false;
        }

        /// <summary>The first queued wonder that can still be built. The others that cannot are taken out of the queue.</summary>
        private static string NextDue(ChallengeRunner runner)
        {
            if (runner == null) return null;
            for (int i = 0; i < queue.Count; i++)
            {
                if (runner.UnlockDue(queue[i])) return queue[i];
                queue.RemoveAt(i);
                i--;
            }
            return null;
        }

        private static void Show(string id)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            WonderCard card = runner == null ? null : runner.UnlockCardOf(id);
            SGModUIResources kit = SGModUIResources._;
            if (kit == null || kit.parent == null) return;

            // A full screen holder under the game's parent, so the card can sit at the right side.
            var go = new GameObject("City Challenges unlock holder", typeof(RectTransform));
            holder = (RectTransform)go.transform;
            holder.SetParent(kit.parent, false);
            holder.anchorMin = Vector2.zero;
            holder.anchorMax = Vector2.one;
            holder.offsetMin = Vector2.zero;
            holder.offsetMax = Vector2.zero;

            var parentRect = kit.parent as RectTransform;
            float screen = parentRect != null ? parentRect.rect.width : 1920f;
            float x = screen - CardWidth - CardRight;
            panel = kit.CreatePanel(holder, x, CardTop, CardWidth, CardHeight);
            panel.name = "City Challenges unlock card";
            shownId = id;

            // The mod name is not translated; the card title says the level of the new wonder.
            TMP_Text modName = kit.CreateLabel(panel, "City Challenges", Pad, ModNameTop, 400f, 40f, 32f);
            modName.color = Grey;

            int level = card != null ? card.Level : 0;
            TMP_Text title = kit.CreateLabel(panel, level > 0 ? ModTexts.Get(TextKeys.UnlockTitle, level) : ModTexts.Get(TextKeys.UnlockNew), RightEdge - 600f, TitleTop, 600f, 48f, 32f,
                TextAlignmentOptions.MidlineRight);
            Fit.MainText(title);
            title.color = Gold;

            picture = Pictures.Unlock(id);
            if (picture != null) kit.CreateImage(panel, picture, Pad, PictureTop, PictureWidth, PictureHeight);

            if (card != null)
            {
                Fit.MainText(kit.CreateLabel(panel, card.Name, Pad, NameTop, NameWidth, 64f, 56f));
                if (!string.IsNullOrEmpty(card.KindText))
                {
                    Fit.SmallText(kit.CreateLabel(panel, card.KindText, RightEdge - KindWidth, KindTop, KindWidth, 40f, 34f,
                        TextAlignmentOptions.MidlineRight));
                }
                // The benefit of every kind is one text (UnlockText): a monument gets its income line only.
                if (!string.IsNullOrEmpty(card.UnlockText))
                {
                    Fit.SmallText(kit.CreateLabel(panel, card.UnlockText, Pad, BenefitTop, PictureWidth, BenefitHeight, 36f,
                        TextAlignmentOptions.TopLeft, true));
                }
                // Not enough money: the price line says how much is needed, in place of the price.
                string priceLine = card.Status == WonderStatus.NoMoney ? card.StatusText : card.PriceText;
                if (!string.IsNullOrEmpty(priceLine))
                {
                    TMP_Text price = kit.CreateLabel(panel, priceLine, Pad, PriceTop, PictureWidth, PriceHeight, 34f);
                    price.color = Grey;
                }
            }

            string build = id;
            Button buildButton = kit.CreateButton(panel, ModTexts.Get(TextKeys.UnlockBuild), RightEdge - BuildWidth, ButtonsTop, BuildWidth, ButtonHeight,
                () => BuildNow(build), 30f);
            kit.SetButtonColors(buildButton, true);
            Fit.Label(buildButton, true);
            buildButton.interactable = card != null && card.BuildEnabled;

            string later = id;
            Button laterButton = kit.CreateButton(panel, ModTexts.Get(TextKeys.UnlockLater), Pad, ButtonsTop, LaterWidth, ButtonHeight,
                () => Dismiss(later), 30f);
            kit.SetButtonColors(laterButton, false);
            Fit.Label(laterButton);
        }

        /// <summary>"Build now": the same tool as the Monuments window. The card goes; the tool runs on its own.</summary>
        private static void BuildNow(string id)
        {
            ModLog.Try("Unlock card build", () =>
            {
                InsideView.CloseIfOpen();
                WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
                if (def != null && def.IsReal) LandmarkTool.Choose(id);
                else WonderTool.Build(id);
            });
            Dismiss(id);
        }

        /// <summary>"Later": the card closes. The wonder stays in the list of new ones, so its mark stays.</summary>
        private static void Dismiss(string id)
        {
            queue.Remove(id);
            if (shownId == id) Hide();
        }

        private static void Hide()
        {
            if (holder != null) Object.Destroy(holder.gameObject);
            // The texture is made for this card only: it goes with the sprite (about 1.8 MB each time).
            if (picture != null)
            {
                if (picture.texture != null) Object.Destroy(picture.texture);
                Object.Destroy(picture);
            }
            holder = null;
            panel = null;
            picture = null;
            shownId = null;
        }
    }
}
