using System;
using System.Collections.Generic;
using System.Globalization;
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

        /// <summary>The one line of the unlock card (1.7): the benefit, with its values filled in.</summary>
        public string UnlockText { get; set; }

        /// <summary>The price text. Null when the price is not shown (building and complete).</summary>
        public string PriceText { get; set; }

        /// <summary>The build button text. Null when the card has no build button.</summary>
        public string BuildButton { get; set; }

        public bool BuildEnabled { get; set; }

        /// <summary>The show button text. Null when the card has none.</summary>
        public string ShowButton { get; set; }

        /// <summary>The "Look inside" button text. Null when the card has none (only a complete monument with an inside view).</summary>
        public string InsideButton { get; set; }

        /// <summary>The back button of a real landmark ("Back to normal" or its confirm text). Null for the others.</summary>
        public string BackButton { get; set; }

        /// <summary>The move button text. Null when the card has none.</summary>
        public string MoveButton { get; set; }

        /// <summary>The height of the card: a slab card, or a real landmark card with its longer texts.</summary>
        public float Height { get; set; } = WondersView.SlabCardHeight;
    }

    /// <summary>Where the parts of a card stand, in units from the top of the card.</summary>
    public struct CardLayout
    {
        public float StatusTop, StatusHeight, EffectTop, EffectHeight, ButtonTop, PriceTop;
    }

    /// <summary>
    /// The texts of the wonder window and of the medal window's wonder line. Pure code: no Unity types.
    /// </summary>
    public static class WondersView
    {
        /// <summary>The height of a card of a slab monument.</summary>
        public const float SlabCardHeight = 242f;

        /// <summary>
        /// The height of a card of a real landmark, and of a monument that needs a large site (its texts take more lines).
        /// The height does not change between the states of one card.
        /// </summary>
        public const float LandmarkCardHeight = 322f;

        /// <summary>
        /// Where the parts of a card stand. A real landmark has three more lines for its texts; the buttons and the price move down with them.
        /// </summary>
        public static CardLayout LayoutOf(WonderCard card)
        {
            if (card != null && card.Height == LandmarkCardHeight)
            {
                return new CardLayout { StatusTop = 64f, StatusHeight = 68f, EffectTop = 136f, EffectHeight = 124f, ButtonTop = 266f, PriceTop = 270f };
            }
            return new CardLayout { StatusTop = 64f, StatusHeight = 40f, EffectTop = 108f, EffectHeight = 80f, ButtonTop = 186f, PriceTop = 190f };
        }

        /// <summary>
        /// The buttons of a card, from the right: the first one is at the right edge. A real landmark: Back, then Show.
        /// A slab: Move, then Show, then Look inside (the leftmost). A card to build: Build alone. Only the buttons that the card has.
        /// </summary>
        public static List<string> ButtonOrder(WonderCard card)
        {
            var order = new List<string>();
            if (card == null) return order;
            if (card.BuildButton != null) order.Add("build");
            if (card.BackButton != null) order.Add("back");
            if (card.MoveButton != null) order.Add("move");
            if (card.ShowButton != null) order.Add("show");
            if (card.InsideButton != null) order.Add("inside");
            return order;
        }

        /// <summary>The width of a button in units: "build" and "back" are wide (long texts), the others are 260.</summary>
        public const float ShortButtonWidth = 260f;
        public const float WideButtonWidth = 420f;

        public static float ButtonWidth(string kind)
        {
            return kind == "build" || kind == "back" ? WideButtonWidth : ShortButtonWidth;
        }

        /// <summary>The width of a row of buttons: the sum of their widths and the gaps between them. Zero for no buttons.</summary>
        public static float RowWidth(IList<string> kinds, float gap)
        {
            if (kinds == null || kinds.Count == 0) return 0f;
            float total = 0f;
            foreach (string kind in kinds) total += ButtonWidth(kind);
            return total + gap * (kinds.Count - 1);
        }

        /// <summary>The scroll position that puts the card with the index at the top, with cards of their own heights.</summary>
        public static float ScrollTopFor(List<WonderCard> cards, int index, float gap, float view)
        {
            if (cards == null || index < 0 || index >= cards.Count) return 0f;
            float top = 0f;
            for (int i = 0; i < index; i++) top += cards[i].Height + gap;
            float total = 0f;
            foreach (WonderCard card in cards) total += card.Height + gap;
            float last = total - view;
            if (top > last) top = last;
            return top < 0f ? 0f : top;
        }
        /// <summary>One card for each wonder of the catalog. No cards for an unreadable state or no catalog.</summary>
        /// <param name="pendingBack">The landmark whose "Back to normal" was pressed once: its button says "Confirm".</param>
        public static List<WonderCard> Cards(RewardsState state, WonderCatalog catalog, int medalLevel,
            Func<string, WonderFacts> factsOf, TextTable texts, Func<double, string> money, string pendingBack = null)
        {
            if (texts == null) throw new ArgumentNullException("texts");
            var cards = new List<WonderCard>();
            if (state == null || !state.Usable || catalog == null) return cards;

            foreach (WonderDefinition def in catalog.Wonders)
            {
                // R1: a landmark that the rule does not show has no card.
                if (!LandmarkRules.Shown(def, state)) continue;
                WonderFacts facts = factsOf == null ? null : factsOf(def.Id);
                if (facts == null) facts = new WonderFacts();
                cards.Add(CardOf(def, state, medalLevel, facts, texts, money, catalog, factsOf, pendingBack));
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
        /// NeedsPath; Closed (highest level); Locked (lowest level); NotKnown (first card of the file); else the last card.
        /// </summary>
        private static WonderCard Shown(List<WonderCard> cards)
        {
            return Pick(cards, WonderStatus.Building, true)
                ?? Pick(cards, WonderStatus.Ready, true)
                ?? Pick(cards, WonderStatus.NoMoney, true)
                ?? Pick(cards, WonderStatus.NeedsPath, true)
                // A closed landmark building comes before a locked wonder: a closed building costs the path benefit.
                ?? Pick(cards, WonderStatus.Closed, true)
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

        private static WonderCard CardOf(WonderDefinition def, RewardsState state, int medalLevel, WonderFacts facts, TextTable texts, Func<double, string> money,
            WonderCatalog catalog, Func<string, WonderFacts> factsOf, string pendingBack)
        {
            WonderStatus status = WonderRules.StatusOf(def, state, medalLevel, facts);
            WonderRecord record = WonderRules.Find(state, def.Id);
            double price = WonderRules.Price(def, facts.TaxIncome);

            if (def.IsLandmark)
            {
                var landmark = new WonderCard
                {
                    Id = def.Id,
                    Name = texts.Get(TextKeys.WonderName(def.Id)),
                    KindText = texts.Get(TextKeys.LandmarkKind),
                    Level = def.Level,
                    Status = status,
                    StatusText = string.Empty,
                    EffectText = LandmarkEffectText(def, state, medalLevel, facts, catalog, factsOf, texts),
                    UnlockText = LandmarkUnlockText(def, state, medalLevel, facts, catalog, factsOf, texts),
                    Height = LandmarkCardHeight
                };
                LandmarkStatus(landmark, def, status, record, facts.Month, price, texts, money, pendingBack);
                return landmark;
            }

            MonumentModel site = SiteOf(def);
            var card = new WonderCard
            {
                Id = def.Id,
                Name = texts.Get(TextKeys.WonderName(def.Id)),
                KindText = texts.Get(def.IsMonument ? TextKeys.MonumentKind : TextKeys.WonderKind),
                Level = def.Level,
                Status = status,
                EffectText = texts.Get(def.IsMonument ? TextKeys.MonumentEffect : TextKeys.WonderEffect)
                    + "\n" + texts.Get(TextKeys.WonderIncome, IncomeText(def.IncomeShare)),
                StatusText = string.Empty,
                UnlockText = texts.Get(TextKeys.WonderIncome, IncomeText(def.IncomeShare)),
                Height = site != null ? LandmarkCardHeight : SlabCardHeight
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
                    card.StatusText = site != null
                        ? texts.Get(TextKeys.WonderReadySite, (int)Math.Round(site.MaxX - site.MinX), (int)Math.Round(site.MaxZ - site.MinZ))
                        : texts.Get(TextKeys.WonderReady);
                    SetBuild(card, texts, true, price, money);
                    break;
                case WonderStatus.Building:
                    card.StatusText = texts.Get(TextKeys.WonderBuilding, WonderRules.MonthsLeft(def, record, facts.Month));
                    SetShowMove(card, texts);
                    break;
                case WonderStatus.Complete:
                    card.StatusText = texts.Get(def.IsMonument || site != null ? TextKeys.MonumentComplete : TextKeys.WonderComplete);
                    SetShowMove(card, texts);
                    if (facts.HasInside)
                    {
                        card.StatusText = texts.Get(TextKeys.WonderCompleteInside);
                        card.InsideButton = texts.Get(TextKeys.WonderLookInside);
                    }
                    break;
            }
            return card;
        }

        /// <summary>The model of a monument that needs a large free site (its ground limit is above zero). Null for the others.</summary>
        private static MonumentModel SiteOf(WonderDefinition def)
        {
            MonumentModel model = MonumentModel.Find(def.Id);
            return model != null && model.GroundLimit > 0f ? model : null;
        }

        /// <summary>
        /// The two lines of a landmark's effect: the path benefit (or the note that another landmark gives it), and the income
        /// (or the note that another landmark gives the income). The level is the city's, at least 6.
        /// </summary>
        /// <summary>The benefit line of the unlock card of a landmark (1.7): the path percent, or the text of the other landmark.</summary>
        private static string LandmarkUnlockText(WonderDefinition def, RewardsState state, int medalLevel, WonderFacts facts,
            WonderCatalog catalog, Func<string, WonderFacts> factsOf, TextTable texts)
        {
            Func<string, WonderPresence> presenceOf = id => FactsOf(factsOf, id).Presence;
            Func<string, LandmarkOpen> openOf = id => FactsOf(factsOf, id).Open;
            int level = Math.Max(6, PathsRules.EffectiveLevel(state, medalLevel));
            int without = PathsRules.PathPercent(def.Path, PathsRules.StepOf(level));
            string pathProvider = LandmarkRules.Provider(state, catalog, facts.Month, presenceOf, openOf, def.Path);
            if (pathProvider != null && pathProvider != def.Id) return texts.Get(TextKeys.LandmarkSecond);
            return texts.Get(TextKeys.UnlockPath, texts.Get(TextKeys.PathName(def.Path)), without + def.PathPoint, without);
        }

        private static string LandmarkEffectText(WonderDefinition def, RewardsState state, int medalLevel, WonderFacts facts,
            WonderCatalog catalog, Func<string, WonderFacts> factsOf, TextTable texts)
        {
            Func<string, WonderPresence> presenceOf = id => FactsOf(factsOf, id).Presence;
            Func<string, LandmarkOpen> openOf = id => FactsOf(factsOf, id).Open;
            int level = Math.Max(6, PathsRules.EffectiveLevel(state, medalLevel));
            int step = PathsRules.StepOf(level);
            int without = PathsRules.PathPercent(def.Path, step);

            string pathProvider = LandmarkRules.Provider(state, catalog, facts.Month, presenceOf, openOf, def.Path);
            string line1 = pathProvider != null && pathProvider != def.Id
                ? texts.Get(TextKeys.LandmarkSecond)
                : texts.Get(def.IsReal ? TextKeys.LandmarkEffectReal : TextKeys.LandmarkEffect,
                    texts.Get(TextKeys.PathName(def.Path)), without + def.PathPoint, without);

            string incomeProvider = LandmarkRules.Provider(state, catalog, facts.Month, presenceOf, openOf, null);
            string line2 = incomeProvider != null && incomeProvider != def.Id
                ? texts.Get(TextKeys.LandmarkIncomeSecond)
                : texts.Get(TextKeys.WonderIncome, IncomeText(def.IncomeShare));
            return line1 + "\n" + line2;
        }

        private static WonderFacts FactsOf(Func<string, WonderFacts> factsOf, string id)
        {
            WonderFacts facts = factsOf == null ? null : factsOf(id);
            return facts ?? new WonderFacts();
        }

        /// <summary>The state text and the buttons of a landmark. A real one builds with "Choose the building"; a slab one with "Choose a place".</summary>
        private static void LandmarkStatus(WonderCard card, WonderDefinition def, WonderStatus status, WonderRecord record, int month, double price,
            TextTable texts, Func<double, string> money, string pendingBack)
        {
            string pathName = texts.Get(TextKeys.PathName(def.Path));
            switch (status)
            {
                case WonderStatus.Locked:
                    card.StatusText = texts.Get(TextKeys.WonderLocked, def.Level);
                    SetLandmarkBuild(card, def, texts, false, price, money);
                    break;
                case WonderStatus.NeedsPath:
                    card.StatusText = texts.Get(TextKeys.WonderNeedsPath);
                    SetLandmarkBuild(card, def, texts, false, price, money);
                    break;
                case WonderStatus.NotKnown:
                    SetLandmarkBuild(card, def, texts, false, price, money);
                    break;
                case WonderStatus.NoMoney:
                    card.StatusText = texts.Get(TextKeys.WonderNoMoney, money(price));
                    SetLandmarkBuild(card, def, texts, false, price, money);
                    break;
                case WonderStatus.Ready:
                    if (def.IsReal)
                    {
                        int x, z;
                        MonumentModel row = MonumentModel.Find(def.Id);
                        LandmarkRules.Needed(row.MaxX - row.MinX, row.MaxZ - row.MinZ, out x, out z);
                        card.StatusText = texts.Get(TextKeys.LandmarkNeedsBuilding, texts.Get(TextKeys.LandmarkBuilding(def.Building)), x, z);
                    }
                    else
                    {
                        card.StatusText = texts.Get(TextKeys.WonderReady);
                    }
                    SetLandmarkBuild(card, def, texts, true, price, money);
                    break;
                case WonderStatus.Building:
                    card.StatusText = texts.Get(TextKeys.WonderBuilding, WonderRules.MonthsLeft(def, record, month));
                    SetLandmarkShow(card, def, texts);
                    break;
                case WonderStatus.Complete:
                    card.StatusText = texts.Get(TextKeys.LandmarkComplete);
                    SetLandmarkShow(card, def, texts);
                    break;
                case WonderStatus.Closed:
                    card.StatusText = texts.Get(TextKeys.LandmarkClosed);
                    SetLandmarkShow(card, def, texts);
                    break;
                case WonderStatus.Asleep:
                    card.StatusText = texts.Get(TextKeys.LandmarkAsleep, pathName);
                    SetLandmarkShow(card, def, texts);
                    break;
            }

            // "Back to normal" only for a landmark that has a record and a lot in the city (not a demolished or ready one).
            bool standing = status == WonderStatus.Building || status == WonderStatus.Complete || status == WonderStatus.Closed || status == WonderStatus.Asleep;
            if (def.IsReal && record != null && standing)
            {
                card.BackButton = texts.Get(pendingBack == def.Id ? TextKeys.LandmarkBackConfirm : TextKeys.LandmarkBack);
            }
        }

        private static void SetLandmarkBuild(WonderCard card, WonderDefinition def, TextTable texts, bool enabled, double price, Func<double, string> money)
        {
            card.PriceText = PriceText(price, texts, money);
            card.BuildButton = texts.Get(def.IsReal ? TextKeys.LandmarkChoose : TextKeys.WonderChoosePlace);
            card.BuildEnabled = enabled;
        }

        /// <summary>Show for every landmark with a building. Move only for a slab: a real one cannot move (R9).</summary>
        private static void SetLandmarkShow(WonderCard card, WonderDefinition def, TextTable texts)
        {
            card.ShowButton = texts.Get(TextKeys.WonderShow);
            if (!def.IsReal) card.MoveButton = texts.Get(TextKeys.WonderMove);
        }

        /// <summary>
        /// The income share as the player reads it: percent of the tax income, at most two decimals, no zeros at the end
        /// (5 gives "0.05", 30 gives "0.3" in English). Formatted here, so Texts.Format does not change the point.
        /// </summary>
        public static string IncomeText(int incomeShare)
        {
            return (incomeShare / 100.0).ToString("0.##", CultureInfo.CurrentCulture);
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
