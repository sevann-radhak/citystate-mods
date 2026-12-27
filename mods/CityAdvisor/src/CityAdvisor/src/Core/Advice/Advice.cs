using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>Part of the city an advice is about.</summary>
    public enum AdviceDomain
    {
        Services,
        Transit,
    }

    /// <summary>A text argument that is itself a localized text: key and arguments. Lists of them are joined with " · ".</summary>
    public sealed record TextRef(string Key, params object[] Args);

    /// <summary>One line of a numbered list: a text and an optional end (the effect), on its own line.</summary>
    public sealed record StepLine(TextRef Text, TextRef End = null);

    /// <summary>A list of steps written as "1. text", "2. text", each on its own line (ending with a new line).</summary>
    public sealed record NumberedSteps(IReadOnlyList<StepLine> Lines);

    /// <summary>A text of the game itself (its localization key), as an argument. It is resolved in the game's language.</summary>
    public sealed record GameTextRef(string Key);

    /// <summary>A list of texts, one per line (a stop list on a card). Each item is a text reference with its own numbers.</summary>
    public sealed record LineList(IReadOnlyList<TextRef> Items);

    /// <summary>What the map button of a card does. The label of the button follows it.</summary>
    public enum CardMapAction
    {
        /// <summary>Marks the homes of the card ("Show homes (N)", "Go to the home"). The default.</summary>
        Homes,

        /// <summary>Marks the jammed streets of the card ("Show streets (N)").</summary>
        Streets,

        /// <summary>1.5.0 P3: marks the streets that lose the time of a slow line ("Show the street").</summary>
        LossStreets,

        /// <summary>1.5.0 P4: marks the streets of the bus lane corridor card ("Show the streets").</summary>
        CorridorStreets,

        /// <summary>1.6.0 §4.3: marks the streets where a new zone of jobs has land that fits and people without work near ("Ver dónde").</summary>
        ZoneStreets,

        /// <summary>1.5.0 P5: marks the part of a detour in red (the old way) and in green (the new way) ("Show the detour").</summary>
        Detour,

        /// <summary>1.6.0 §1.4: the junction a bus lane card acts on: camera to it, a ring on it, its streets red and orange ("Show the junction").</summary>
        Junction,

        /// <summary>Shows the bus line of the card and moves the camera to it ("Show the line").</summary>
        Line,

        /// <summary>Goes to one stop ("Go to the stop").</summary>
        Stop,

        /// <summary>Marks the homes with no stop and the suggested stops ("Show homes and stops").</summary>
        HomesAndStops,
    }

    /// <summary>A point on the map.</summary>
    public sealed record MapTarget(float X, float Y, float Z);

    /// <summary>One home of a card's list (P2, P3). Counter: the game's abandon counter (1 to 4), or null.</summary>
    public sealed record HomeLink(HomeWealthInput Home, int? Counter);

    /// <summary>The proposal of an advice: one new building and its effect on the budget.</summary>
    public sealed record AdvicePlan
    {
        public SitePlan Site { get; init; }

        public BuildingAdvice Building { get; init; }

        /// <summary>The lots the building is for: without service, or with a full building.</summary>
        public IReadOnlyList<LotNeedSnapshot> Lots { get; init; } = Array.Empty<LotNeedSnapshot>();

        /// <summary>True when the lots have no service at all. False when their building is full.</summary>
        public bool ForUnserved { get; init; }

        /// <summary>The city's monthly cash flow now. Null when unknown.</summary>
        public float? CashFlow { get; init; }

        /// <summary>How the building price would be paid (cash, automatic loan, no). Null when unknown.</summary>
        public PaymentCheck Payment { get; init; }

        /// <summary>The relief data when the building takes users from full buildings at their maximum size. Null otherwise.</summary>
        public ReliefPlan Relief { get; init; }
    }

    /// <summary>One card of the panel: keys and arguments only, no text. The panel does not know its domain.</summary>
    public sealed record Advice
    {
        /// <summary>Stable identifier, used to remember the open card or plan between scans.</summary>
        public string Id { get; init; }

        public AdviceDomain Domain { get; init; }

        public Severity Severity { get; init; }

        public string TitleKey { get; init; }

        public string CauseKey { get; init; }

        public string FixKey { get; init; }

        /// <summary>
        /// Steps that go before the fix, one per line (1.3.0): switch on the buildings of the service that are off, improve an existing
        /// building. Null when there is none.
        /// </summary>
        public IReadOnlyList<TextRef> FixFirst { get; init; }

        /// <summary>Lines that go after the fix (1.3.0): an option that is worth less than the fix, said with its cost. Null when none.</summary>
        public IReadOnlyList<TextRef> FixAfter { get; init; }

        /// <summary>2.3.0: the two lanes to connect on the map, for a bus lane card on an editable junction. Null when none.</summary>
        public LaneLink Lanes { get; init; }

        /// <summary>2.3.0: the guide that stays on the map while the game's tool is open. Null when the card has none.</summary>
        public GuideInfo Guide { get; init; }

        /// <summary>The monthly cost of the first step when it is not the plan (switch on, budget). Null when the first step is the plan.</summary>
        public float? FirstMonthly { get; init; }

        /// <summary>An extra line that comes before the fix. Null when there is none.</summary>
        public string NoteKey { get; init; }

        /// <summary>"If you do nothing": what the problem puts at stake, in one line. Null when the card has none.</summary>
        public string ConsequenceKey { get; init; }

        /// <summary>
        /// Arguments shared by all the texts: each text uses the placeholders it needs. A service or a building
        /// is passed as an object, and gets its name in the current language.
        /// </summary>
        public IReadOnlyList<object> Args { get; init; } = Array.Empty<object>();

        /// <summary>The arguments of the cause when they are not <see cref="Args"/>. Null: the same.</summary>
        public IReadOnlyList<object> CauseArgs { get; init; }

        /// <summary>The arguments of the consequence when they are not <see cref="Args"/>. Null: the same.</summary>
        public IReadOnlyList<object> ConsequenceArgs { get; init; }

        public MapTarget Target { get; init; }

        /// <summary>The places the card is about (e.g. the homes at risk), worst first. Empty when it has none.</summary>
        public IReadOnlyList<MapTarget> Places { get; init; } = Array.Empty<MapTarget>();

        /// <summary>2.3.0 §6.3: the two stops of a detour, numbered as the card says (pins on the map). Null when the numbers are not clear.</summary>
        public IReadOnlyList<MapTarget> StopPins { get; init; }

        /// <summary>The level of each place, in the order of <see cref="Places"/>. Empty: every place has the card's level.</summary>
        public IReadOnlyList<Severity> PlaceLevels { get; init; } = Array.Empty<Severity>();

        /// <summary>The level of the place at <paramref name="index"/>: its own, or the card's level.</summary>
        public Severity PlaceLevel(int index)
        {
            return index >= 0 && index < PlaceLevels.Count ? PlaceLevels[index] : Severity;
        }

        /// <summary>What stands at each place, in the order of <see cref="Places"/>. Empty: every place is a building.</summary>
        public IReadOnlyList<PlaceKind> PlaceKinds { get; init; } = Array.Empty<PlaceKind>();

        /// <summary>What stands at the place at <paramref name="index"/>: it chooses the label of the marker and of the map button.</summary>
        public PlaceKind KindOfPlace(int index)
        {
            return index >= 0 && index < PlaceKinds.Count ? PlaceKinds[index] : PlaceKind.Building;
        }

        public AdvicePlan Plan { get; init; }

        /// <summary>What the map button does. The default marks the homes.</summary>
        public CardMapAction MapAction { get; init; }

        /// <summary>The bus line of a <see cref="CardMapAction.Line"/> card (the game's line id).</summary>
        public int LineId { get; init; }

        /// <summary>Category card the advice belongs to.</summary>
        public Category Category { get; init; }

        /// <summary>Service type, for the sub-type filter. Null when it has none.</summary>
        public CoverageService? Service { get; init; }

        /// <summary>What the problem puts at stake: the order inside one severity.</summary>
        public Impact Impact { get; init; }

        /// <summary>Homes affected: the order inside one impact. Homes, not users, so that services compare.</summary>
        public int Homes { get; init; }

        /// <summary>Homes the card is about, worst first (P2, P3). The panel lists up to 5 when the card is opened.</summary>
        public IReadOnlyList<HomeLink> HomeList { get; init; } = Array.Empty<HomeLink>();

        /// <summary>The same card with its homes: the list, and their places on the map in the same order.</summary>
        public Advice WithHomes(IReadOnlyList<HomeLink> homes)
        {
            return this with
            {
                HomeList = homes,
                Places = homes.Select(l => new MapTarget(l.Home.X, l.Home.Y, l.Home.Z)).ToList(),
                PlaceKinds = homes.Select(_ => PlaceKind.Home).ToList(),
            };
        }

        /// <summary>The building problems this card shows. Its texts come from the diagnosis. Null for other cards.</summary>
        public ProblemGroup Group { get; init; }

        /// <summary>A card about the whole city: shown only when no category is chosen.</summary>
        public bool AnyCategory { get; init; }

        /// <summary>
        /// The goal (its label key, like "ms_middle") whose plan in the City mode this card points to with a button.
        /// Null when none.
        /// </summary>
        public string CityGoal { get; init; }

        /// <summary>What the card's building would cost and how the money stands after it. Null when the card spends nothing. Set by <see cref="MoneyPass"/>.</summary>
        public SpendCheck Spend { get; init; }

        /// <summary>True when the card spends money the city cannot pay, or that leaves the cash for 6 months or less: never "First".</summary>
        public bool IsUnaffordable => Spend != null && Spend.Risk is MoneyRisk.CannotPay or MoneyRisk.Danger;

        /// <summary>A problem of the whole city (game alerts, crime, finances), not of one public service.</summary>
        public bool IsCityProblem => AnyCategory || (Id != null && CityPrefixes.Any(p => Id.StartsWith(p, StringComparison.Ordinal)));

        private static readonly string[] CityPrefixes = { "crime|", "alert|", "game|", "finance|", "outcomes|", "jobs|", "demand|" };

        /// <summary>Info cards are not problems: they are not counted (tab, icon) and are never "do first".</summary>
        public bool IsProblem => Severity is Severity.Warning or Severity.Critical;
    }
}
