using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// The homes the game is about to abandon or move down now (P3): one card per cause, and per class for the two causes of the
    /// demand. Low demand has no card here: it is the list of "demand|abandon" (<see cref="DemandAdvisor"/>).
    /// </summary>
    public sealed class HomeRiskAdvisor : IAdvisor
    {
        /// <summary>The start of the id of every card of this advisor.</summary>
        public const string IdPrefix = "outcomes|risk|";

        public IReadOnlyList<Advice> Evaluate(CitySnapshot city)
        {
            var cards = new List<Advice>();
            IReadOnlyList<HomeRiskLine> risks = city?.Report?.HomeRisks;
            if (city?.State?.WealthHomes == null || risks == null || risks.Count == 0)
            {
                return cards;
            }

            Counted(cards, risks, RiskCause.Flood, "flood", WealthKeys.RiskFloodTitle, WealthKeys.RiskFloodCause, WealthKeys.RiskFloodFix);
            Counted(cards, risks, RiskCause.NoRoad, "road", WealthKeys.RiskRoadTitle, WealthKeys.RiskRoadCause, WealthKeys.RiskRoadFix);
            Counted(cards, risks, RiskCause.NoRoute, "route", WealthKeys.RiskRouteTitle, WealthKeys.RiskRouteCause, WealthKeys.RiskRouteFix);
            // 1.7.2: another mod that lowers the land value is named in a note of the land card. No name known: no note.
            IReadOnlyList<string> landMods = PatchReport.NamesOn(city.State?.Contract?.Patches, "LotUtils.UpdateRealtimeStats");
            Counted(cards, risks, RiskCause.LowLandValue, "land", WealthKeys.RiskLandTitle, WealthKeys.RiskLandCause, WealthKeys.RiskLandFix, landMods);

            foreach (HomeClass c in new[] { HomeClass.Low, HomeClass.Middle, HomeClass.High })
            {
                List<HomeRiskLine> stuck = risks.Where(r => r.Cause == RiskCause.CannotMoveDown && r.Home.Class == c).ToList();
                if (stuck.Count > 0)
                {
                    cards.Add(Card("noDown|" + c, stuck.Max(r => r.Level), stuck, false, WealthKeys.RiskNoDownTitle,
                        c == HomeClass.Low ? WealthKeys.RiskNoDownCauseLow : WealthKeys.RiskNoDownCause, WealthKeys.RiskNoDownFix,
                        WealthKeys.RiskConsequence, ClassArgs(c)));
                }

                List<HomeRiskLine> falling = risks.Where(r => r.Cause == RiskCause.WillMoveDown && r.Home.Class == c).ToList();
                if (falling.Count > 0)
                {
                    cards.Add(Card("down|" + c, Severity.Watch, falling, false, WealthKeys.RiskDownTitle, WealthKeys.RiskDownCause,
                        WealthKeys.RiskDownFix, null, ClassArgs(c)));
                }
            }
            return cards;
        }

        /// <summary>The card of a cause that the game counts: abandoned at 5. The cause names the highest counter.</summary>
        /// <param name="otherMods">1.7.2: the names of other mods that lower this value, for a note ({2}). Empty: no note.</param>
        private static void Counted(List<Advice> cards, IReadOnlyList<HomeRiskLine> risks, RiskCause cause, string name, string title, string causeKey,
            string fix, IReadOnlyList<string> otherMods = null)
        {
            List<HomeRiskLine> lines = risks.Where(r => r.Cause == cause).ToList();
            if (lines.Count > 0)
            {
                bool named = otherMods != null && otherMods.Count > 0;
                Advice card = Card(name, Severity.Critical, lines, true, title, causeKey, fix, WealthKeys.RiskConsequence,
                    new object[] { lines.Max(r => r.Counter) });
                if (named)
                {
                    // Args: {0} the count, {1} the class, {2} the mods. The note reads the same Args.
                    card = card with
                    {
                        Args = new object[] { lines.Count, card.Args[1], string.Join(", ", otherMods) },
                        NoteKey = WealthKeys.RiskLandOtherMod,
                    };
                }
                cards.Add(card);
            }
        }

        private static Advice Card(string name, Severity level, List<HomeRiskLine> lines, bool counted, string title, string cause, string fix,
            string consequence, IReadOnlyList<object> causeArgs)
        {
            return new Advice
            {
                Id = IdPrefix + name,
                Domain = AdviceDomain.Services,
                Severity = level,
                TitleKey = title,
                CauseKey = cause,
                FixKey = fix,
                ConsequenceKey = consequence,
                Args = new object[] { lines.Count, new TextRef(WealthText.NameKey(lines[0].Home.Class)) },
                CauseArgs = causeArgs,
                AnyCategory = true,
                Impact = Impact.Social,
                Homes = lines.Count,
            }.WithHomes(lines.Select(l => new HomeLink(l.Home, counted ? l.Counter : (int?)null)).ToList());
        }

        /// <summary>{0} the class, {1} the class below (the low class has none: its text does not use it).</summary>
        private static object[] ClassArgs(HomeClass c)
        {
            HomeClass below = c == HomeClass.High ? HomeClass.Middle : HomeClass.Low;
            return new object[] { new TextRef(WealthText.NameKey(c)), new TextRef(WealthText.NameKey(below)) };
        }
    }
}
