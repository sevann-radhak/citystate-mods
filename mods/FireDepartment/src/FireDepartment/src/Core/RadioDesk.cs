using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Which radio calls the player wants.</summary>
    public enum RadioCalls { All = 0, AlarmOnly = 1, LargeOnly = 2 }

    /// <summary>How close the camera is: far from truck and fire, near one of them, or right behind a truck.</summary>
    public enum RadioTier { Far = 0, Near = 1, Close = 2 }

    /// <summary>The moments of a fire that are spoken. Closing is the answer of the dispatcher after CrewOut.</summary>
    public enum RadioMoment { Alarm = 0, Answer = 1, OnScene = 2, CrewOut = 3, Closing = 4 }

    public enum RadioVoice { Dispatch = 0, Crew = 1 }

    /// <summary>One recorded line: the voice and its number in the file of that voice, from 0.</summary>
    public readonly struct RadioTake
    {
        public RadioTake(RadioVoice voice, int line)
        {
            Voice = voice;
            Line = line;
        }

        public RadioVoice Voice { get; }

        public int Line { get; }
    }

    /// <summary>The volume and the player's filters of the radio. Sound only: never times, results or saves.</summary>
    public static class RadioRules
    {
        /// <summary>Lines in the file of each voice.</summary>
        public const int DispatchLines = 9, CrewLines = 9;

        public const double NearMetres = 300.0, CloseMetres = 60.0;

        /// <summary>Which tier the camera is in, from its distance to the nearest truck and the nearest fire.</summary>
        public static RadioTier TierOf(double truckMetres, double fireMetres)
        {
            if (truckMetres < CloseMetres) return RadioTier.Close;
            return truckMetres < NearMetres || fireMetres < NearMetres ? RadioTier.Near : RadioTier.Far;
        }

        /// <summary>The volume: the option of the player (0 to 3: 25 to 100 %) and the share of the tier.</summary>
        public static float Volume(int option, RadioTier tier)
        {
            float share = tier == RadioTier.Close ? 1f : tier == RadioTier.Near ? 0.7f : 0.3f;
            return (Math.Max(0, Math.Min(3, option)) + 1) * 0.25f * share;
        }

        /// <summary>True when this line is heard: far away only the alarm, and only what the player wants.</summary>
        public static bool Allows(RadioCalls calls, RadioTier tier, RadioMoment moment, FireLevel level)
        {
            if (tier == RadioTier.Far && moment != RadioMoment.Alarm) return false;
            if (calls == RadioCalls.AlarmOnly) return moment == RadioMoment.Alarm;
            return calls != RadioCalls.LargeOnly || level >= FireLevel.Large;
        }
    }

    /// <summary>
    /// Decides what the radio says. It hears of the fires and gives one line at a time. With many fires only the largest one
    /// speaks; of two of the same size, the one that speaks already, then the older one. A line that waits too long is dropped.
    /// Real seconds that stand still in a pause. No memory is made while nothing happens.
    /// </summary>
    public sealed class RadioDesk
    {
        /// <summary>At least this many seconds between two alarm calls.</summary>
        public const double AlarmGap = 20.0;

        /// <summary>A line that waits longer than this is not said.</summary>
        public const double MostWait = 12.0;

        /// <summary>Quiet seconds after a line.</summary>
        public const double Breath = 0.6;

        private const int QueueLength = 4;
        private const int MajorLine = 6;

        private sealed class Known
        {
            public ActiveFire Fire;
            public BuildingKind Kind;
            public bool Answered, OnScene;
        }

        private struct Call
        {
            public ActiveFire Fire;
            public BuildingKind Kind;
            public RadioMoment Moment;
            public bool Last; // after the fire: it stays in the queue when another fire speaks
            public double Since;
        }

        private readonly IDice dice;
        private readonly List<Known> known = new List<Known>();
        private readonly List<Call> queue = new List<Call>();
        private readonly int[] lastLine = { -1, -1, -1, -1, -1 }; // by moment
        private ActiveFire speaker;
        private double clock, lastAlarm = double.NegativeInfinity, lastBusy = double.NegativeInfinity;

        public RadioDesk(IDice dice)
        {
            this.dice = dice ?? throw new ArgumentNullException(nameof(dice));
        }

        /// <summary>Lines that wait.</summary>
        public int Waiting => queue.Count;

        /// <summary>Forgets all fires and lines, for another city.</summary>
        public void Clear()
        {
            known.Clear();
            queue.Clear();
            speaker = null;
            lastAlarm = lastBusy = double.NegativeInfinity;
            for (int i = 0; i < lastLine.Length; i++) lastLine[i] = -1;
        }

        /// <summary>The radio is off: what waits is not said. The fires stay known, so nothing is told twice.</summary>
        public void Silence() => queue.Clear();

        public void Advance(double seconds)
        {
            if (seconds > 0.0) clock += seconds;
        }

        /// <summary>A new fire that has a crew to call. It is in <paramref name="active"/> already.</summary>
        public void Alarm(ActiveFire fire, BuildingKind kind, IReadOnlyList<ActiveFire> active)
        {
            if (!Speaks(fire) || Find(fire) != null) return;
            known.Add(new Known { Fire = fire, Kind = kind });
            Choose(active);
            if (speaker == fire) Add(fire, kind, RadioMoment.Alarm, false);
        }

        /// <summary>Each frame: the trucks that leave and arrive. A fire that was not announced, as after a load, tells only what comes next.</summary>
        public void Watch(IReadOnlyList<ActiveFire> active)
        {
            for (int i = known.Count - 1; i >= 0; i--)
            {
                if (Contains(active, known[i].Fire)) continue;
                Drop(known[i].Fire);
                known.RemoveAt(i);
            }
            for (int i = 0; i < active.Count; i++)
            {
                ActiveFire fire = active[i];
                if (!Speaks(fire) || Find(fire) != null) continue;
                known.Add(new Known { Fire = fire, Answered = Left(fire), OnScene = fire.Phase >= FirePhase.CrewArrived });
            }
            Choose(active);
            for (int i = 0; i < known.Count; i++)
            {
                Known entry = known[i];
                ActiveFire fire = entry.Fire;
                if (fire.Phase == FirePhase.Lost)
                {
                    Drop(fire);
                    entry.Answered = entry.OnScene = true;
                    continue;
                }
                if (!entry.Answered && Left(fire))
                {
                    entry.Answered = true;
                    if (speaker == fire) Add(fire, entry.Kind, RadioMoment.Answer, false);
                }
                if (!entry.OnScene && fire.Phase == FirePhase.CrewArrived)
                {
                    entry.OnScene = true;
                    if (speaker != fire) continue;
                    Drop(fire); // the trucks are there: what waits is old news
                    Add(fire, entry.Kind, RadioMoment.OnScene, false);
                }
            }
        }

        /// <summary>A fire is over and is not in <paramref name="active"/> any more.</summary>
        public void Ended(ActiveFire fire, FireOutcome outcome, IReadOnlyList<ActiveFire> active)
        {
            Known entry = Find(fire);
            if (entry == null) return;
            known.Remove(entry);
            Drop(fire);
            ActiveFire other = Largest(active, fire);
            bool speaks = speaker == fire || other == null || other.Level < fire.Level;
            if (speaker == fire) speaker = null;
            // Fire out: only when a crew was there to say so.
            if (!speaks || outcome == FireOutcome.Lost || fire.NoCover != NoCover.None || fire.Elapsed < fire.Arrival) return;
            Add(fire, entry.Kind, RadioMoment.CrewOut, true);
            Add(fire, entry.Kind, RadioMoment.Closing, true);
        }

        /// <summary>
        /// The next line to play. <paramref name="busy"/>: a line plays now. False when there is nothing to say now; a line that
        /// the player does not want, or that is too old, is dropped.
        /// </summary>
        public bool TryNext(bool busy, RadioCalls calls, RadioTier tier, out RadioTake take, out RadioMoment moment)
        {
            take = default;
            moment = default;
            if (busy)
            {
                lastBusy = clock;
                return false;
            }
            if (clock - lastBusy < Breath) return false;
            while (queue.Count > 0)
            {
                Call call = queue[0];
                queue.RemoveAt(0);
                if (clock - call.Since > MostWait || !RadioRules.Allows(calls, tier, call.Moment, call.Fire.Level)) continue;
                if (call.Moment == RadioMoment.Alarm)
                {
                    if (clock - lastAlarm < AlarmGap) continue;
                    lastAlarm = clock;
                }
                moment = call.Moment;
                take = Take(call);
                return true;
            }
            return false;
        }

        private RadioTake Take(Call call)
        {
            switch (call.Moment)
            {
                case RadioMoment.Alarm:
                    if (call.Fire.Level >= FireLevel.Large && lastLine[0] != MajorLine) return Line(RadioVoice.Dispatch, call.Moment, MajorLine, 1);
                    if (call.Kind == BuildingKind.Home) return Line(RadioVoice.Dispatch, call.Moment, 0, 2);
                    if (call.Kind == BuildingKind.Shop) return Line(RadioVoice.Dispatch, call.Moment, 2, 2);
                    return Line(RadioVoice.Dispatch, call.Moment, call.Kind == BuildingKind.Factory ? 5 : 4, 1);
                case RadioMoment.Answer:
                    return Line(RadioVoice.Crew, call.Moment, 0, HasLadder(call.Fire) ? 3 : 2); // the third one names a ladder truck
                case RadioMoment.OnScene:
                    return Line(RadioVoice.Crew, call.Moment, 3, 3);
                case RadioMoment.CrewOut:
                    return Line(RadioVoice.Crew, call.Moment, 6, 3);
                default:
                    return Line(RadioVoice.Dispatch, call.Moment, 7, 2);
            }
        }

        // One of the lines from "first" on, not the one of the last time when there is another.
        private RadioTake Line(RadioVoice voice, RadioMoment moment, int first, int count)
        {
            int last = lastLine[(int)moment] - first;
            bool skip = count > 1 && last >= 0 && last < count;
            int choices = skip ? count - 1 : count;
            int pick = Math.Min(choices - 1, (int)(dice.Next() * choices));
            if (skip && pick >= last) pick++;
            lastLine[(int)moment] = first + pick;
            return new RadioTake(voice, first + pick);
        }

        private void Add(ActiveFire fire, BuildingKind kind, RadioMoment moment, bool last)
        {
            if (queue.Count == QueueLength) queue.RemoveAt(0);
            queue.Add(new Call { Fire = fire, Kind = kind, Moment = moment, Last = last, Since = clock });
        }

        private void Drop(ActiveFire fire)
        {
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                if (queue[i].Fire == fire && !queue[i].Last) queue.RemoveAt(i);
            }
        }

        private void Choose(IReadOnlyList<ActiveFire> active)
        {
            ActiveFire largest = Largest(active, null);
            if (largest != null && speaker != null && speaker.Level == largest.Level && speaker.Phase != FirePhase.Lost
                && Contains(active, speaker)) return;
            if (largest == speaker) return;
            speaker = largest;
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                if (queue[i].Fire != speaker && !queue[i].Last) queue.RemoveAt(i);
            }
        }

        // The first of the largest fires that can speak.
        private static ActiveFire Largest(IReadOnlyList<ActiveFire> active, ActiveFire but)
        {
            ActiveFire largest = null;
            for (int i = 0; i < active.Count; i++)
            {
                ActiveFire fire = active[i];
                if (fire != but && Speaks(fire) && fire.Phase != FirePhase.Lost && (largest == null || fire.Level > largest.Level)) largest = fire;
            }
            return largest;
        }

        // A small fire and a fire without a crew are not on the radio.
        private static bool Speaks(ActiveFire fire) => fire.Level != FireLevel.Small && fire.Crews.Count > 0;

        private static bool Left(ActiveFire fire)
        {
            for (int i = 0; i < fire.Crews.Count; i++)
            {
                if (fire.Elapsed >= fire.Crews[i].Departure) return true;
            }
            return false;
        }

        private static bool HasLadder(ActiveFire fire)
        {
            for (int i = 0; i < fire.Crews.Count; i++)
            {
                if (fire.Crews[i].Ladders > 0) return true;
            }
            return false;
        }

        private static bool Contains(IReadOnlyList<ActiveFire> active, ActiveFire fire)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] == fire) return true;
            }
            return false;
        }

        private Known Find(ActiveFire fire)
        {
            for (int i = 0; i < known.Count; i++)
            {
                if (known[i].Fire == fire) return known[i];
            }
            return null;
        }
    }
}
