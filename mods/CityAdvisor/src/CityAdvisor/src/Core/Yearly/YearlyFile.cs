using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Outside;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>Puts the event watch and the papers into history.json and back. What is damaged is left out, never trusted. Pure logic.</summary>
    public static class YearlyFile
    {
        private const int Services = 8;
        private const int BuildingParts = 5;   // Lot, type, floors, x and z

        public static void Save(HistoryFile file, EventWatch watch, YearArchive papers)
        {
            if (watch.LastMonth.HasValue)
            {
                file.watch = new HistoryWatch
                {
                    month = watch.LastMonth, mark = watch.Mark, debt = watch.HadDebt, bankrupt = watch.Bankrupt, red = watch.MonthsInRed,
                    buildings = watch.Buildings?.SelectMany(b => new[] { b.Key, b.Value.Type, b.Value.Floors, b.Value.X, b.Value.Z }).ToList(),
                    types = watch.Types.ToList(), lines = watch.Lines?.ToList(), ferries = watch.Ferries?.ToList(), ferrySource = watch.FerrySource,
                };
            }
            file.events = watch.Events.Select(Saved).ToList();
            file.papers = papers.Editions.Select(e => new HistoryPaper
            {
                year = e.Year, read = e.Read, bankrupt = e.Bankrupt,
                values = e.Values.SelectMany(v => new double?[] { (int)v.Topic, v.Start, v.End }).ToList(),
                residents = e.Residents.ToList(), cashStart = e.CashStart, cashEnd = e.CashEnd, flow = e.MeanFlow, flowMonths = e.FlowMonths,
                redMonths = e.RedMonths, checks = e.Checks, problems = e.ProblemChecks.ToList(), critical = e.CriticalChecks.ToList(),
                events = e.Events.Select(Saved).ToList(),
                other = e.OtherRows.Select(r => new HistoryOther { id = r.Id, name = r.Name, value = r.Value, unit = r.Unit, good = r.Good }).ToList(),
            }).ToList();
        }

        public static void Restore(HistoryFile file, EventWatch watch, YearArchive papers)
        {
            HistoryWatch w = file.watch;
            List<int> b = w?.buildings;
            watch.Restore(file.events.Select(Read).Where(e => e != null).Take(EventWatch.MaxEvents),
                b != null && b.Count % BuildingParts == 0
                    ? Enumerable.Range(0, b.Count / BuildingParts).Select(i => i * BuildingParts).Select(i => (b[i], b[i + 1], b[i + 2], b[i + 3], b[i + 4])) : null, w?.types, w?.lines, w?.ferries, w?.ferrySource);
            watch.LastMonth = w?.month >= 0 ? w.month : null;
            watch.Mark = w?.mark;
            watch.HadDebt = w?.debt ?? false;
            watch.Bankrupt = w?.bankrupt ?? false;
            watch.MonthsInRed = Math.Max(0, w?.red ?? 0);
            papers.Clear();
            foreach (HistoryPaper p in file.papers)
            {
                if (EditionOf(p) is YearEdition edition)
                {
                    papers.Add(edition);
                }
            }
        }

        /// <summary>The levels of a sample: eight, 0 to 4. Else null.</summary>
        public static IReadOnlyList<int> LevelsOf(List<int> levels) =>
            levels != null && levels.Count == Services && levels.All(l => l >= 0 && l <= 4) ? levels : null;

        private static YearEdition EditionOf(HistoryPaper p)
        {
            if (p.year < 0 || p.values == null || p.values.Count % 3 != 0 || p.values.Any(v => !v.HasValue) || p.residents?.Count != CityCharts.Points
                || p.problems?.Count != Services || p.critical?.Count != Services || p.flowMonths < 0 || p.redMonths < 0 || p.checks < 0)
            {
                return null;
            }
            var values = new List<YearValue>();
            for (int i = 0; i < p.values.Count; i += 3)
            {
                var topic = (YearTopic)(int)p.values[i].Value;
                if (Enum.IsDefined(typeof(YearTopic), topic))
                {
                    values.Add(new YearValue(topic, p.values[i + 1].Value, p.values[i + 2].Value));
                }
            }
            return new YearEdition
            {
                Year = p.year, Read = p.read, Bankrupt = p.bankrupt, Values = values, Residents = p.residents.ToArray(), CashStart = p.cashStart, CashEnd = p.cashEnd,
                MeanFlow = p.flow, FlowMonths = p.flowMonths, RedMonths = p.redMonths, Checks = p.checks, ProblemChecks = p.problems, CriticalChecks = p.critical,
                Events = p.events.Select(Read).Where(e => e != null).ToList(),
                OtherRows = (p.other ?? new List<HistoryOther>()).Where(OtherIsValid)
                    .Select(o => new OutsideYearRow(o.id, o.name, o.value, o.unit, o.good)).ToList(),
            };
        }

        private static HistoryEvent Saved(CityEvent e) => new() { month = e.Month, kind = (int)e.Kind, subject = e.Subject, value = e.Value, text = e.Text, tag = e.Tag, same = e.Same };

        /// <summary>2.7.0: a saved figure with a known unit, a name, and a value that is not 0 and not too big.</summary>
        private static bool OtherIsValid(HistoryOther o) =>
            o != null && o.id != null && o.name != null && OutsideYear.Units.Contains(o.unit) && o.value != 0.0 && Math.Abs(o.value) <= HistoryValidation.MaxValue;

        /// <summary>Null for an event that is damaged or of a newer version.</summary>
        private static CityEvent Read(HistoryEvent e)
        {
            var kind = (CityEventKind)e.kind;
            if (e.month < 0 || !Enum.IsDefined(typeof(CityEventKind), kind) || Math.Abs(e.value) > HistoryValidation.MaxValue
                || (kind == CityEventKind.Record && !Enum.IsDefined(typeof(YearTopic), (YearTopic)e.subject)))
            {
                return null;
            }
            string text = OutsideEvents.Clean(e.text);
            return kind == CityEventKind.OtherMod && text == null ? null
                : new CityEvent(e.month, kind, e.subject, e.value, text, OutsideEvents.Clean(e.tag), OutsideEvents.Clean(e.same));
        }
    }
}
