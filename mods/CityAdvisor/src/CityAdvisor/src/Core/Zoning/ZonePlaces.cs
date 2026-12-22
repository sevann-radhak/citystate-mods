using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using PointGrid = CityAdvisor.src.Core.Coverage.PointGrid;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>A point on the map plane (the game's X and Z).</summary>
    public readonly struct ZonePoint
    {
        public ZonePoint(double x, double z)
        {
            X = x;
            Z = z;
        }

        public double X { get; }
        public double Z { get; }

        public double DistanceTo(ZonePoint other)
        {
            double dx = X - other.X, dz = Z - other.Z;
            return Math.Sqrt((dx * dx) + (dz * dz));
        }
    }

    /// <summary>A street that may be marked: its centre. The caller takes the streets without freeways and pedestrian streets.</summary>
    public sealed class ZoneStreet
    {
        public int Id;
        public ZonePoint Centre;
        public float Y;             // Height of the centre: used only to put the map marker
    }

    /// <summary>A lot near the streets: whether the land fits the class of the zone (design 4.9.8: sorteo 0, the bracket gap is 0).</summary>
    public struct ZoneLot   // A struct: one per lot of the city in every scan
    {
        public ZonePoint At;
        public bool Fits;
    }

    /// <summary>Unemployed people of one home (the workers the game counts: workers minus employed).</summary>
    public sealed class ZonePeople
    {
        public ZonePoint At;
        public int People;
    }

    /// <summary>One street of the answer: how many lots it has near, how many fit, and the people without a job near it.</summary>
    public sealed class ZonePick
    {
        public int StreetId;
        public int Lots;
        public int Fitting;
        public int People;
    }

    /// <summary>
    /// "Ver dónde" (design 4.3 and 4.9.8): the streets where a new zone of jobs has land that fits and people without work near. Pure.
    /// The distances (150 m for the lots, 400 m for the people), the 5 streets and the rule of the half are the mod's choices, not the game's.
    /// </summary>
    public static class ZonePlaces
    {
        public const double LotRadius = 150;
        public const double PeopleRadius = 400;
        public const int MinLots = 3;
        public const int MaxStreets = 5;

        /// <summary>
        /// The streets that can be marked, from the road reader (RoadSnapshot): one per road index, without freeways and pedestrian
        /// streets. The centre is the middle of the road, the point the 1.5.0 street marks use (RoadSnapshot.Mid).
        /// </summary>
        public static IReadOnlyList<ZoneStreet> StreetsOf(IEnumerable<RoadSnapshot> roads)
        {
            if (roads == null)
            {
                throw new ArgumentNullException(nameof(roads));
            }

            return roads.Where(r => !r.IsHighway && !r.IsPedestrian)
                .GroupBy(r => r.Index)
                .Select(g => g.First())
                .Select(r => new ZoneStreet { Id = r.Index, Centre = new ZonePoint(r.Mid.X, r.Mid.Z), Y = r.Mid.Y })
                .ToList();
        }

        /// <summary>The map marks of the picked streets, in the order of the picks. A pick with no street of that id is skipped.</summary>
        public static IReadOnlyList<MapTarget> TargetsOf(IEnumerable<ZonePick> picks, IEnumerable<ZoneStreet> streets)
        {
            Dictionary<int, ZoneStreet> byId = streets.ToDictionary(s => s.Id);
            List<MapTarget> targets = new();
            foreach (ZonePick pick in picks)
            {
                if (byId.TryGetValue(pick.StreetId, out ZoneStreet street))
                {
                    targets.Add(new MapTarget((float)street.Centre.X, street.Y, (float)street.Centre.Z));
                }
            }
            return targets;
        }

        /// <summary>
        /// A street is marked with 3 lots or more within 150 m, at least half of them fitting, and at least one person without a job within
        /// 400 m. Sorted by the people near, the most first; at most 5. The people of the street stay in the answer.
        /// </summary>
        public static IReadOnlyList<ZonePick> Pick(IEnumerable<ZoneStreet> streets, IEnumerable<ZoneLot> lots, IEnumerable<ZonePeople> people)
        {
            if (streets == null || lots == null || people == null)
            {
                throw new ArgumentNullException(streets == null ? nameof(streets) : lots == null ? nameof(lots) : nameof(people));
            }

            // Grids: a street looks only at the cells around it, not at every lot of the city.
            List<ZoneLot> lotList = lots.ToList();
            List<ZonePeople> peopleList = people.Where(p => p.People > 0).ToList();
            PointGrid lotGrid = new(lotList.Select(l => (float)l.At.X).ToList(), lotList.Select(l => (float)l.At.Z).ToList(), (float)LotRadius);
            PointGrid peopleGrid = GridOf(peopleList);
            List<ZonePick> picks = new();
            foreach (ZoneStreet street in streets)
            {
                int near = 0, fit = 0;
                int found = lotGrid.Collect((float)street.Centre.X, (float)street.Centre.Z, false);
                for (int i = 0; i < found; i++)
                {
                    ZoneLot lot = lotList[lotGrid.Found[i]];
                    if (lot.At.DistanceTo(street.Centre) <= LotRadius)
                    {
                        near++;
                        if (lot.Fits)
                        {
                            fit++;
                        }
                    }
                }
                if (near < MinLots || fit * 2 < near)
                {
                    continue;
                }

                int nearPeople = 0;
                found = peopleGrid.Collect((float)street.Centre.X, (float)street.Centre.Z, false);
                for (int i = 0; i < found; i++)
                {
                    ZonePeople p = peopleList[peopleGrid.Found[i]];
                    if (p.At.DistanceTo(street.Centre) <= PeopleRadius)
                    {
                        nearPeople += p.People;
                    }
                }
                if (nearPeople > 0)
                {
                    picks.Add(new ZonePick { StreetId = street.Id, Lots = near, Fitting = fit, People = nearPeople });
                }
            }

            return picks.OrderByDescending(p => p.People).ThenBy(p => p.StreetId).Take(MaxStreets).ToList();
        }

        /// <summary>The people without a job near any of the streets. A home near two streets counts once.</summary>
        public static int PeopleNear(IReadOnlyList<ZoneStreet> streets, IEnumerable<ZonePeople> people)
        {
            int sum = 0;
            foreach (ZonePeople p in people)
            {
                if (p.People > 0 && streets.Any(s => p.At.DistanceTo(s.Centre) <= PeopleRadius))
                {
                    sum += p.People;
                }
            }
            return sum;
        }

        private static PointGrid GridOf(List<ZonePeople> people) =>
            new(people.Select(p => (float)p.At.X).ToList(), people.Select(p => (float)p.At.Z).ToList(), (float)PeopleRadius);
    }

    /// <summary>The cause that keeps the empty lots of a class empty: the one most lots have (design 4.9.8).</summary>
    public enum ZoneCause
    {
        None,
        Access,
        Utilities,
        Demand,
        Land,
        Turn,       // Their turn to be built: nothing to do but wait
    }

    /// <summary>The texts of "Ver dónde" (design 4.3, 4.9.8). Pure.</summary>
    public static class ZoneAdvice
    {
        /// <summary>
        /// The cause of an empty lot: the first line not met, by its kind. Every line met: the lot waits for its turn. None when the list
        /// has no cause.
        /// </summary>
        public static ZoneCause CauseOf(LotCheckResult result)
        {
            if (result != null && result.ReadyToBuild)
            {
                return ZoneCause.Turn;
            }
            LotCheckRow row = result?.FirstFailingRow;
            if (row == null)
            {
                return ZoneCause.None;
            }
            switch (row.Step)
            {
                case LotCheckStep.Access: return ZoneCause.Access;
                case LotCheckStep.Utilities: return ZoneCause.Utilities;
                case LotCheckStep.Demand: return ZoneCause.Demand;
                case LotCheckStep.LandMin:
                case LotCheckStep.LandFit: return ZoneCause.Land;
                case LotCheckStep.Wait: return ZoneCause.Turn;
                default: return ZoneCause.None;
            }
        }

        /// <summary>The cause most lots have. Ties: the order of the enum (access first). None when no lot has one.</summary>
        public static ZoneCause MostCommon(IEnumerable<ZoneCause> causes)
        {
            Dictionary<ZoneCause, int> count = new();
            foreach (ZoneCause c in causes)
            {
                if (c == ZoneCause.None)
                {
                    continue;
                }
                count[c] = count.TryGetValue(c, out int n) ? n + 1 : 1;
            }
            ZoneCause best = ZoneCause.None;
            int bestCount = 0;
            foreach (ZoneCause c in new[] { ZoneCause.Access, ZoneCause.Utilities, ZoneCause.Demand, ZoneCause.Land, ZoneCause.Turn })
            {
                if (count.TryGetValue(c, out int n) && n > bestCount)
                {
                    best = c;
                    bestCount = n;
                }
            }
            return best;
        }

        /// <summary>The cause of more than half of the lots, because the text says "most of them". None when no cause has that many.</summary>
        public static ZoneCause MainCause(IReadOnlyCollection<ZoneCause> causes)
        {
            ZoneCause common = MostCommon(causes);
            return common != ZoneCause.None && causes.Count(c => c == common) * 2 > causes.Count ? common : ZoneCause.None;
        }

        /// <summary>The line of the empty lots of a class. The cause is a text key (cause.*), or null for no cause.</summary>
        /// <param name="count">Empty lots that allow the class.</param>
        /// <param name="className">The class in the texts.</param>
        /// <param name="cause">The most common cause; <see cref="ZoneCause.Turn"/> uses the short line.</param>
        /// <param name="text">The formatter.</param>
        public static string EmptyLine(int count, string className, ZoneCause cause, TextFormatter text)
        {
            TextRef line = EmptyRef(count, className, cause);
            return text.Get(line.Key, line.Args.Select(a => a is TextRef r ? text.Get(r.Key) : a).ToArray());
        }

        /// <summary>The same line for a card (keys, no text). The class name is a text or a <see cref="TextRef"/>.</summary>
        public static TextRef EmptyRef(int count, object className, ZoneCause cause)
        {
            return cause == ZoneCause.None || cause == ZoneCause.Turn
                ? new TextRef(LotCheckKeys.ZoneEmptyFirst, count, className)
                : new TextRef(LotCheckKeys.ZoneEmptyCause, count, className, new TextRef(CauseKey(cause)));
        }

        /// <summary>The line of the marked streets: the land that fits, and the people near.</summary>
        public static string AreasLine(string className, int people, TextFormatter text) =>
            text.Get(LotCheckKeys.ZoneAreas, className, people);

        private static string CauseKey(ZoneCause cause)
        {
            switch (cause)
            {
                case ZoneCause.Access: return LotCheckKeys.CauseAccess;
                case ZoneCause.Utilities: return LotCheckKeys.CauseUtilities;
                case ZoneCause.Demand: return LotCheckKeys.CauseDemand;
                case ZoneCause.Land: return LotCheckKeys.CauseLand;
                default: return LotCheckKeys.CauseTurn;
            }
        }
    }
}
