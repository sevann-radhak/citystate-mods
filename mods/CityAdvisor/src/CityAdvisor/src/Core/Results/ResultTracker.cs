using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Results
{
    /// <summary>
    /// One line of the scan: its game id and number, its stops, length, bus-lane metres, live speed (%), and whether a slow, corridor
    /// or M1 card of it is on. A live speed of NaN means "the line exists but its route was not read": nothing is measured or closed.
    /// </summary>
    public sealed record LineSample(int Id, int Number, int Stops, double LengthMeters, double BusLaneMeters, double LiveSpeedPercent, bool HasCard)
    {
        /// <summary>2.1.0: the riders of the line now. -1 when unknown (no numbers, or the game is warming up).</summary>
        public int Riders { get; init; } = -1;

        /// <summary>2.1.0: the line has free tickets.</summary>
        public bool Free { get; init; }

        /// <summary>2.1.0: the line's balance a month (tickets minus cost). NaN when unknown.</summary>
        public double Balance { get; init; } = double.NaN;

        /// <summary>2.1.0: what the riders now would pay with tickets on, a month.</summary>
        public double TicketsIfPaid { get; init; }
    }

    /// <summary>
    /// One tax class of the scan: its name, its rate (%), the monthly balance (the cash flow, not the cash; NaN while the game has not
    /// confirmed it), the monthly tax income, and the star's tax goal of the class (null when none).
    /// </summary>
    public sealed record TaxSample(string Name, double Rate, double Balance, double Income, double? StarGoal = null);

    /// <summary>One service building of the scan: its service name, position, whether it is open and has workers, and the use of the service in the city (%).</summary>
    public sealed record ServiceSite(string Service, float X, float Z, bool Open, int Workers, int Jobs, double UsagePercent);

    /// <summary>What a card needs from the game that the follow-up does not keep: the localised name, and the star's tax goal of the class (null when none).</summary>
    public sealed record ResultContext(Func<FollowUp, string> NameOf, Func<FollowUp, double?> StarGoalOf, double Income);

    /// <summary>
    /// 1.6.0 §3.2 and §3.3: births, readings, closings and cards of the follow-ups, from one scan at a time. Pure logic: the mod
    /// fills the samples from the game. Lines: a follow-up is born when the bus-lane metres rise 50 m or more with a card of the line
    /// on; its "before" is the mean of the last three stable readings; its "after" the mean of three stable readings taken after
    /// two game passes. Taxes: born when a rate moves 1 point or more; read after two full months, then six. Services: born
    /// when the plan closes; read on the first month the new building is open with workers.
    /// </summary>
    public sealed class ResultTracker
    {
        /// <summary>§3.2 table: a line is born when its bus-lane metres rise this much.</summary>
        public const double LaneStepMeters = 50.0;

        /// <summary>§3.2 table: a tax is born when its rate moves this many points.</summary>
        public const double TaxStepPoints = 1.0;

        /// <summary>§3.2 table: three stable readings make a mean.</summary>
        public const int StableCount = 3;

        /// <summary>A reading is stable when it is within this many points of the one before it.</summary>
        public const double StableSpread = 3.0;

        /// <summary>§3.2 table: the "after" of a line needs this many game passes after the change.</summary>
        public const int PassesAfterChange = 2;

        /// <summary>§3.2 rule 4: other changes born this near in months are a note on the card.</summary>
        public const int MixedMonths = 3;

        /// <summary>
        /// 1.6.0 §1.9.2 rule 8: before this many congestion passes since the load, the speed of a line is a snapshot, not a mean.
        /// The same number as the bus cards.
        /// </summary>
        public const int MinPasses = Transit.TransitAdvisor.MinCongestionPasses;

        private readonly Dictionary<int, double> busMeters = new();
        private readonly Dictionary<int, List<double>> stable = new();
        private readonly Dictionary<int, double> lastSpeed = new();
        private readonly Dictionary<int, int> lastPass = new();
        private readonly Dictionary<int, string> lastShape = new();   // The line key of the last scan: another shape is another line
        private readonly Dictionary<int, List<double>> after = new();
        private readonly Dictionary<int, int> passesAtBirth = new();
        private readonly Dictionary<int, string> lineKey = new();
        private readonly Dictionary<int, int> lineNumber = new();
        private readonly Dictionary<string, double> taxRate = new();
        private readonly Dictionary<string, double> taxBalance = new();   // The balance of the last scan: the "before" of a new rate
        private readonly Dictionary<string, int> openSince = new();       // The month a new service building was first seen open with workers
        private readonly Dictionary<int, LineSample> ticketLast = new();  // 2.1.0: the last scan of each line, for the free-ticket follow-ups
        private readonly Dictionary<int, string> ticketKey = new();       // 2.1.0: the free-ticket follow-up key of a line
        private IReadOnlyList<ServiceSite> sites = Array.Empty<ServiceSite>();

        public FollowUpTracker Follow { get; } = new();

        /// <summary>The city changed: everything starts over (§6 rule 4).</summary>
        public void Clear()
        {
            Follow.Clear();
            busMeters.Clear();
            stable.Clear();
            lastSpeed.Clear();
            lastPass.Clear();
            lastShape.Clear();
            after.Clear();
            passesAtBirth.Clear();
            lineKey.Clear();
            lineNumber.Clear();
            taxRate.Clear();
            taxBalance.Clear();
            openSince.Clear();
            ticketLast.Clear();
            ticketKey.Clear();
            sites = Array.Empty<ServiceSite>();
        }

        /// <summary>The player built a service (the plan is done): the position of the building, and the use of the service before it.</summary>
        public bool ServiceBuilt(string service, float x, float z, int month, double usageBefore)
        {
            string key = FollowUpKeys.Service(service, x, z);
            openSince.Remove(key);
            return Follow.Open(FollowUpKind.Service, key, month, usageBefore, 0.0);
        }

        /// <summary>One scan of the game. A null list means "not read": the follow-ups of that kind wait, none is closed.</summary>
        public void Tick(int month, int passes, IReadOnlyList<LineSample> lines, IReadOnlyList<TaxSample> taxes, IReadOnlyList<ServiceSite> serviceSites)
        {
            // First: after a load the months may have run without the mod. A follow-up that is over takes no late reading.
            Follow.Expire(month);
            if (lines != null)
            {
                TickLines(month, passes, lines);
                TickTickets(month, lines);
            }
            TickTaxes(month, taxes ?? Array.Empty<TaxSample>());
            if (serviceSites != null)
            {
                sites = serviceSites;
                TickServices(month);
            }
            Follow.Expire(month);
        }

        private void TickLines(int month, int passes, IReadOnlyList<LineSample> lines)
        {
            // A line that is gone leaves no readings: the game can give its number to a new line (§3.3).
            foreach (int id in lastShape.Keys.Where(id => lines.All(l => l.Id != id)).ToList())
            {
                Forget(id);
            }
            BindLoaded(passes, lines);

            foreach (LineSample line in lines)
            {
                int id = line.Id;
                lineNumber[id] = line.Number;
                if (double.IsNaN(line.LiveSpeedPercent))
                {
                    continue;   // The route was not read in this scan
                }

                if (lastShape.TryGetValue(id, out string shape) && !FollowUpKeys.LineMatches(shape, id, line.Stops, line.LengthMeters))
                {
                    Forget(id);
                }
                lastShape[id] = FollowUpKeys.Line(id, line.Stops, line.LengthMeters);

                if (busMeters.TryGetValue(id, out double before) && line.BusLaneMeters - before >= LaneStepMeters)
                {
                    LaneAdded(line, month, passes);
                }
                busMeters[id] = line.BusLaneMeters;
                ReadSpeed(line, month, passes);
            }

            // A line deleted, or a line whose stops or length changed, closes its follow-up without a card (§3.2 rule 7).
            foreach (int id in lineKey.Keys.ToList())
            {
                string key = lineKey[id];
                LineSample now = lines.FirstOrDefault(l => l.Id == id);
                bool other = now == null || (!double.IsNaN(now.LiveSpeedPercent) && !FollowUpKeys.LineMatches(key, id, now.Stops, now.LengthMeters));
                if (other)
                {
                    Follow.Close(FollowUpKind.BusLane, key);
                }
                if (other || Follow.Find(FollowUpKind.BusLane, key) == null)
                {
                    lineKey.Remove(id);
                    after.Remove(id);
                    passesAtBirth.Remove(id);
                }
            }
        }

        /// <summary>
        /// 2.1.0: free tickets. A line that turns free starts a follow-up with its riders and balance of the scan before; a line that
        /// turns paid closes it. Readings: the riders of the line (-1 means no reading). A line that is gone or changed closes.
        /// A line whose route was not read in this scan (length 0) waits: nothing opens, closes or is measured.
        /// </summary>
        public void TickTickets(int month, IReadOnlyList<LineSample> lines)
        {
            BindTickets(lines);

            // A line that is gone, or whose stops or length changed, closes its follow-up without a card.
            foreach (int id in ticketLast.Keys.ToList())
            {
                LineSample now = lines.FirstOrDefault(l => l.Id == id);
                if (now == null)
                {
                    CloseTicket(id);
                    ticketLast.Remove(id);
                }
            }

            foreach (LineSample line in lines)
            {
                if (!RouteRead(line))
                {
                    continue;   // Its last sample stays: a change to free is seen in the next scan
                }

                int id = line.Id;
                string key = FollowUpKeys.Line(id, line.Stops, line.LengthMeters);
                if (ticketKey.TryGetValue(id, out string oldKey) && !FollowUpKeys.LineMatches(oldKey, id, line.Stops, line.LengthMeters))
                {
                    CloseTicket(id);
                }

                ticketLast.TryGetValue(id, out LineSample previous);
                if (line.Free)
                {
                    // From paid to free: the "before" is the scan before, so there must be one with riders.
                    if (!ticketKey.ContainsKey(id) && previous != null && !previous.Free && previous.Riders >= 0
                        && Follow.Open(FollowUpKind.FreeTickets, key, month, previous.Riders, previous.Balance))
                    {
                        ticketKey[id] = key;
                    }

                    if (ticketKey.TryGetValue(id, out string current) && line.Riders >= 0)
                    {
                        switch (Follow.DueReading(FollowUpKind.FreeTickets, current, month))
                        {
                            case ReadingStep.First:
                                Follow.Measure(FollowUpKind.FreeTickets, current, line.Riders, final: false, month: month);
                                break;
                            case ReadingStep.Final:
                                Follow.Measure(FollowUpKind.FreeTickets, current, line.Riders, final: true, month: month);
                                break;
                        }
                    }
                }
                else
                {
                    CloseTicket(id);   // From free to paid: the follow-up ends without a card
                }
                ticketLast[id] = line;
            }
        }

        /// <summary>False when the route of the line was not read in this scan: its length is 0, so its key cannot be compared.</summary>
        private static bool RouteRead(LineSample line) => line.LengthMeters > 0.0;

        private void CloseTicket(int id)
        {
            if (ticketKey.TryGetValue(id, out string key))
            {
                Follow.Close(FollowUpKind.FreeTickets, key);
                ticketKey.Remove(id);
            }
        }

        /// <summary>
        /// 2.1.0: a free-ticket follow-up from a saved city has only its key: it gets its line back here (as BindLoaded does). A key with
        /// no line in the city closes, but only when every route was read.
        /// </summary>
        private void BindTickets(IReadOnlyList<LineSample> lines)
        {
            foreach (FollowUp f in Follow.Items.Where(f => f.Kind == FollowUpKind.FreeTickets && !ticketKey.ContainsValue(f.Key)).ToList())
            {
                LineSample line = lines.FirstOrDefault(l => RouteRead(l) && FollowUpKeys.LineMatches(f.Key, l.Id, l.Stops, l.LengthMeters));
                if (line != null)
                {
                    ticketKey[line.Id] = f.Key;
                }
                else if (lines.All(RouteRead))
                {
                    Follow.Close(FollowUpKind.FreeTickets, f.Key);
                }
            }
        }

        /// <summary>
        /// A follow-up from a saved city has only its key: it gets its line back here, and its "after" starts from zero. A key with no
        /// line in the city closes (§3.2 rule 7), but only when every line was read.
        /// </summary>
        private void BindLoaded(int passes, IReadOnlyList<LineSample> lines)
        {
            foreach (FollowUp f in Follow.Items.Where(f => f.Kind == FollowUpKind.BusLane && !lineKey.ContainsValue(f.Key)).ToList())
            {
                LineSample line = lines.FirstOrDefault(l => !double.IsNaN(l.LiveSpeedPercent) && FollowUpKeys.LineMatches(f.Key, l.Id, l.Stops, l.LengthMeters));
                if (line != null)
                {
                    lineKey[line.Id] = f.Key;
                    passesAtBirth[line.Id] = passes;
                    after[line.Id] = new List<double>();
                }
                else if (!lines.Any(l => double.IsNaN(l.LiveSpeedPercent)))
                {
                    Follow.Close(FollowUpKind.BusLane, f.Key);
                }
            }
        }

        /// <summary>The bus-lane metres of a line rose: a birth when it has a card and a stable "before" (§3.2 table).</summary>
        private void LaneAdded(LineSample line, int month, int passes)
        {
            int id = line.Id;
            FollowUp old = lineKey.TryGetValue(id, out string oldKey) ? Follow.Find(FollowUpKind.BusLane, oldKey) : null;
            if (old != null && old.State == FollowUpState.Waiting)
            {
                // §3.2 rule 1: one follow-up per line. It keeps the first "before"; the "after" is measured from this change.
                passesAtBirth[id] = passes;
                after[id] = new List<double>();
                return;
            }

            if (!line.HasCard || !stable.TryGetValue(id, out List<double> readings) || readings.Count < StableCount)
            {
                return;
            }

            if (old != null)
            {
                Follow.Close(FollowUpKind.BusLane, oldKey);   // Already measured: the new change starts again. The length in the key may differ.
            }
            string key = FollowUpKeys.Line(id, line.Stops, line.LengthMeters);
            if (Follow.Open(FollowUpKind.BusLane, key, month, readings.Average(), 0.0))
            {
                lineKey[id] = key;
                passesAtBirth[id] = passes;
                after[id] = new List<double>();
                stable.Remove(id);   // The next "before" has no reading from before this change
            }
        }

        /// <summary>A reading is one game pass: two scans in the same pass do not make two readings. Three stable ones in a row make a mean.</summary>
        private void ReadSpeed(LineSample line, int month, int passes)
        {
            int id = line.Id;
            if (passes < MinPasses || (lastPass.TryGetValue(id, out int seenPass) && passes == seenPass))
            {
                return;
            }

            bool isStable = lastSpeed.TryGetValue(id, out double previous) && Math.Abs(line.LiveSpeedPercent - previous) <= StableSpread;
            lastPass[id] = passes;
            lastSpeed[id] = line.LiveSpeedPercent;
            if (!isStable || !stable.TryGetValue(id, out List<double> readings))
            {
                readings = new List<double>();
                stable[id] = readings;
            }
            readings.Add(line.LiveSpeedPercent);
            if (readings.Count > StableCount)
            {
                readings.RemoveAt(0);
            }

            // The "after": stable readings in a row, two passes or more after the change.
            if (!lineKey.TryGetValue(id, out string key) || !after.TryGetValue(id, out List<double> list)
                || Follow.DueReading(FollowUpKind.BusLane, key, month) != ReadingStep.First)
            {
                return;
            }
            if (!isStable)
            {
                list.Clear();
                return;
            }
            if (passes >= passesAtBirth[id] + PassesAfterChange)
            {
                list.Add(line.LiveSpeedPercent);
                if (list.Count >= StableCount)
                {
                    Follow.Measure(FollowUpKind.BusLane, key, list.Average(), final: false, month: month);
                }
            }
        }

        private void Forget(int id)
        {
            busMeters.Remove(id);
            stable.Remove(id);
            lastSpeed.Remove(id);
            lastPass.Remove(id);
            lastShape.Remove(id);
        }

        private void TickTaxes(int month, IReadOnlyList<TaxSample> taxes)
        {
            foreach (TaxSample tax in taxes)
            {
                string key = FollowUpKeys.Tax(tax.Name);
                if (taxRate.TryGetValue(tax.Name, out double previous) && Math.Abs(tax.Rate - previous) >= TaxStepPoints)
                {
                    // The "before" is the balance of the scan before: the balance now already has the new rate.
                    double balance = taxBalance.TryGetValue(tax.Name, out double last) ? last : double.NaN;
                    Follow.Open(FollowUpKind.Tax, key, month, balance, previous);
                }
                taxRate[tax.Name] = tax.Rate;
                taxBalance[tax.Name] = tax.Balance;

                FollowUp f = Follow.Find(FollowUpKind.Tax, key);
                if (f == null)
                {
                    continue;
                }
                if (f.State == FollowUpState.Waiting && Math.Abs(tax.Rate - f.BeforeAux) < TaxStepPoints)
                {
                    Follow.Close(FollowUpKind.Tax, key);   // The player put the old rate back: nothing to measure
                    continue;
                }
                if (tax.StarGoal.HasValue)
                {
                    Follow.SeeStarGoal(key, tax.StarGoal.Value);
                }

                switch (Follow.DueReading(FollowUpKind.Tax, key, month))
                {
                    case ReadingStep.First:
                        Follow.Measure(FollowUpKind.Tax, key, tax.Balance, final: false, month: month);
                        break;
                    case ReadingStep.Final:
                        Follow.Measure(FollowUpKind.Tax, key, tax.Balance, final: true, month: month);
                        break;
                }
            }
        }

        private void TickServices(int month)
        {
            foreach (FollowUp f in Follow.Items.Where(f => f.Kind == FollowUpKind.Service).ToList())
            {
                if (!FollowUpKeys.TryParseService(f.Key, out string service, out float x, out float z))
                {
                    Follow.Close(FollowUpKind.Service, f.Key);
                    continue;
                }

                ServiceSite[] near = sites.Where(s => s.Service == service && FollowUpKeys.Near(s.X, s.Z, x, z)).ToArray();
                if (near.Length == 0)
                {
                    Follow.Close(FollowUpKind.Service, f.Key);   // demolished (§3.2 rule 7)
                    continue;
                }

                ServiceSite open = near.FirstOrDefault(s => s.Open && s.Workers > 0);
                if (open == null)
                {
                    openSince.Remove(f.Key);   // The first month starts again
                    continue;
                }
                if (!openSince.TryGetValue(f.Key, out int since))
                {
                    openSince[f.Key] = since = month;
                }

                // §3.2 table: from the first month with the building open and with workers. The day it opens nobody uses it yet.
                if (month > since && Follow.DueReading(FollowUpKind.Service, f.Key, month) == ReadingStep.First)
                {
                    Follow.Measure(FollowUpKind.Service, f.Key, open.UsagePercent, final: false, month: month);
                }
            }
        }

        /// <summary>The cards that show in this month, from the follow-ups now (§3.2 rule 6).</summary>
        public IReadOnlyList<ResultCard> Cards(int month, ResultContext context)
        {
            var cards = new List<ResultCard>();
            foreach (FollowUp f in Follow.Items.Where(f => FollowUpTracker.CardShown(f, month)))
            {
                // §3.2 rule 4: another change less than three months before, or at any time up to the reading (tax: six months).
                int until = Math.Max(f.StartMonth + MixedMonths - 1, f.ReadMonth);
                bool mixed = Follow.Items.Any(o => !(o.Kind == f.Kind && o.Key == f.Key) && o.StartMonth > f.StartMonth - MixedMonths && o.StartMonth <= until);
                ServiceSite site = f.Kind == FollowUpKind.Service ? SiteOf(f) : null;
                int number = f.Kind == FollowUpKind.BusLane || f.Kind == FollowUpKind.FreeTickets ? LineNumberOf(f) : 0;
                var inputs = new ResultInputs(context.NameOf(f), number, site?.Workers ?? 0, site?.Jobs ?? 0, context.Income,
                    f.Kind == FollowUpKind.Tax ? context.StarGoalOf(f) ?? f.StarGoal : null, CurrentRate(f), mixed)
                {
                    LineBalance = f.Kind == FollowUpKind.FreeTickets && LineOf(f) is LineSample now ? now.Balance : 0.0,
                    TicketsIfPaid = f.Kind == FollowUpKind.FreeTickets && LineOf(f) is LineSample paid ? paid.TicketsIfPaid : 0.0,
                };
                ResultCard card = ResultAdvisor.Evaluate(f, inputs);
                if (card != null)
                {
                    cards.Add(card);
                }
            }
            return cards;
        }

        /// <summary>The line number of a bus-lane follow-up, or 0 when the line is not in the last scan.</summary>
        public int LineNumberOf(FollowUp f)
        {
            if (f.Kind == FollowUpKind.FreeTickets)
            {
                return LineOf(f)?.Number ?? 0;
            }

            foreach (KeyValuePair<int, string> pair in lineKey)
            {
                if (pair.Value == f.Key && lineNumber.TryGetValue(pair.Key, out int number))
                {
                    return number;
                }
            }
            return 0;
        }

        /// <summary>2.1.0: the last scan of the line that a free-ticket follow-up is on, or null.</summary>
        private LineSample LineOf(FollowUp f)
        {
            foreach (KeyValuePair<int, string> pair in ticketKey)
            {
                if (pair.Value == f.Key && ticketLast.TryGetValue(pair.Key, out LineSample line))
                {
                    return line;
                }
            }
            return null;
        }

        private double CurrentRate(FollowUp f)
        {
            return f.Kind == FollowUpKind.Tax && taxRate.TryGetValue(f.Key, out double rate) ? rate : f.BeforeAux;
        }

        private ServiceSite SiteOf(FollowUp f)
        {
            if (!FollowUpKeys.TryParseService(f.Key, out string service, out float x, out float z))
            {
                return null;
            }
            return sites.FirstOrDefault(s => s.Service == service && FollowUpKeys.Near(s.X, s.Z, x, z) && s.Open);
        }

        /// <summary>The player closed the card (§3.2 rule 6).</summary>
        public bool Dismiss(FollowUpKind kind, string key) => Follow.Dismiss(kind, key);
    }
}
