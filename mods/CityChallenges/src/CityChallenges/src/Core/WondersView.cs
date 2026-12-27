using System;
using System.Collections.Generic;
using CityChallenges.Logic;

namespace CityChallenges.Core
{
    /// <summary>One card of the wonder window: the texts and buttons of one wonder.</summary>
    public sealed class WonderCard
    {
        public string Id { get; set; }
        public string Name { get; set; }

        /// <summary>"Monument" or "World wonder": shown at the right of the name row.</summary>
        public string KindText { get; set; }

        /// <summary>The mayor level that unlocks the wonder. The medal window's line uses it to pick the card.</summary>
        public int Level { get; set; }

        /// <summary>The state of the wonder. The medal window's line uses it to pick the card.</summary>
        public WonderStatus Status { get; set; }

        /// <summary>The state text. Empty when the state is not known.</summary>
        public string StatusText { get; set; }

        /// <summary>What the wonder does: the effect text.</summary>
        public string EffectText { get; set; }

        /// <summary>The price text. Null when the price is not shown (building and complete).</summary>
        public string PriceText { get; set; }

        /// <summary>The build button text. Null when the card has no build button.</summary>
        public string BuildButton { get; set; }

        public bool BuildEnabled { get; set; }

        /// <summary>The show button text. Null when the card has none.</summary>
        public string ShowButton { get; set; }

        /// <summary>The move button text. Null when the card has none.</summary>
        public string MoveButton { get; set; }
    }

    /// <summary>
    /// The texts of the wonder window and of the medal window's wonder line. Pure code: no Unity types.
    /// </summary>
    public static class WondersView
    {
        /// <summary>One card for each wonder of the catalog. No cards for an unreadable state or no catalog.</summary>
        public static List<WonderCard> Cards(RewardsState state, WonderCatalog catalog, int medalLevel,
            Func<string, WonderFacts> factsOf, TextTable texts, Func<double, string> money)
        {
            if (texts == null) throw new ArgumentNullException("texts");
            var cards = new List<WonderCard>();
            if (state == null || !state.Usable || catalog == null) return cards;

            foreach (WonderDefinition def in catalog.Wonders)
            {
                WonderFacts facts = factsOf == null ? null : factsOf(def.Id);
                if (facts == null) facts = new WonderFacts();
                cards.Add(CardOf(def, state, medalLevel, facts, texts, money));
            }
            return cards;
        }

        /// <summary>
        /// The line of the medal window: the name and the state of one card. Null for no cards. Without a state text, the name only.
        /// </summary>
        public static string Line(List<WonderCard> cards)
        {
            int index = ShownIndex(cards);
            if (index < 0) return null;

            WonderCard shown = cards[index];
            return string.IsNullOrEmpty(shown.StatusText) ? shown.Name : shown.Name + ": " + shown.StatusText;
        }

        /// <summary>
        /// The index of the card that <see cref="Line"/> uses, by the same rule. -1 for null or no cards.
        /// The window starts its list at this card when it opens.
        /// </summary>
        public static int ShownIndex(List<WonderCard> cards)
        {
            if (cards == null || cards.Count == 0) return -1;

            WonderCard shown = Shown(cards);
            for (int i = 0; i < cards.Count; i++)
            {
                if (ReferenceEquals(cards[i], shown)) return i;
            }
            return -1;
        }

        /// <summary>
        /// The scroll position that puts the card with the index at the top: index times slot, not below 0 and not above
        /// the end of the list. Zero when all cards fit in the view, and for an index of -1.
        /// </summary>
        public static float ScrollTop(int index, int count, float slot, float view)
        {
            float top = index * slot;
            float last = count * slot - view;
            if (top > last) top = last;
            return top < 0f ? 0f : top;
        }

        /// <summary>
        /// The card of the line, by the first rule that finds one: Building; Ready (highest level); NoMoney (highest level);
        /// NeedsPath; Locked (lowest level); NotKnown (first card of the file); else the last card.
        /// </summary>
        private static WonderCard Shown(List<WonderCard> cards)
        {
            return Pick(cards, WonderStatus.Building, true)
                ?? Pick(cards, WonderStatus.Ready, true)
                ?? Pick(cards, WonderStatus.NoMoney, true)
                ?? Pick(cards, WonderStatus.NeedsPath, true)
                ?? Pick(cards, WonderStatus.Locked, false)
                ?? First(cards, WonderStatus.NotKnown)
                ?? cards[cards.Count - 1];
        }

        /// <summary>The first card of the file with a status. Null when none.</summary>
        private static WonderCard First(List<WonderCard> cards, WonderStatus status)
        {
            foreach (WonderCard card in cards)
            {
                if (card.Status == status) return card;
            }
            return null;
        }

        /// <summary>The card with a status: the highest level (or the lowest), the first one of a tie. Null when none.</summary>
        private static WonderCard Pick(List<WonderCard> cards, WonderStatus status, bool highest)
        {
            WonderCard found = null;
            foreach (WonderCard card in cards)
            {
                if (card.Status != status) continue;
                if (found == null || (highest ? card.Level > found.Level : card.Level < found.Level)) found = card;
            }
            return found;
        }

        private static WonderCard CardOf(WonderDefinition def, RewardsState state, int medalLevel, WonderFacts facts, TextTable texts, Func<double, string> money)
        {
            WonderStatus status = WonderRules.StatusOf(def, state, medalLevel, facts);
            WonderRecord record = WonderRules.Find(state, def.Id);
            double price = WonderRules.Price(def, facts.TaxIncome);

            var card = new WonderCard
            {
                Id = def.Id,
                Name = texts.Get(TextKeys.WonderName(def.Id)),
                KindText = texts.Get(def.IsMonument ? TextKeys.MonumentKind : TextKeys.WonderKind),
                Level = def.Level,
                Status = status,
                EffectText = texts.Get(def.IsMonument ? TextKeys.MonumentEffect : TextKeys.WonderEffect),
                StatusText = string.Empty
            };

            switch (status)
            {
                case WonderStatus.Locked:
                    card.StatusText = texts.Get(TextKeys.WonderLocked, def.Level);
                    SetBuild(card, texts, false, price, money);
                    break;
                case WonderStatus.NeedsPath:
                    card.StatusText = texts.Get(TextKeys.WonderNeedsPath);
                    SetBuild(card, texts, false, price, money);
                    break;
                case WonderStatus.NotKnown:
                    SetBuild(card, texts, false, price, money);
                    break;
                case WonderStatus.NoMoney:
                    card.StatusText = texts.Get(TextKeys.WonderNoMoney, money(price));
                    SetBuild(card, texts, false, price, money);
                    break;
                case WonderStatus.Ready:
                    card.StatusText = texts.Get(TextKeys.WonderReady);
                    SetBuild(card, texts, true, price, money);
                    break;
                case WonderStatus.Building:
                    card.StatusText = texts.Get(TextKeys.WonderBuilding, WonderRules.MonthsLeft(def, record, facts.Month));
                    SetShowMove(card, texts);
                    break;
                case WonderStatus.Complete:
                    card.StatusText = texts.Get(def.IsMonument ? TextKeys.MonumentComplete : TextKeys.WonderComplete);
                    SetShowMove(card, texts);
                    break;
            }
            return card;
        }

        private static void SetBuild(WonderCard card, TextTable texts, bool enabled, double price, Func<double, string> money)
        {
            card.PriceText = PriceText(price, texts, money);
            card.BuildButton = texts.Get(TextKeys.WonderChoosePlace);
            card.BuildEnabled = enabled;
        }

        private static void SetShowMove(WonderCard card, TextTable texts)
        {
            card.ShowButton = texts.Get(TextKeys.WonderShow);
            card.MoveButton = texts.Get(TextKeys.WonderMove);
        }

        private static string PriceText(double price, TextTable texts, Func<double, string> money)
        {
            if (double.IsNaN(price)) return FollowLines.NoValue;
            return texts.Get(TextKeys.WonderPrice, money(price));
        }
    }
}
