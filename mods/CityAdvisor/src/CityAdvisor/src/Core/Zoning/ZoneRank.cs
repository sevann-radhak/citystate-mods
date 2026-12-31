using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;

namespace CityAdvisor.src.Core.Zoning
{
    // 2.6.0 (A1): where to zone. Pure rules: the readers put the game's values in, this code only orders them.
    // Thresholds marked "mod" are this mod's design choices, not the game's numbers.

    /// <summary>The facts a street side can give to a zone.</summary>
    public enum ZoneFactKind { Land, Commute, AirAndCalm, Security, Nature, SchoolAndHospital, Unemployed, Residents, HomesNear, Traffic }

    /// <summary>What a fact says about a class. Unknown: the value was not read, so it counts for nothing.</summary>
    public enum ZoneVote { Unknown, For, Neutral, Against }

    /// <summary>The land rule of a class: the minimum land value and the range of land ranks (0 to 9) the class accepts.</summary>
    public sealed record ClassLand(float Min, int LowRank, int HighRank);

    /// <summary>One side of one street. A value that was not read is null.</summary>
    public sealed class ZoneSide
    {
        public int StreetId;
        public bool Left;
        public ZonePoint At;
        public float Y;

        /// <summary>Three land values: near the start, the middle and the end of the side. Null: not read.</summary>
        public float[] Land;

        /// <summary>Means of the three points of the side, 0 to 100. Null: not read.</summary>
        public float? Air;
        public float? Quiet;
        public float? Security;
        public float? Nature;

        /// <summary>RoadSnapshot.Flow: 1 is free, lower is slow.</summary>
        public float Flow = 1f;
    }

    /// <summary>The neighbours of one side, from <see cref="ZoneNeighbourhood"/>.</summary>
    public sealed class ZoneNeighbours
    {
        public float? CommuteSeconds;
        public int? Unemployed;
        public int? Residents;
        public bool? HomesNear;

        /// <summary>Share 0 to 1 of the homes near that need an elementary school and have none.</summary>
        public float? NoElementary;

        /// <summary>Share 0 to 1 of the homes near that need a hospital and have none.</summary>
        public float? NoHospital;
    }

    /// <summary>One reason of a place. Missing: the service the reason is about, when it is a service.</summary>
    public sealed record ZoneReason(ZoneFactKind Kind, ZoneVote Vote, float Value, CoverageService? Missing = null);

    /// <summary>A place to zone: one side of one street, with its reasons.</summary>
    public sealed class ZonePlace
    {
        public ZoneSide Side;

        /// <summary>Shown reasons for: the land, and one more.</summary>
        public IReadOnlyList<ZoneReason> For = Array.Empty<ZoneReason>();

        /// <summary>Shown reasons against: one at most.</summary>
        public IReadOnlyList<ZoneReason> Against = Array.Empty<ZoneReason>();

        /// <summary>Every vote of the class table, Unknown and Neutral included. Land is not here.</summary>
        public IReadOnlyList<ZoneReason> Votes = Array.Empty<ZoneReason>();

        /// <summary>Votes For in the table. Land does not count: every side has it.</summary>
        public int ForCount;

        /// <summary>Votes against in the table.</summary>
        public int AgainstCount;

        /// <summary>The principal value of the class (commute, residents or unemployed). Null: not read.</summary>
        public float? Main;
    }

    /// <summary>The land rank of a value, from the lots of the city: 0 to 9, as the game gives it (the share of lots with a lower value, times 10, rounded down).</summary>
    public sealed class LandRanks
    {
        /// <summary>Land values are read as whole numbers from 0 to 511.</summary>
        public const int Bins = 512;
        public const int MaxRank = 9;

        private readonly int[] sorted;

        private LandRanks(int[] sorted)
        {
            this.sorted = sorted;
        }

        public static LandRanks Of(IEnumerable<float> lotValues)
        {
            int[] values = lotValues.Select(Bin).ToArray();
            Array.Sort(values);
            return new LandRanks(values);
        }

        /// <summary>The rank 0 to 9. Null when the city has no lots: then the rank does not exist.</summary>
        public int? RankOf(float value)
        {
            if (sorted.Length == 0)
            {
                return null;
            }
            int below = LowerBound(Bin(value));
            return Math.Min(MaxRank, (int)(10L * below / sorted.Length));
        }

        private static int Bin(float value)
        {
            if (float.IsNaN(value) || value < 0f)
            {
                return 0;
            }
            if (value >= Bins - 1)
            {
                return Bins - 1;
            }
            return (int)Math.Floor(value);
        }

        private int LowerBound(int bin)
        {
            int lo = 0, hi = sorted.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (sorted[mid] < bin)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }
            return lo;
        }
    }

    public static class ZoneRank
    {
        // Votes (mod). A null value gives Unknown.
        private const double CommuteFor = 400, CommuteAgainst = 800;
        private const double AirFor = 90, AirAgainst = 60;
        private const double SecurityFor = 80, SecurityAgainst = 50;
        private const double NatureFor = 50, NatureAgainst = 35;
        private const double ServiceFor = 0.1, ServiceAgainst = 0.5;
        private const double ResidentsFor = 1000, ResidentsAgainst = 200;
        private const double FlowAgainst = 0.5;

        /// <summary>Does the land of a side fit a class? Each of the three values needs the minimum, and a rank in the class range.</summary>
        public static bool LandFits(ZoneSide side, ClassLand rule, LandRanks ranks)
        {
            if (side?.Land == null || side.Land.Length == 0 || rule == null)
            {
                return false;
            }
            foreach (float value in side.Land)
            {
                if (value < rule.Min)
                {
                    return false;
                }
                int? rank = ranks?.RankOf(value);
                if (rank.HasValue && (rank.Value < rule.LowRank || rank.Value > rule.HighRank))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsHome(TaxClass c) => c == TaxClass.LowIncome || c == TaxClass.MiddleIncome || c == TaxClass.HighIncome;

        public static bool IsRetail(TaxClass c) => c == TaxClass.BasicRetail || c == TaxClass.AdvancedRetail;

        public static bool IsOffice(TaxClass c) => c == TaxClass.BasicOffice || c == TaxClass.AdvancedOffice;

        public static bool IsIndustry(TaxClass c) => c == TaxClass.BasicIndustry || c == TaxClass.AdvancedIndustry;

        /// <summary>The principal fact of a class: commute for homes, residents for retail, unemployed for offices and industry.</summary>
        public static ZoneFactKind MainOf(TaxClass c)
        {
            if (IsHome(c))
            {
                return ZoneFactKind.Commute;
            }
            return IsRetail(c) ? ZoneFactKind.Residents : ZoneFactKind.Unemployed;
        }

        /// <summary>For homes a short commute is better. For companies a higher value is better.</summary>
        public static bool LowerIsBetter(TaxClass c) => IsHome(c);

        /// <summary>Every vote of the table for a class, in table order.</summary>
        public static IReadOnlyList<ZoneReason> Votes(TaxClass c, ZoneSide side, ZoneNeighbours near)
        {
            var list = new List<ZoneReason>(6);
            if (IsHome(c))
            {
                list.Add(Commute(near));
                list.Add(AirAndCalm(side));
                list.Add(SecurityFact(side));
                list.Add(NatureFact(side));
                list.Add(Services(near));
            }
            if (IsRetail(c))
            {
                list.Add(SecurityFact(side));
                list.Add(Residents(near));
                list.Add(UnemployedFact(near));
            }
            if (IsOffice(c) || IsIndustry(c))
            {
                list.Add(UnemployedFact(near));
            }
            if (IsIndustry(c))
            {
                list.Add(HomesNearFact(near));
            }
            list.Add(TrafficFact(side));
            return list;
        }

        /// <summary>
        /// Places of one class: one side per street (the best one), ordered from the best. The caller keeps only the sides where the
        /// land fits and that look free (<see cref="FreeStrip"/>).
        /// </summary>
        public static IReadOnlyList<ZonePlace> Order(TaxClass c, IEnumerable<(ZoneSide Side, ZoneNeighbours Near)> sides, int max)
        {
            var best = new Dictionary<int, ZonePlace>();
            bool lower = LowerIsBetter(c);
            foreach (var (side, near) in sides)
            {
                if (side == null)
                {
                    continue;
                }
                ZonePlace place = Place(c, side, near);
                if (!best.TryGetValue(side.StreetId, out ZonePlace old) || Compare(place, old, lower) < 0)
                {
                    best[side.StreetId] = place;
                }
            }
            var list = best.Values.ToList();
            list.Sort((a, b) => Compare(a, b, lower));
            return list.Take(Math.Max(0, max)).ToList();
        }

        /// <summary>
        /// Keeps the places that stay in the new list in their place. The ones that leave free their place for the new ones, in the order of
        /// the new list. So the streets do not jump while the block is open.
        /// </summary>
        public static IReadOnlyList<ZonePlace> KeepOrder(IReadOnlyList<ZonePlace> shown, IReadOnlyList<ZonePlace> next)
        {
            var nextByKey = new Dictionary<(int, bool), ZonePlace>();
            foreach (ZonePlace p in next)
            {
                nextByKey.TryAdd(Key(p), p);
            }
            var slots = new ZonePlace[shown.Count];
            var placed = new HashSet<(int, bool)>();
            for (int i = 0; i < shown.Count; i++)
            {
                (int, bool) key = Key(shown[i]);
                if (nextByKey.TryGetValue(key, out ZonePlace now) && placed.Add(key))
                {
                    slots[i] = now;
                }
            }
            var fresh = next.Where(p => !placed.Contains(Key(p))).GroupBy(Key).Select(g => g.First()).ToList();
            int f = 0;
            for (int i = 0; i < slots.Length && f < fresh.Count; i++)
            {
                if (slots[i] == null)
                {
                    slots[i] = fresh[f++];
                }
            }
            var result = slots.Where(s => s != null).ToList();
            while (f < fresh.Count)
            {
                result.Add(fresh[f++]);
            }
            return result;
        }

        /// <summary>Order of two places: fewer against, more for, the better principal value, then the street, then the left side first.</summary>
        public static int Compare(ZonePlace a, ZonePlace b, bool lowerIsBetter)
        {
            int c = a.AgainstCount.CompareTo(b.AgainstCount);
            if (c != 0)
            {
                return c;
            }
            c = b.ForCount.CompareTo(a.ForCount);
            if (c != 0)
            {
                return c;
            }
            c = CompareMain(a.Main, b.Main, lowerIsBetter);
            if (c != 0)
            {
                return c;
            }
            c = a.Side.StreetId.CompareTo(b.Side.StreetId);
            if (c != 0)
            {
                return c;
            }
            return b.Side.Left.CompareTo(a.Side.Left);
        }

        private static (int, bool) Key(ZonePlace p) => (p.Side.StreetId, p.Side.Left);

        private static int CompareMain(float? a, float? b, bool lower)
        {
            if (!a.HasValue && !b.HasValue)
            {
                return 0;
            }
            if (!a.HasValue)
            {
                return 1;
            }
            if (!b.HasValue)
            {
                return -1;
            }
            return lower ? a.Value.CompareTo(b.Value) : b.Value.CompareTo(a.Value);
        }

        public static ZonePlace Place(TaxClass c, ZoneSide side, ZoneNeighbours near)
        {
            IReadOnlyList<ZoneReason> votes = Votes(c, side, near);
            ZoneFactKind mainKind = MainOf(c);
            ZoneReason main = votes.FirstOrDefault(v => v.Kind == mainKind);

            var place = new ZonePlace
            {
                Side = side,
                Votes = votes,
                ForCount = votes.Count(v => v.Vote == ZoneVote.For),
                AgainstCount = votes.Count(v => v.Vote == ZoneVote.Against),
                Main = MainValue(c, near),
            };

            var shownFor = new List<ZoneReason>(2);
            if (side.Land != null && side.Land.Length > 0)
            {
                shownFor.Add(new ZoneReason(ZoneFactKind.Land, ZoneVote.For, side.Land.Min()));
            }
            ZoneReason forPick = main != null && main.Vote == ZoneVote.For ? main : votes.FirstOrDefault(v => v.Vote == ZoneVote.For);
            if (forPick != null)
            {
                shownFor.Add(forPick);
            }

            ZoneReason againstPick = main != null && main.Vote == ZoneVote.Against ? main : votes.FirstOrDefault(v => v.Vote == ZoneVote.Against);
            place.For = shownFor;
            place.Against = againstPick == null ? Array.Empty<ZoneReason>() : new[] { againstPick };
            return place;
        }

        private static float? MainValue(TaxClass c, ZoneNeighbours near)
        {
            if (near == null)
            {
                return null;
            }
            if (IsHome(c))
            {
                return near.CommuteSeconds;
            }
            if (IsRetail(c))
            {
                return near.Residents;
            }
            return near.Unemployed;
        }

        private static ZoneReason Commute(ZoneNeighbours near)
        {
            float? v = near?.CommuteSeconds;
            if (!v.HasValue)
            {
                return Unknown(ZoneFactKind.Commute);
            }
            return new ZoneReason(ZoneFactKind.Commute, Lower(v.Value, CommuteFor, CommuteAgainst), v.Value);
        }

        private static ZoneReason AirAndCalm(ZoneSide side)
        {
            if (!side.Air.HasValue || !side.Quiet.HasValue)
            {
                return Unknown(ZoneFactKind.AirAndCalm);
            }
            float value = (side.Air.Value + side.Quiet.Value) / 2f;
            return new ZoneReason(ZoneFactKind.AirAndCalm, Higher(value, AirFor, AirAgainst), value);
        }

        private static ZoneReason SecurityFact(ZoneSide side)
        {
            if (!side.Security.HasValue)
            {
                return Unknown(ZoneFactKind.Security);
            }
            return new ZoneReason(ZoneFactKind.Security, Higher(side.Security.Value, SecurityFor, SecurityAgainst), side.Security.Value);
        }

        private static ZoneReason NatureFact(ZoneSide side)
        {
            if (!side.Nature.HasValue)
            {
                return Unknown(ZoneFactKind.Nature);
            }
            return new ZoneReason(ZoneFactKind.Nature, Higher(side.Nature.Value, NatureFor, NatureAgainst), side.Nature.Value);
        }

        /// <summary>Primary school and hospital. With one of them null, the other decides. The reason against names the worse one.</summary>
        private static ZoneReason Services(ZoneNeighbours near)
        {
            float? e = near?.NoElementary, h = near?.NoHospital;
            if (!e.HasValue && !h.HasValue)
            {
                return Unknown(ZoneFactKind.SchoolAndHospital);
            }
            // The 1e-6 keeps 0.1f (a float) on the 0.1 limit: a float is never exactly 0.1.
            bool allFor = (!e.HasValue || e.Value <= ServiceFor + 1e-6) && (!h.HasValue || h.Value <= ServiceFor + 1e-6);
            bool anyAgainst = (e.HasValue && e.Value >= ServiceAgainst) || (h.HasValue && h.Value >= ServiceAgainst);
            float worst = Math.Max(e ?? -1f, h ?? -1f);
            if (anyAgainst)
            {
                // A tie gives the elementary school: it is the first in the list of the game.
                CoverageService missing = (e ?? -1f) >= (h ?? -1f) ? CoverageService.Elementary : CoverageService.Hospital;
                return new ZoneReason(ZoneFactKind.SchoolAndHospital, ZoneVote.Against, worst, missing);
            }
            return new ZoneReason(ZoneFactKind.SchoolAndHospital, allFor ? ZoneVote.For : ZoneVote.Neutral, worst);
        }

        private static ZoneReason Residents(ZoneNeighbours near)
        {
            int? v = near?.Residents;
            if (!v.HasValue)
            {
                return Unknown(ZoneFactKind.Residents);
            }
            return new ZoneReason(ZoneFactKind.Residents, Higher(v.Value, ResidentsFor, ResidentsAgainst), v.Value);
        }

        private static ZoneReason UnemployedFact(ZoneNeighbours near)
        {
            int? v = near?.Unemployed;
            if (!v.HasValue)
            {
                return Unknown(ZoneFactKind.Unemployed);
            }
            return new ZoneReason(ZoneFactKind.Unemployed, v.Value > 0 ? ZoneVote.For : ZoneVote.Neutral, v.Value);
        }

        private static ZoneReason HomesNearFact(ZoneNeighbours near)
        {
            bool? v = near?.HomesNear;
            if (!v.HasValue)
            {
                return Unknown(ZoneFactKind.HomesNear);
            }
            return new ZoneReason(ZoneFactKind.HomesNear, v.Value ? ZoneVote.Against : ZoneVote.Neutral, v.Value ? 1f : 0f);
        }

        private static ZoneReason TrafficFact(ZoneSide side)
        {
            return new ZoneReason(ZoneFactKind.Traffic, side.Flow < FlowAgainst ? ZoneVote.Against : ZoneVote.Neutral, side.Flow);
        }

        private static ZoneReason Unknown(ZoneFactKind kind) => new ZoneReason(kind, ZoneVote.Unknown, 0f);

        private static ZoneVote Higher(double value, double forAt, double againstBelow)
        {
            if (value >= forAt)
            {
                return ZoneVote.For;
            }
            return value < againstBelow ? ZoneVote.Against : ZoneVote.Neutral;
        }

        private static ZoneVote Lower(double value, double forAt, double againstAt)
        {
            if (value <= forAt)
            {
                return ZoneVote.For;
            }
            return value >= againstAt ? ZoneVote.Against : ZoneVote.Neutral;
        }
    }
}
