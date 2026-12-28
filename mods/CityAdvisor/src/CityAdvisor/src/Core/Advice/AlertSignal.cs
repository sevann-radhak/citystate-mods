using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>The alert counts that other mods read through the data of the application domain. Only .NET types.</summary>
    public sealed class AlertSignal
    {
        public const string Slot = "citystate.advisor.alerts.v1";
        /// <summary>A problem that comes back sooner than this is not a new alert.</summary>
        public const float ReturnSeconds = 120f;

        private readonly HashSet<string> current = new();
        private readonly Dictionary<string, float> endedAt = new();
        private bool ready;
        private int city, services, critical, raised;

        /// <summary>One time, when the mod loads. The key stays until the game closes.</summary>
        public void Publish()
        {
            AppDomain.CurrentDomain.SetData(Slot, (Func<IDictionary<string, object>>)Read);
        }

        /// <summary>After each good scan. The first one of a city is the base: it raises nothing.</summary>
        public void Update(IReadOnlyList<Advice> advice, float now)
        {
            HashSet<string> next = new(advice.Where(a => a.IsProblem && a.Id != null).Select(a => a.Id));
            if (ready)
            {
                raised += next.Count(id => !current.Contains(id)
                    && !(endedAt.TryGetValue(id, out float ended) && now - ended < ReturnSeconds));
            }
            foreach (string id in current.Where(id => !next.Contains(id)))
            {
                endedAt[id] = now;
            }
            foreach (string id in next)
            {
                _ = endedAt.Remove(id);
            }
            current.Clear();
            current.UnionWith(next);
            ready = true;
            SetTotals(advice);
        }

        /// <summary>The totals only: a part of the mod was switched off and its cards are gone.</summary>
        public void Recount(IReadOnlyList<Advice> advice)
        {
            if (ready)
            {
                SetTotals(advice);
            }
        }

        /// <summary>No city. The raised count stays: it never goes down.</summary>
        public void Clear()
        {
            ready = false;
            city = services = critical = 0;
            current.Clear();
            endedAt.Clear();
        }

        public IDictionary<string, object> Read()
        {
            return new Dictionary<string, object>
            {
                ["ready"] = ready,
                ["total"] = city + services,
                ["city"] = city,
                ["services"] = services,
                ["critical"] = critical,
                ["raised"] = raised,
            };
        }

        private void SetTotals(IReadOnlyList<Advice> advice)
        {
            ProblemCounts.Totals t = ProblemCounts.Split(advice);
            city = t.City;
            services = t.Services;
            critical = advice.Count(a => a.Severity == Severity.Critical);
        }
    }
}
