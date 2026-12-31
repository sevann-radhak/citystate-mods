using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>
    /// What the scan reads for "Ver dónde" (design 4.9.8), for one business sector: the one with the most demand. Null in the city when
    /// no sector asks for land, while the game warms up, or on a read error.
    /// </summary>
    public sealed class ZoneFacts
    {
        /// <summary>0 to 5, as <see cref="SectorJobs.Sector"/>.</summary>
        public int Sector { get; init; }

        /// <summary>Every lot that is not a public service: where it is and whether its land fits the sector.</summary>
        public IReadOnlyList<ZoneLot> Lots { get; init; } = Array.Empty<ZoneLot>();

        /// <summary>Vacant lots whose zone allows the sector.</summary>
        public int EmptyLots { get; init; }

        /// <summary>What keeps those lots empty, for the first <see cref="MaxCauses"/> of them.</summary>
        public IReadOnlyList<ZoneCause> Causes { get; init; } = Array.Empty<ZoneCause>();

        /// <summary>Empty lots whose list is read in one scan. The mod's choice (design 4.9.8).</summary>
        public const int MaxCauses = 20;
    }

    /// <summary>
    /// The answer to "where do I zone for jobs?" (design 4.3, 4.9.8): the empty lots that already exist, and up to 5 streets. Made on the
    /// analysis thread. The cards and the goal plans read the same one. Pure.
    /// </summary>
    public sealed class ZoneGuide
    {
        /// <summary>The focus id of the button in a goal plan: that step has no card of its own.</summary>
        public const string CardId = "zone|jobs";

        /// <summary>
        /// From this many empty lots with one main cause, the card gives the cause and does not ask for more zones. One forgotten lot does
        /// not hide the advice. The mod's choice.
        /// </summary>
        public const int EnoughEmptyLots = 3;

        public int Sector { get; init; }

        public int EmptyLots { get; init; }

        /// <summary>The cause of more than half of the empty lots read; None when there is no such cause.</summary>
        public ZoneCause Cause { get; init; }

        /// <summary>The marks of the streets, most people without work first. Empty: no button.</summary>
        public IReadOnlyList<MapTarget> Places { get; init; } = Array.Empty<MapTarget>();

        /// <summary>The same streets, to draw them.</summary>
        public IReadOnlyList<CongestedRoad> Roads { get; init; } = Array.Empty<CongestedRoad>();

        /// <summary>People without work within 400 m of any marked street.</summary>
        public int People { get; init; }

        /// <summary>The empty lots wait for something that more zones do not give: the advice is that cause, not another zone.</summary>
        public bool FixLotsFirst => FixLotsFirstRule(EmptyLots, Cause);

        /// <summary>2.6.0: the one rule of FixLotsFirst, shared with <see cref="ZoneAnswer"/>.</summary>
        public static bool FixLotsFirstRule(int emptyLots, ZoneCause cause) =>
            emptyLots >= EnoughEmptyLots && cause != ZoneCause.None && cause != ZoneCause.Turn;

        /// <summary>The streets are shown: there are some, and the empty lots do not need another fix first.</summary>
        public bool HasStreets => Places.Count > 0 && !FixLotsFirst;

        private TextRef SectorName => new(AlertKeys.Sector(Sector));

        /// <summary>"You already have N empty lots…". Null without empty lots.</summary>
        public TextRef EmptyLine => EmptyLots > 0 ? ZoneAdvice.EmptyRef(EmptyLots, SectorName, Cause) : null;

        /// <summary>"The marked streets have land that fits…". Null without streets.</summary>
        public TextRef AreasLine => HasStreets ? new TextRef(LotCheckKeys.ZoneAreas, SectorName, People) : null;

        /// <summary>The lines of a goal plan, in the order of the card.</summary>
        public IReadOnlyList<TextRef> Lines => new[] { EmptyLine, AreasLine }.Where(l => l != null).ToList();

        /// <summary>
        /// Null when the city has no zone facts, or the build rules of the game no longer match (ContractState.LotCheck). The people come
        /// from the homes of the scan (Workers less Employed): nothing else is read.
        /// </summary>
        public static ZoneGuide Of(CityState city, IReadOnlyList<RoadSnapshot> roads)
        {
            ZoneFacts facts = city?.Zone;
            if (facts == null || city.Contract?.LotCheck == false)
            {
                return null;
            }

            List<ZonePeople> people = (city.WealthHomes ?? Array.Empty<HomeWealthInput>())
                .Where(h => h.Workers > h.Employed)
                .Select(h => new ZonePeople { At = new ZonePoint(h.X, h.Z), People = h.Workers - h.Employed })
                .ToList();
            IReadOnlyList<ZoneStreet> streets = ZonePlaces.StreetsOf(roads ?? Array.Empty<RoadSnapshot>());
            IReadOnlyList<ZonePick> picks = ZonePlaces.Pick(streets, facts.Lots, people);
            HashSet<int> ids = new(picks.Select(p => p.StreetId));
            Dictionary<int, RoadSnapshot> byIndex = new();
            foreach (RoadSnapshot road in roads ?? Array.Empty<RoadSnapshot>())
            {
                if (ids.Contains(road.Index) && !byIndex.ContainsKey(road.Index))
                {
                    byIndex.Add(road.Index, road);
                }
            }
            return new ZoneGuide
            {
                Sector = facts.Sector,
                EmptyLots = facts.EmptyLots,
                Cause = ZoneAdvice.MainCause(facts.Causes),
                Places = ZonePlaces.TargetsOf(picks, streets),
                // Ok is the green band of the map: a good place, not a jam.
                Roads = picks.Select(p => byIndex[p.StreetId])
                    .Select(r => new CongestedRoad(r.Index, new[] { r.Start, r.Mid, r.End }, Severity.Ok, 0f, 0)).ToList(),
                People = ZonePlaces.PeopleNear(streets.Where(s => ids.Contains(s.Id)).ToList(), people),
            };
        }

        /// <summary>
        /// An unemployment card that asks for a zone gets the empty lots first, then the streets and their button. With
        /// <see cref="FixLotsFirst"/> the cause of the empty lots replaces the zone.
        /// </summary>
        public Advice ApplyTo(Advice card)
        {
            if (FixLotsFirst)
            {
                return card with { FixKey = null, FixFirst = new[] { EmptyLine } };
            }

            Advice result = EmptyLine == null ? card : card with { FixFirst = new[] { EmptyLine } };
            return !HasStreets ? result : WithStreets(result) with
            {
                FixKey = AlertKeys.JobsGrowthFixZone,   // The map marks streets now: the text cannot say "the marked homes"
                FixAfter = new[] { AreasLine },
            };
        }

        /// <summary>The focus of the button in a goal plan. Not a card of the list. Null without streets.</summary>
        public Advice FocusCard() => HasStreets ? WithStreets(new Advice { Id = CardId, Severity = Severity.Watch }) : null;

        private Advice WithStreets(Advice card) => card with
        {
            MapAction = CardMapAction.ZoneStreets,
            Target = Places[0],
            Places = Places,
            PlaceKinds = Places.Select(_ => PlaceKind.Street).ToList(),
            PlaceLevels = Places.Select(_ => Severity.Watch).ToList(),   // Good places: never the red ring of a problem
        };
    }
}
