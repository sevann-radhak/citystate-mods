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
        /// <summary>The game's utilization (LotUtils.GetServiceUtilization): clamp(200 - 100 x users / capacity, 0, 100). Up to full: 100; at twice full: 0.</summary>
        public static float Utilization(float users, float capacity) =>
            capacity <= 0f || users <= 0f ? 100f : Math.Max(0f, Math.Min(100f, 200f - (100f * users / capacity)));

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

        /// <summary>1.3.0: police stations near the area are switched off. Args: count, lots of the stations (int[]).</summary>
        SwitchOnPolice,

        /// <summary>1.3.0: the city funding of the police (budget panel) is below 100 %. Args: the funding now.</summary>
        PoliceFunding,

        /// <summary>1.3.0: the city funding of education (budget panel) is below 100 % for the schools of the homes. Args: the funding now.</summary>
        EducationFunding,

        /// <summary>1.3.0: the university of the homes has a budget below 100 % (20 % of the education target). Args: its budget.</summary>
        UniversityBudget,
    }

    /// <summary>A built police station that is switched off (1.3.0): where it is and its places.</summary>
    public sealed record OffStation(int Lot, float X, float Z, float Capacity, float Jobs = 0f);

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

        /// <summary>Diagnostics (1.3.0): per zone, the switched-off stations near it and the cut of switching them on. Last evaluation.</summary>
        public static string SwitchOnTrace { get; private set; } = string.Empty;

        [System.ThreadStatic] private static System.Text.StringBuilder traceBuilder;
        private static System.Text.StringBuilder trace => traceBuilder ??= new System.Text.StringBuilder();

        /// <summary>Most steps of a card.</summary>
        public const int MaxSteps = 3;

        /// <summary>Zones, lowest security first.</summary>
        public IReadOnlyList<CrimeZone> Zones { get; init; } = Array.Empty<CrimeZone>();

        /// <summary>Lots with security below <see cref="CrimeMath.WatchSecurity"/>.</summary>
        public int AtRiskCount { get; init; }

        /// <summary>Lots with security below <see cref="CrimeMath.AlertSecurity"/>: the game's own alert count.</summary>
        public int AlertCount { get; init; }

        public Severity Level { get; init; } = Severity.Ok;

        public static CrimeOutlook Evaluate(IReadOnlyList<CrimeInput> lots, CrimeClasses classes = null, float newPoliceCapacity = 0f,
            IReadOnlyList<OffStation> offStations = null)
        {
            SwitchOnTrace = string.Empty;   // 1.3.0: never keep the line of an earlier city or scan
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
            Ctx ctx = new(classes, CityQuality(lots, l => l.Elementary), CityQuality(lots, l => l.HighSchool)) { NewPoliceCapacity = newPoliceCapacity, OffStations = offStations ?? Array.Empty<OffStation>() };
            trace.Clear();
            List<CrimeZone> zones = groups.Select(g => Zone(lots, g, allGrid, ctx)).ToList();
            SwitchOnTrace = trace.ToString();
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

            /// <summary>Places of a new police station of one block (the Plan's size). 0 when unknown: full quality.</summary>
            public float NewPoliceCapacity { get; init; }

            /// <summary>Police stations that are switched off (1.3.0).</summary>
            public IReadOnlyList<OffStation> OffStations { get; init; } = Array.Empty<OffStation>();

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
            public readonly HashSet<int> NewPoliceLots = new();
            public float NewPoliceQuality;
            public readonly Dictionary<int, float> SwitchedOn = new();
            public bool Middle;
            public bool FundPolice;
            public bool FundSchools;
            public readonly HashSet<int> UniversityBudget = new();

            public bool ChangesSchools => SchoolRoom.Count > 0 || SchoolBudget.Count > 0 || NewElementary || NewHighSchool || FundSchools || UniversityBudget.Count > 0;

            public Scenario Copy()
            {
                Scenario c = new() { Educate = Educate, NewElementary = NewElementary, NewHighSchool = NewHighSchool, NewPolice = NewPolice, NewPoliceQuality = NewPoliceQuality, Middle = Middle, FundPolice = FundPolice, FundSchools = FundSchools };
                c.NewPoliceLots.UnionWith(NewPoliceLots);
                foreach (KeyValuePair<int, float> p in SwitchedOn)
                {
                    c.SwitchedOn[p.Key] = p.Value;
                }
                c.SchoolRoom.UnionWith(SchoolRoom);
                c.SchoolBudget.UnionWith(SchoolBudget);
                c.PoliceBudget.UnionWith(PoliceBudget);
                c.PoliceRoom.UnionWith(PoliceRoom);
                c.UniversityBudget.UnionWith(UniversityBudget);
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
                s.SchoolBudget.Contains(link.Lot) ? 100f : link.Budget, s.FundSchools ? 100f : link.Funding);
            return link with { Quality = Math.Max(0f, Math.Min(100f, link.Quality + (now - old))) };
        }

        /// <summary>The university under a scenario (1.3.0): its budget and the education funding to 100 %.</summary>
        private static SchoolLink AdjustUniversity(SchoolLink link, Scenario s)
        {
            if (link.Lot < 0 || link.Base <= 0f)
            {
                return link;
            }
            float old = CrimeMath.SchoolQuality(link.Base, link.Utilization, link.Budget, link.Funding);
            float now = CrimeMath.SchoolQuality(link.Base, link.Utilization, s.UniversityBudget.Contains(link.Lot) ? 100f : link.Budget,
                s.FundSchools ? 100f : link.Funding);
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
                    target += CrimeMath.EducationTarget(Adjust(l.Elementary, s, true, ctx.Elementary), Adjust(l.HighSchool, s, false, ctx.HighSchool), AdjustUniversity(l.University, s))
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
                bool fund = s.FundPolice && l.PoliceFunding < 100f;
                if (room || budget || fund)
                {
                    float old = CrimeMath.SchoolQuality(100f, l.PoliceUtilization, l.PoliceBudget, l.PoliceFunding);
                    float now = CrimeMath.SchoolQuality(100f, room ? 100f : l.PoliceUtilization, budget ? 100f : l.PoliceBudget, fund ? 100f : l.PoliceFunding);
                    quality = Math.Max(0f, Math.Min(100f, quality + (now - old)));
                }
            }
            if (s.SwitchedOn.TryGetValue(l.LotIndex, out float on) && (!hasPolice || on > quality)
                && (!s.NewPolice || !s.NewPoliceLots.Contains(l.LotIndex) || on >= s.NewPoliceQuality))
            {
                // 1.3.0: a station that is off now serves the lot, at the quality its places give (when it is better than now).
                hasPolice = true;
                quality = on;
            }
            else if (!hasPolice && s.NewPolice && s.NewPoliceLots.Contains(l.LotIndex))
            {
                // 1.3.0: only lots within reach of the new station, at the quality its places give.
                hasPolice = true;
                quality = s.NewPoliceQuality;
            }

            float resilience = l.Resilience;
            if (s.Middle && ctx.CanMiddle && l.Estate == ctx.Classes.Low)
            {
                resilience = ctx.Classes.Resilience[ctx.Classes.Middle];
            }
            return CrimeMath.Emission(l, resilience, education, hasPolice, quality);
        }

        /// <summary>At the same cut for each ₼, a step on an existing building comes first when it cuts at least this share of the new building's cut.</summary>
        public const float ExistingShare = 0.5f;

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
            HashSet<int> newPoliceLots = new();
            Dictionary<int, float> switchedOn = new();
            float newPoliceQuality = 100f;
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

                // 1.3.0: the universities of the homes around (their budget) and the education funding (one value for the group).
                Dictionary<int, SchoolLink> universities = new();
                List<SchoolLink> allLinks = new();
                foreach ((CrimeInput lot, float _) in near)
                {
                    if (lot.IsHome)
                    {
                        if (lot.University.Lot >= 0)
                        {
                            universities[lot.University.Lot] = lot.University;
                        }
                        allLinks.Add(lot.Elementary);
                        allLinks.Add(lot.HighSchool);
                        allLinks.Add(lot.University);
                    }
                }
                BestOf(CrimeAction.UniversityBudget, universities.Values.Where(u => u.Base > 0f && u.Budget < 100f).Select(u => (u.Lot, Rounding.Whole(u.Budget))),
                    (s, lot) => s.UniversityBudget.Add(lot));
                List<SchoolLink> underfundedSchools = allLinks.Where(k => k.Lot >= 0 && k.Base > 0f && k.Funding < 100f).ToList();
                if (underfundedSchools.Count > 0)
                {
                    Scenario s = waited.Copy();
                    s.FundSchools = true;
                    Add(CrimeAction.EducationFunding, CutOf(s), -1, Rounding.Whole(underfundedSchools.Min(k => k.Funding)));
                }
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
                // 1.3.0: the city funding of the police (one value for all stations) to 100 %.
                List<CrimeInput> underfunded = near.Select(n => n.Lot).Where(l => l.PoliceLot >= 0 && l.PoliceFunding < 100f).ToList();
                if (underfunded.Count > 0)
                {
                    Scenario s = waited.Copy();
                    s.FundPolice = true;
                    Add(CrimeAction.PoliceFunding, CutOf(s), -1, Rounding.Whole(underfunded.Min(l => l.PoliceFunding)));
                }

                // 1.3.0: the stations that are off near the area, switched on, with their real places and reach.
                Dictionary<int, float> switched = SwitchOn(members, near.Select(n => n.Lot), ctx.OffStations, out int[] stationLots);
                trace.Append(" [" + members.Count + " lots: off " + ctx.OffStations.Count + ", near " + stationLots.Length + ", serve " + switched.Count
                    + (switched.Count > 0 ? ", quality " + switched.Values.Average().ToString("0", System.Globalization.CultureInfo.InvariantCulture) : string.Empty));
                if (switched.Count > 0)
                {
                    switchedOn = switched;
                    Scenario s = waited.Copy();
                    foreach (KeyValuePair<int, float> p in switched)
                    {
                        s.SwitchedOn[p.Key] = p.Value;
                    }
                    float onCut = CutOf(s);
                    trace.Append(", cut " + (onCut * 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%");
                    if (stationLots.Length > 1)
                    {
                        // One at a time (1.3.0): the station with the most cut for each job (the cost grows with the jobs) first.
                        // Owner's choice (1.3.0): the most cut per ₼ first; but when another station cuts almost double (1.8x or more), that one goes first.
                        var options = stationLots
                            .Select(lot => ctx.OffStations.First(o => o.Lot == lot))
                            .Select(st =>
                            {
                                Scenario single = waited.Copy();
                                foreach (KeyValuePair<int, float> p in SwitchOn(members, near.Select(n => n.Lot), new[] { st }, out _))
                                {
                                    single.SwitchedOn[p.Key] = p.Value;
                                }
                                return (st.Lot, Cut: CutOf(single), st.Jobs);
                            })
                            .OrderByDescending(x => x.Cut / Math.Max(1f, x.Jobs))
                            .ThenByDescending(x => x.Cut)
                            .ToList();
                        int strong = options.FindIndex(x => x.Cut > options[0].Cut && x.Cut >= 1.8f * options[0].Cut);
                        var one = options[strong >= 0 ? strong : 0];
                        trace.Append(", best " + one.Lot + " cut " + (one.Cut * 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%");
                        Add(CrimeAction.SwitchOnPolice, one.Cut, one.Lot, 1, new[] { one.Lot }, stationLots.Length - 1);
                    }
                    else
                    {
                        Add(CrimeAction.SwitchOnPolice, onCut, stationLots.Length == 1 ? stationLots[0] : -1, stationLots.Length, stationLots, 0);
                    }
                }
                trace.Append(']');

                if (members.Any(m => m.PoliceLot < 0))
                {
                    // Use what exists first (1.3.0): the lots that the stations switched on serve need no new station.
                    (HashSet<int> covered, float quality) = NewStation(members.Where(m => !switchedOn.ContainsKey(m.LotIndex)), near.Select(n => n.Lot), ctx.NewPoliceCapacity);
                    newPoliceLots = covered;
                    newPoliceQuality = quality;
                    if (covered.Count > 0)
                    {
                        Scenario s = waited.Copy();
                        s.NewPolice = true;
                        s.NewPoliceLots.UnionWith(covered);
                        s.NewPoliceQuality = quality;
                        Add(CrimeAction.NewPolice, CutOf(s), -1);
                    }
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
                        case CrimeAction.NewPolice: all.NewPolice = true; all.NewPoliceLots.UnionWith(newPoliceLots); all.NewPoliceQuality = newPoliceQuality; break;
                        case CrimeAction.MiddleClass: all.Middle = true; break;
                        case CrimeAction.PoliceFunding: all.FundPolice = true; break;
                        case CrimeAction.EducationFunding: all.FundSchools = true; break;
                        case CrimeAction.UniversityBudget: all.UniversityBudget.Add(step.TargetLot); break;
                        case CrimeAction.SwitchOnPolice:
                            foreach (KeyValuePair<int, float> p in switchedOn)
                            {
                                all.SwitchedOn[p.Key] = p.Value;
                            }
                            break;
                    }
                }
                combined = Math.Max(0f, Math.Min(1f, 1f - (Total(all) / e0)));
            }

            bool policeAtBest = members.All(m => m.PoliceLot >= 0 && m.PoliceQuality >= 90f);
            Severity level = members.Any(m => m.Security < CrimeMath.AlertSecurity) ? Severity.Warning : Severity.Watch;
            return new CrimeZone(members, level, e0, top, steps, CrimeMath.SecurityAfter(members[0].Security, combined), members[0].Security, policeAtBest);
        }

        /// <summary>A new police station reaches lots this close (m) to its site.</summary>
        public const float NewPoliceReach = 400f;

        /// <summary>
        /// The lots a new police station would serve and its quality (1.3.0). Site: the member without police that has the most
        /// people without police within <see cref="NewPoliceReach"/>. Served: the lots without police within that reach. Quality:
        /// the game's rule for a full building (places / users, at most 100 %), like a budget or room step. Capacity 0: 100 %.
        /// </summary>
        public static (HashSet<int> Lots, float Quality) NewStation(IEnumerable<CrimeInput> members, IEnumerable<CrimeInput> around, float capacity)
        {
            List<CrimeInput> without = around.Where(l => l.PoliceLot < 0).ToList();
            float reach2 = NewPoliceReach * NewPoliceReach;
            List<CrimeInput> best = new();
            int bestPeople = -1;
            foreach (CrimeInput site in members.Where(m => m.PoliceLot < 0))
            {
                List<CrimeInput> served = without.Where(l => ((l.X - site.X) * (l.X - site.X)) + ((l.Z - site.Z) * (l.Z - site.Z)) <= reach2).ToList();
                int people = served.Sum(l => l.Occupants);
                if (people > bestPeople)
                {
                    best = served;
                    bestPeople = people;
                }
            }

            HashSet<int> lots = new(best.Select(l => l.LotIndex));
            float users = Math.Max(0, bestPeople);
            float utilization = CrimeMath.Utilization(users, capacity);
            return (lots, CrimeMath.SchoolQuality(100f, utilization, 100f, 100f));
        }

        /// <summary>A lot that can gain from a station: no police, or police quality below 100.</summary>
        private static bool Weak(CrimeInput l) => l.PoliceLot < 0 || l.PoliceQuality < 100f;

        /// <summary>
        /// The lots without police that the switched-off stations would serve, with the quality each gives (1.3.0): a station counts
        /// when a member without police is within <see cref="NewPoliceReach"/> of it; it serves the lots without police in that reach,
        /// at places / users (at most 100 %). A lot reached by two stations takes the better one.
        /// </summary>
        public static Dictionary<int, float> SwitchOn(IEnumerable<CrimeInput> members, IEnumerable<CrimeInput> around, IReadOnlyList<OffStation> stations,
            out int[] stationLots)
        {
            Dictionary<int, float> result = new();
            List<int> used = new();
            float reach2 = NewPoliceReach * NewPoliceReach;
            // A lot can gain when it has no police or a police quality below 100 (the game may give it a station that is far or full).
            List<CrimeInput> without = around.Where(Weak).ToList();
            List<CrimeInput> lonely = members.Where(Weak).ToList();
            foreach (OffStation st in stations ?? Array.Empty<OffStation>())
            {
                bool In(CrimeInput l) => ((l.X - st.X) * (l.X - st.X)) + ((l.Z - st.Z) * (l.Z - st.Z)) <= reach2;
                if (!lonely.Any(In))
                {
                    continue;
                }
                List<CrimeInput> served = without.Where(In).ToList();
                float users = served.Sum(l => l.Occupants);
                float utilization = CrimeMath.Utilization(users, st.Capacity);
                float quality = CrimeMath.SchoolQuality(100f, utilization, 100f, 100f);
                served = served.Where(l => l.PoliceLot < 0 || l.PoliceQuality < quality).ToList();
                if (served.Count == 0)
                {
                    continue;
                }
                foreach (CrimeInput l in served)
                {
                    result[l.LotIndex] = result.TryGetValue(l.LotIndex, out float q) ? Math.Max(q, quality) : quality;
                }
                used.Add(st.Lot);
            }
            stationLots = used.ToArray();
            return result;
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
