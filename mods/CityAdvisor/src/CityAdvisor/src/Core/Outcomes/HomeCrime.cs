using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>
    /// A school a home is subscribed to: its lot (-1 = none), its service quality (the game's value), its usage (1 = full), the trip
    /// part (0 to 100) and the pieces of the game's quality formula (<see cref="CrimeMath.SchoolQuality"/>): base, utilization
    /// (100 = places free), budget and funding (percent). Base 0 = not read: the school is never changed by a step.
    /// </summary>
    public sealed record SchoolLink(int Lot, float Quality, float Usage, float Commute, float Base = 0f, float Utilization = 100f,
        float Budget = 100f, float Funding = 100f);

    /// <summary>What the crime steps need to know about the classes: the resilience of each estate and which estates are low and middle income.</summary>
    public sealed record CrimeClasses(IReadOnlyDictionary<int, float> Resilience, int Low, int Middle);

    /// <summary>The values of one built lot that the game's crime formula reads, copied once per scan. No game types.</summary>
    public sealed record CrimeInput
    {
        public int LotIndex { get; init; }

        public float X { get; init; }

        public float Y { get; init; }

        public float Z { get; init; }

        /// <summary>BuildingData.LotRadius(xSize, zSize): the crime spreads to about four times this distance.</summary>
        public float Radius { get; init; }

        /// <summary>Residents plus jobs.</summary>
        public int Occupants { get; init; }

        public bool IsHome { get; init; }

        /// <summary>The estate type (the class of the lot) as a number.</summary>
        public int Estate { get; init; }

        /// <summary>The security resilience of the lot's class, read from the game (estateData[estate].securityResilience).</summary>
        public float Resilience { get; init; }

        /// <summary>Education now (0 to 100) and where it is going (what the schools give).</summary>
        public float Education { get; init; }

        public float EducationTarget { get; init; }

        /// <summary>The police station of the lot (-1 = none), its service quality (0 to 100) and its usage.</summary>
        public int PoliceLot { get; init; } = -1;

        public float PoliceQuality { get; init; }

        public float PoliceUsage { get; init; }

        /// <summary>The pieces of the station's quality (quality = utilization × budget/100 × funding/100).</summary>
        public float PoliceUtilization { get; init; } = 100f;

        public float PoliceBudget { get; init; } = 100f;

        public float PoliceFunding { get; init; } = 100f;

        /// <summary>The security value of the lot (0 to 100): the game's alert comes below 20.</summary>
        public float Security { get; init; }

        /// <summary>The schools of a home. Lot -1 when it has none.</summary>
        public SchoolLink Elementary { get; init; } = new SchoolLink(-1, 0f, 0f, 0f);

        public SchoolLink HighSchool { get; init; } = new SchoolLink(-1, 0f, 0f, 0f);

        public SchoolLink University { get; init; } = new SchoolLink(-1, 0f, 0f, 0f);
    }

    /// <summary>The formula of the game's crime (LotUtils.ComputeAreaEffect), as far as the mod can read it.</summary>
    public static class CrimeMath
    {
        /// <summary>Security below this value is the game's alert; below <see cref="WatchSecurity"/> the lot is "to watch".</summary>
        public const float AlertSecurity = 20f;

        public const float WatchSecurity = 35f;

        /// <summary>The best police station takes at most this share of the crime of a lot.</summary>
        public const float MaxPoliceCut = 0.75f;

        /// <summary>At-risk lots closer than this belong to one zone.</summary>
        public const float ZoneLink = 250f;

        /// <summary>How easily a lot makes crime, 0 to 1: low resilience of its class and low education raise it.</summary>
        public static float V(float resilience, float education, bool isService = false)
        {
            float v = (1f - resilience) + (isService ? 0f : (0.5f - (education / 100f)) * 0.5f);
            return Math.Max(0f, Math.Min(1f, v));
        }

        /// <summary>Crime made by one lot: v squared, times its occupants, less what its police station takes.</summary>
        public static float Emission(CrimeInput c, float education, float policeQuality)
        {
            return Emission(c, education, c.PoliceLot >= 0, policeQuality);
        }

        public static float Emission(CrimeInput c, float education, bool hasPolice, float policeQuality)
        {
            return Emission(c, c.Resilience, education, hasPolice, policeQuality);
        }

        public static float Emission(CrimeInput c, float resilience, float education, bool hasPolice, float policeQuality)
        {
            float v = V(resilience, education);
            float police = hasPolice ? 1f - (Math.Max(0f, Math.Min(100f, policeQuality)) / 100f * MaxPoliceCut) : 1f;
            return v * v * c.Occupants / 225f * police;
        }

        /// <summary>The security of the worst building after steps that take this share (0 to 1) of the crime away.</summary>
        public static float SecurityAfter(float lowestSecurity, float combinedCut) => 100f - ((100f - lowestSecurity) * (1f - combinedCut));

        /// <summary>Distance up to which a lot makes crime around it: four times its radius.</summary>
        public static float Reach(float radius) => 4f * radius;

        /// <summary>The weight of a lot's crime at a distance: 1.2 at the lot, none at the reach.</summary>
        public static float Weight(float distance, float reach)
        {
            return reach > 0f && distance < reach ? 1.2f - (distance / reach) : 0f;
        }

        /// <summary>
        /// What the schools give a home: 0.5 elementary + 0.3 high school + 0.2 university. Each of the first two is
        /// quality × 0.8 + trip × 0.2 (0 without the school). The university counts its quality only. Without one the target is 80 at most.
        /// </summary>
        public static float EducationTarget(SchoolLink elementary, SchoolLink highSchool, SchoolLink university)
        {
            return (0.5f * Part(elementary)) + (0.3f * Part(highSchool)) + (0.2f * (university.Lot >= 0 ? university.Quality : 0f));
        }

        /// <summary>
        /// The game's service quality (LotUtils.GetServiceScore): the base (35 + 0.45 livability + 0.45 social mix less the big-city
        /// penalty), less what the places in use take (100 less the utilization), times the budget and the funding. For a police
        /// station the base is 100.
        /// </summary>
        public static float SchoolQuality(float baseScore, float utilization, float budget, float funding)
        {
            return Math.Max(0f, baseScore - (100f - utilization)) * budget / 100f * funding / 100f;
        }

        private static float Part(SchoolLink s) => s.Lot < 0 ? 0f : (s.Quality * 0.8f) + (s.Commute * 0.2f);
    }

    /// <summary>One thing that can lower the crime of an area.</summary>
    public enum CrimeAction
    {
        /// <summary>The education of the homes rises by itself to what the schools give.</summary>
        Wait,

        /// <summary>A linked school has no free places: give it room.</summary>
        SchoolRoom,

        /// <summary>A linked school has less than its full budget.</summary>
        SchoolBudget,

        /// <summary>Many homes have no elementary school, or a far one.</summary>
        NewElementary,

        /// <summary>Many homes have no high school, or a far one.</summary>
        NewHighSchool,

        /// <summary>A police station has less than its full budget.</summary>
        PoliceBudget,

        /// <summary>A police station is over its places: another one near.</summary>
        PoliceRoom,

        /// <summary>No police station serves the area.</summary>
        NewPolice,

        /// <summary>Many low-income homes: the middle class makes less crime.</summary>
        MiddleClass,
    }

    /// <summary>
    /// One step: the action, the share of the area's crime it takes away (0 to 1), the lot it is about (the school or the station;
    /// -1 when none) and the numbers of its text (whole numbers, without the building name and without the cut).
    /// </summary>
    public sealed record CrimeStep(CrimeAction Action, float Cut, int TargetLot, IReadOnlyList<object> Args);

    /// <summary>A group of lots with low security that are close to each other, and why.</summary>
    public sealed record CrimeZone(IReadOnlyList<CrimeInput> Members, Severity Level, float Emission,
        IReadOnlyList<(CrimeInput Lot, float Share)> TopEmitters, IReadOnlyList<CrimeStep> Steps, float SecurityAfter, float MinSecurity,
        bool PoliceAtBest = false);

    /// <summary>Lots at risk of the game's security alert, in zones. Numbers are approximate: the game blurs the spread in a shader.</summary>
    public sealed class CrimeOutlook
    {
        public static CrimeOutlook Empty { get; } = new();

        /// <summary>Most cards the panel shows for the zones.</summary>
        public const int MaxCards = 3;

        /// <summary>A lot that makes at least this share of the crime of its zone is a top emitter.</summary>
        public const float TopShare = 0.25f;

        /// <summary>A step that takes less than this share is not worth saying.</summary>
        public const float MinCut = 0.05f;

        /// <summary>Most steps of a card.</summary>
        public const int MaxSteps = 3;

        /// <summary>Zones, lowest security first.</summary>
        public IReadOnlyList<CrimeZone> Zones { get; init; } = Array.Empty<CrimeZone>();

        /// <summary>Lots with security below <see cref="CrimeMath.WatchSecurity"/>.</summary>
        public int AtRiskCount { get; init; }

        /// <summary>Lots with security below <see cref="CrimeMath.AlertSecurity"/>: the game's own alert count.</summary>
        public int AlertCount { get; init; }

        public Severity Level { get; init; } = Severity.Ok;

        public static CrimeOutlook Evaluate(IReadOnlyList<CrimeInput> lots, CrimeClasses classes = null)
        {
            if (lots == null || lots.Count == 0)
            {
                return Empty;
            }

            List<int> risk = new();
            for (int i = 0; i < lots.Count; i++)
            {
                if (lots[i].Security < CrimeMath.WatchSecurity)
                {
                    risk.Add(i);
                }
            }
            if (risk.Count == 0)
            {
                return Empty;
            }

            Grid riskGrid = new(CrimeMath.ZoneLink);
            foreach (int i in risk)
            {
                riskGrid.Add(i, lots[i].X, lots[i].Z);
            }

            float maxReach = lots.Max(l => CrimeMath.Reach(l.Radius));
            Grid allGrid = new(Math.Max(256f, maxReach));
            for (int i = 0; i < lots.Count; i++)
            {
                allGrid.Add(i, lots[i].X, lots[i].Z);
            }

            List<List<int>> groups = Link(lots, risk, riskGrid);
            Ctx ctx = new(classes, CityQuality(lots, l => l.Elementary), CityQuality(lots, l => l.HighSchool));
            List<CrimeZone> zones = groups.Select(g => Zone(lots, g, allGrid, ctx)).ToList();
            zones = zones.OrderBy(z => z.MinSecurity).ThenByDescending(z => z.Members.Count).ToList();
            return new CrimeOutlook
            {
                Zones = zones,
                AtRiskCount = risk.Count,
                AlertCount = risk.Count(i => lots[i].Security < CrimeMath.AlertSecurity),
                Level = zones.Max(z => z.Level),
            };
        }

        /// <summary>Union of the at-risk lots that are within <see cref="CrimeMath.ZoneLink"/> of each other.</summary>
        private static List<List<int>> Link(IReadOnlyList<CrimeInput> lots, List<int> risk, Grid grid)
        {
            Dictionary<int, int> parent = risk.ToDictionary(i => i, i => i);
            int Find(int i)
            {
                while (parent[i] != i)
                {
                    parent[i] = parent[parent[i]];
                    i = parent[i];
                }
                return i;
            }

            foreach (int i in risk)
            {
                foreach (int j in grid.Near(lots[i].X, lots[i].Z))
                {
                    if (j > i && Distance(lots[i], lots[j]) <= CrimeMath.ZoneLink)
                    {
                        parent[Find(j)] = Find(i);
                    }
                }
            }
            return risk.GroupBy(Find).Select(g => g.ToList()).ToList();
        }

        /// <summary>What a scenario needs besides the lots: the classes and the mean quality of each school type in the city.</summary>
        private sealed class Ctx
        {
            public Ctx(CrimeClasses classes, float elementary, float highSchool)
            {
                Classes = classes;
                Elementary = elementary;
                HighSchool = highSchool;
            }

            public CrimeClasses Classes { get; }

            public float Elementary { get; }

            public float HighSchool { get; }

            public bool CanMiddle => Classes != null && Classes.Resilience != null
                && Classes.Resilience.TryGetValue(Classes.Low, out float low) && Classes.Resilience.TryGetValue(Classes.Middle, out float middle) && middle > low;
        }

        /// <summary>One change of the area at a time, or all the kept ones together.</summary>
        private sealed class Scenario
        {
            public bool Educate;
            public readonly HashSet<int> SchoolRoom = new();
            public readonly HashSet<int> SchoolBudget = new();
            public readonly HashSet<int> PoliceBudget = new();
            public readonly HashSet<int> PoliceRoom = new();
            public bool NewElementary;
            public bool NewHighSchool;
            public bool NewPolice;
            public bool Middle;

            public bool ChangesSchools => SchoolRoom.Count > 0 || SchoolBudget.Count > 0 || NewElementary || NewHighSchool;

            public Scenario Copy()
            {
                Scenario c = new() { Educate = Educate, NewElementary = NewElementary, NewHighSchool = NewHighSchool, NewPolice = NewPolice, Middle = Middle };
                c.SchoolRoom.UnionWith(SchoolRoom);
                c.SchoolBudget.UnionWith(SchoolBudget);
                c.PoliceBudget.UnionWith(PoliceBudget);
                c.PoliceRoom.UnionWith(PoliceRoom);
                return c;
            }
        }

        /// <summary>The mean quality of the schools of one type that homes are linked to, over the whole city. Zero when none.</summary>
        private static float CityQuality(IReadOnlyList<CrimeInput> lots, Func<CrimeInput, SchoolLink> pick)
        {
            Dictionary<int, float> schools = new();
            foreach (CrimeInput l in lots)
            {
                SchoolLink s = pick(l);
                if (l.IsHome && s.Lot >= 0)
                {
                    schools[s.Lot] = s.Quality;
                }
            }
            return schools.Count == 0 ? 0f : schools.Values.Average();
        }

        private static SchoolLink Adjust(SchoolLink link, Scenario s, bool elementary, float cityQuality)
        {
            bool added = elementary ? s.NewElementary : s.NewHighSchool;
            if (link.Lot < 0 || link.Commute < 60f)
            {
                return added && cityQuality > 0f ? new SchoolLink(0, Math.Max(link.Lot >= 0 ? link.Quality : 0f, cityQuality), 0f, 90f) : link;
            }

            if (link.Base <= 0f)
            {
                return link;
            }

            float old = CrimeMath.SchoolQuality(link.Base, link.Utilization, link.Budget, link.Funding);
            float now = CrimeMath.SchoolQuality(link.Base, s.SchoolRoom.Contains(link.Lot) ? 100f : link.Utilization,
                s.SchoolBudget.Contains(link.Lot) ? 100f : link.Budget, link.Funding);
            return link with { Quality = Math.Max(0f, Math.Min(100f, link.Quality + (now - old))) };
        }

        /// <summary>Crime of one lot under a scenario.</summary>
        private static float Emit(CrimeInput l, Scenario s, Ctx ctx)
        {
            float education = l.Education;
            if (l.IsHome && s.Educate)
            {
                float target = l.EducationTarget;
                if (s.ChangesSchools)
                {
                    target += CrimeMath.EducationTarget(Adjust(l.Elementary, s, true, ctx.Elementary), Adjust(l.HighSchool, s, false, ctx.HighSchool), l.University)
                        - CrimeMath.EducationTarget(l.Elementary, l.HighSchool, l.University);
                }
                education = Math.Max(education, target);
            }

            bool hasPolice = l.PoliceLot >= 0;
            float quality = l.PoliceQuality;
            if (hasPolice)
            {
                bool room = s.PoliceRoom.Contains(l.PoliceLot);
                bool budget = s.PoliceBudget.Contains(l.PoliceLot);
                if (room || budget)
                {
                    float old = CrimeMath.SchoolQuality(100f, l.PoliceUtilization, l.PoliceBudget, l.PoliceFunding);
                    float now = CrimeMath.SchoolQuality(100f, room ? 100f : l.PoliceUtilization, budget ? 100f : l.PoliceBudget, l.PoliceFunding);
                    quality = Math.Max(0f, Math.Min(100f, quality + (now - old)));
                }
            }
            else if (s.NewPolice)
            {
                hasPolice = true;
                quality = 100f;
            }

            float resilience = l.Resilience;
            if (s.Middle && ctx.CanMiddle && l.Estate == ctx.Classes.Low)
            {
                resilience = ctx.Classes.Resilience[ctx.Classes.Middle];
            }
            return CrimeMath.Emission(l, resilience, education, hasPolice, quality);
        }

        private static bool IsFree(CrimeAction a) => a is CrimeAction.Wait or CrimeAction.MiddleClass;   // A budget raise costs money each month

        private static CrimeZone Zone(IReadOnlyList<CrimeInput> lots, List<int> memberIndices, Grid grid, Ctx ctx)
        {
            List<CrimeInput> members = memberIndices.Select(i => lots[i]).OrderBy(m => m.Security).ToList();

            // The crime that reaches the members: each lot near them with its total weight over the members.
            Dictionary<int, float> weight = new();
            foreach (CrimeInput m in members)
            {
                foreach (int j in grid.Near(m.X, m.Z))
                {
                    float w = CrimeMath.Weight(Distance(m, lots[j]), CrimeMath.Reach(lots[j].Radius));
                    if (w > 0f)
                    {
                        weight[j] = weight.TryGetValue(j, out float old) ? old + w : w;
                    }
                }
            }

            List<(CrimeInput Lot, float W)> near = weight.Select(p => (lots[p.Key], p.Value)).ToList();
            float Total(Scenario s) => near.Sum(n => Emit(n.Lot, s, ctx) * n.W);

            Scenario none = new();
            Scenario waited = new() { Educate = true };
            float e0 = Total(none);
            List<CrimeStep> steps = new();
            float eb = e0;
            if (e0 > 0f)
            {
                eb = Total(waited);
                List<CrimeInput> homes = members.Where(m => m.IsHome).ToList();

                // Cut of one change on top of the education that rises by itself.
                float CutOf(Scenario s) => (eb - Total(s)) / e0;
                void Add(CrimeAction action, float cut, int lot, params object[] args)
                {
                    if (cut >= MinCut)
                    {
                        steps.Add(new CrimeStep(action, cut, lot, args));
                    }
                }

                // The best of some schools or stations, each changed alone.
                void BestOf(CrimeAction action, IEnumerable<(int Lot, int Arg)> candidates, Action<Scenario, int> change)
                {
                    (int Lot, int Arg) best = (-1, 0);
                    float bestCut = 0f;
                    foreach ((int Lot, int Arg) c in candidates)
                    {
                        Scenario s = waited.Copy();
                        change(s, c.Lot);
                        float cut = CutOf(s);
                        if (cut > bestCut)
                        {
                            bestCut = cut;
                            best = c;
                        }
                    }
                    if (best.Lot >= 0)
                    {
                        Add(action, bestCut, best.Lot, best.Arg);
                    }
                }

                if (homes.Count > 0 && homes.Average(h => h.EducationTarget - h.Education) > 5f)
                {
                    Add(CrimeAction.Wait, (e0 - eb) / e0, -1, Rounding.Whole(homes.Average(h => h.Education)),
                        Rounding.Whole(homes.Average(h => Math.Max(h.Education, h.EducationTarget))));
                }

                // Schools the homes around use, the ones with most people first.
                Dictionary<int, SchoolLink> schools = new();
                Dictionary<int, int> people = new();
                foreach ((CrimeInput lot, float _) in near)
                {
                    if (!lot.IsHome)
                    {
                        continue;
                    }
                    foreach (SchoolLink s in new[] { lot.Elementary, lot.HighSchool })
                    {
                        if (s.Lot >= 0)
                        {
                            schools[s.Lot] = s;
                            people[s.Lot] = (people.TryGetValue(s.Lot, out int n) ? n : 0) + lot.Occupants;
                        }
                    }
                }
                IEnumerable<SchoolLink> top6 = schools.Values.OrderByDescending(s => people[s.Lot]).Take(6).ToList();
                BestOf(CrimeAction.SchoolRoom, top6.Where(s => s.Base > 0f && s.Utilization < 100f).Select(s => (s.Lot, Rounding.Whole(s.Usage * 100f))),
                    (s, lot) => s.SchoolRoom.Add(lot));
                BestOf(CrimeAction.SchoolBudget, top6.Where(s => s.Base > 0f && s.Budget < 100f).Select(s => (s.Lot, Rounding.Whole(s.Budget))),
                    (s, lot) => s.SchoolBudget.Add(lot));

                if (homes.Count > 0)
                {
                    if (ctx.Elementary > 0f && NeedsSchool(homes, l => l.Elementary))
                    {
                        Scenario s = waited.Copy();
                        s.NewElementary = true;
                        Add(CrimeAction.NewElementary, CutOf(s), -1);
                    }
                    if (ctx.HighSchool > 0f && NeedsSchool(homes, l => l.HighSchool))
                    {
                        Scenario s = waited.Copy();
                        s.NewHighSchool = true;
                        Add(CrimeAction.NewHighSchool, CutOf(s), -1);
                    }
                }

                // Stations that serve the lots around, the busiest first.
                Dictionary<int, CrimeInput> stations = new();
                Dictionary<int, int> served = new();
                foreach ((CrimeInput lot, float _) in near)
                {
                    if (lot.PoliceLot >= 0)
                    {
                        stations[lot.PoliceLot] = lot;
                        served[lot.PoliceLot] = (served.TryGetValue(lot.PoliceLot, out int n) ? n : 0) + lot.Occupants;
                    }
                }
                IEnumerable<CrimeInput> top4 = stations.Values.OrderByDescending(l => served[l.PoliceLot]).Take(4).ToList();
                BestOf(CrimeAction.PoliceBudget, top4.Where(l => l.PoliceBudget < 100f).Select(l => (l.PoliceLot, Rounding.Whole(l.PoliceBudget))),
                    (s, lot) => s.PoliceBudget.Add(lot));
                BestOf(CrimeAction.PoliceRoom, top4.Where(l => l.PoliceUtilization < 100f).Select(l => (l.PoliceLot, Rounding.Whole(l.PoliceUsage * 100f))),
                    (s, lot) => s.PoliceRoom.Add(lot));
                if (members.Any(m => m.PoliceLot < 0))
                {
                    Scenario s = waited.Copy();
                    s.NewPolice = true;
                    Add(CrimeAction.NewPolice, CutOf(s), -1);
                }

                int occupants = members.Sum(m => m.Occupants);
                int low = ctx.CanMiddle ? members.Where(m => m.Estate == ctx.Classes.Low).Sum(m => m.Occupants) : 0;
                if (occupants > 0 && low >= 0.3f * occupants && ctx.CanMiddle)
                {
                    Scenario s = waited.Copy();
                    s.Middle = true;
                    Add(CrimeAction.MiddleClass, CutOf(s), -1, Rounding.Whole(100f * low / occupants));
                }
            }

            // Biggest cut first; at the same cut what costs nothing comes first.
            steps = steps.OrderByDescending(x => x.Cut).ThenByDescending(x => IsFree(x.Action)).Take(MaxSteps).ToList();

            // The lots that make the crime of the area.
            List<(CrimeInput Lot, float Share)> top = e0 <= 0f
                ? new List<(CrimeInput, float)>()
                : near.Select(n => (n.Lot, Share: Emit(n.Lot, none, ctx) * n.W / e0))
                    .Where(p => p.Share >= TopShare)
                    .OrderByDescending(p => p.Share)
                    .Take(3)
                    .ToList();

            float combined = 0f;
            if (e0 > 0f)
            {
                Scenario all = waited.Copy();
                foreach (CrimeStep step in steps)
                {
                    switch (step.Action)
                    {
                        case CrimeAction.SchoolRoom: all.SchoolRoom.Add(step.TargetLot); break;
                        case CrimeAction.SchoolBudget: all.SchoolBudget.Add(step.TargetLot); break;
                        case CrimeAction.NewElementary: all.NewElementary = true; break;
                        case CrimeAction.NewHighSchool: all.NewHighSchool = true; break;
                        case CrimeAction.PoliceBudget: all.PoliceBudget.Add(step.TargetLot); break;
                        case CrimeAction.PoliceRoom: all.PoliceRoom.Add(step.TargetLot); break;
                        case CrimeAction.NewPolice: all.NewPolice = true; break;
                        case CrimeAction.MiddleClass: all.Middle = true; break;
                    }
                }
                combined = Math.Max(0f, Math.Min(1f, 1f - (Total(all) / e0)));
            }

            bool policeAtBest = members.All(m => m.PoliceLot >= 0 && m.PoliceQuality >= 90f);
            Severity level = members.Any(m => m.Security < CrimeMath.AlertSecurity) ? Severity.Warning : Severity.Watch;
            return new CrimeZone(members, level, e0, top, steps, CrimeMath.SecurityAfter(members[0].Security, combined), members[0].Security, policeAtBest);
        }

        /// <summary>At least a fifth of the homes have no school of the type, or a trip that scores under 60.</summary>
        private static bool NeedsSchool(List<CrimeInput> homes, Func<CrimeInput, SchoolLink> pick)
        {
            int without = homes.Count(h => pick(h).Lot < 0);
            if (without >= 0.2f * homes.Count)
            {
                return true;
            }
            List<SchoolLink> linked = homes.Select(pick).Where(s => s.Lot >= 0).ToList();
            return linked.Count > 0 && linked.Average(s => s.Commute) < 60f;
        }

        private static float Distance(CrimeInput a, CrimeInput b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt((dx * dx) + (dz * dz));
        }

        /// <summary>A grid of square cells: the lots within one cell of a point.</summary>
        private sealed class Grid
        {
            private readonly float cell;
            private readonly Dictionary<(int, int), List<int>> cells = new();

            public Grid(float cell)
            {
                this.cell = cell;
            }

            public void Add(int index, float x, float z)
            {
                (int, int) key = Key(x, z);
                if (!cells.TryGetValue(key, out List<int> list))
                {
                    cells[key] = list = new List<int>();
                }
                list.Add(index);
            }

            public IEnumerable<int> Near(float x, float z)
            {
                (int cx, int cz) = Key(x, z);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (cells.TryGetValue((cx + dx, cz + dz), out List<int> list))
                        {
                            foreach (int i in list)
                            {
                                yield return i;
                            }
                        }
                    }
                }
            }

            private (int, int) Key(float x, float z) => ((int)Math.Floor(x / cell), (int)Math.Floor(z / cell));
        }
    }
}
