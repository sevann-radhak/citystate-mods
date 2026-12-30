using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>What the wonders do in one monthly event: the notices, the fireworks size and the log lines.</summary>
    public sealed class WonderStep
    {
        public WonderStep()
        {
            Notices = new List<Notice>();
            Log = new List<string>();
        }

        public List<Notice> Notices { get; private set; }

        /// <summary>0 for no fireworks. The game launches one show with this size at most.</summary>
        public int FireworksStars { get; set; }

        public List<string> Log { get; private set; }
    }

    /// <summary>
    /// The monthly step of the world wonders. Pure code: no game types.
    /// The game gives the presence of each object; a read error is Unknown and never removes a record.
    /// </summary>
    public static class WonderMonth
    {
        /// <summary>
        /// Runs one month for every wonder of the catalog. <paramref name="showNotices"/> off hides the notices only:
        /// the records and the fireworks change as usual.
        /// </summary>
        public static WonderStep Run(RewardsState state, WonderCatalog catalog, int medalLevel, int month,
            Func<string, WonderPresence> presenceOf, bool showNotices, Func<string, LandmarkOpen> openOf = null, bool firstCheckMonth = false)
        {
            var step = new WonderStep();
            if (state == null || !state.Usable || catalog == null || month == -1) return step;
            if (presenceOf == null) throw new ArgumentNullException("presenceOf");

            // A city with no "newWonders" list yet (a 1.6 save, or no file) gets one card in its first step: the highest level.
            // firstCheckMonth: the levels of this month came from the history (undatedLevels), so they all arrive at once.
            bool firstStepAfterLoad = firstCheckMonth || !state.NewWondersKnown;
            state.NewWondersKnown = true;

            // First the records, the done and the gone rows of every entry; the due entries are collected in catalog order.
            var due = new List<WonderDefinition>();
            foreach (WonderDefinition def in catalog.Wonders)
            {
                if (RunOne(step, state, def, medalLevel, month, presenceOf(def.Id), showNotices, openOf)) due.Add(def);
            }
            if (due.Count == 0) return step;

            // Every due entry is asked and listed, with or without notices. Lower level first; catalog order inside a level.
            List<WonderDefinition> queue = due.OrderBy(d => d.Level).ToList();
            foreach (WonderDefinition def in queue)
            {
                if (!state.AskedWonders.Contains(def.Id)) state.AskedWonders.Add(def.Id);
                if (!state.NewWonders.Contains(def.Id)) state.NewWonders.Add(def.Id);
            }
            if (!showNotices) return step;

            List<WonderDefinition> cards = firstStepAfterLoad
                ? new List<WonderDefinition> { due.OrderByDescending(d => d.Level).First() }
                : queue;
            foreach (WonderDefinition def in cards)
            {
                step.Notices.Add(Wonder(NoticeKind.WonderReady, def));
                step.Log.Add("Wonder " + def.Id + ": the notice that it can be built is shown.");
            }
            return step;
        }

        /// <summary>
        /// One entry of one month. Returns true when the entry is due for its ready notice (the caller picks one of them).
        /// </summary>
        private static bool RunOne(WonderStep step, RewardsState state, WonderDefinition def, int medalLevel, int month,
            WonderPresence presence, bool showNotices, Func<string, LandmarkOpen> openOf)
        {
            WonderRecord record = WonderRules.Find(state, def.Id);

            if (presence == WonderPresence.Unknown) return false;

            if (record != null && presence == WonderPresence.Absent)
            {
                state.Wonders.Remove(record);
                if (showNotices) step.Notices.Add(Wonder(NoticeKind.WonderGone, def));
                step.Log.Add("Wonder " + def.Id + ": the object is gone, the record is removed.");
                return false;
            }

            if (record == null && presence == WonderPresence.Present)
            {
                state.Wonders.Add(new WonderRecord { Id = def.Id, StartMonth = -1 });
                if (!state.AskedWonders.Contains(def.Id)) state.AskedWonders.Add(def.Id);
                step.Log.Add("Wonder " + def.Id + ": the object is in the city, the start is not known.");
                return false;
            }

            // The month of the done notice does not look at open or closed: the done notice comes first.
            bool doneThisMonth = record != null && record.StartMonth >= 0 && def.BuildMonths > 0 && WonderRules.Elapsed(record, month) == def.BuildMonths;

            // R10: a real landmark that is complete and has a lot. Closed shows one notice; open again, no notice.
            if (record != null && !doneThisMonth && def.IsLandmark && def.IsReal && record.Lot != null && WonderRules.Complete(def, record, month) && openOf != null)
            {
                LandmarkOpen open = openOf(def.Id);
                if (open == LandmarkOpen.Closed && !record.Lot.Closed)
                {
                    record.Lot.Closed = true;
                    if (showNotices && state.Path == def.Path) step.Notices.Add(Wonder(NoticeKind.LandmarkClosed, def));
                    step.Log.Add("Wonder " + def.Id + ": closed by the game, its benefit stops.");
                }
                else if (open == LandmarkOpen.Open && record.Lot.Closed)
                {
                    record.Lot.Closed = false;
                    step.Log.Add("Wonder " + def.Id + ": open again, its benefit returns.");
                }
            }

            // A monument has no stages: no done notice and no fireworks.
            if (record != null && def.BuildMonths > 0 && record.StartMonth >= 0 && WonderRules.Elapsed(record, month) == def.BuildMonths)
            {
                if (showNotices) step.Notices.Add(Wonder(NoticeKind.WonderDone, def));
                step.FireworksStars = Math.Max(step.FireworksStars, NoticePlanner.ChapterGoldStars);
                step.Log.Add("Wonder " + def.Id + ": complete.");
                return false;
            }

            return record == null && ReadyNoticeDue(state, def, medalLevel);
        }

        /// <summary>
        /// No record, level reached, the path chosen when the entry needs one, and the notice was not shown before.
        /// A monument needs no path.
        /// </summary>
        private static bool ReadyNoticeDue(RewardsState state, WonderDefinition def, int medalLevel)
        {
            // A landmark gives its notice only in the month of its path (the active path).
            if (def.IsLandmark && state.Path != def.Path) return false;
            return PathsRules.EffectiveLevel(state, medalLevel) >= def.Level
                && (!def.NeedsPath || state.Path != null)
                && !state.AskedWonders.Contains(def.Id);
        }

        private static Notice Wonder(NoticeKind kind, WonderDefinition def)
        {
            return new Notice(kind, null, null, MedalLevel.None, def.Level, 0, 0, def.Id);
        }
    }
}
