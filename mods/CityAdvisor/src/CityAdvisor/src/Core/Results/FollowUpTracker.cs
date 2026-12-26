using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Results
{
    /// <summary>Which reading a follow-up needs now (§3.2 and 1.6.0 decision 1).</summary>
    public enum ReadingStep
    {
        None = 0,

        /// <summary>The first reading ("after"): as soon as the game allows (tax: two full months after the change).</summary>
        First = 1,

        /// <summary>Tax only: the reading six months after the change.</summary>
        Final = 2,
    }

    /// <summary>
    /// 1.6.0 §3.2: the follow-ups of the city. A follow-up is born when the mod sees a change; the mod does not ask the player.
    /// Rules: a new change always enters; at most <see cref="MaxOpen"/> are kept (the oldest one that already showed a card goes
    /// first, else the oldest one); one per kind and object; a new change on an object whose follow-up is still waiting keeps the
    /// first "before". A card lives <see cref="CardMonths"/> game months from its reading, or until the player closes it
    /// (decision 1). A follow-up with no reading <see cref="WaitMonths"/> months after its start closes without a card. Pure logic.
    /// </summary>
    public sealed class FollowUpTracker
    {
        /// <summary>§3.2 rule 1: at most six open follow-ups.</summary>
        public const int MaxOpen = 6;

        /// <summary>§3.2 rule 6: a card lives three game months from its reading.</summary>
        public const int CardMonths = 3;

        /// <summary>The first history version that has a follow-up list (§3.3).</summary>
        public const int FirstVersionWithFollowUps = 5;

        /// <summary>
        /// §3.2 table: the first tax reading comes after two full months. The month of the change is not a full one, so the reading
        /// is in the third month after it (change in month 11, full months 12 and 13, reading in 14).
        /// </summary>
        public const int TaxFirstReadingMonths = 3;

        /// <summary>§3.2 table: the second tax reading is six months after the change.</summary>
        public const int TaxFinalReadingMonths = 6;

        /// <summary>Decision 1: a follow-up with no reading six game months after its start closes without a card.</summary>
        public const int WaitMonths = 6;

        /// <summary>Safety bound: a tax follow-up whose 6-month reading never came is removed this many months after its start.</summary>
        public const int TaxGiveUpMonths = TaxFinalReadingMonths + CardMonths;

        /// <summary>2.1.0: a free-ticket line: the first reading after 3 months, the final one after 12 (riders take months to move).</summary>
        public const int FreeTicketsFirstMonths = 3;
        public const int FreeTicketsFinalMonths = 12;
        public const int FreeTicketsGiveUpMonths = FreeTicketsFinalMonths + CardMonths;

        /// <summary>True when the kind has a final reading after the first one (tax and free tickets).</summary>
        public static bool HasFinal(FollowUpKind kind) => kind == FollowUpKind.Tax || kind == FollowUpKind.FreeTickets;

        /// <summary>Months from the change to the first reading. 0: as soon as the game allows (bus lane).</summary>
        public static int FirstMonths(FollowUpKind kind)
        {
            switch (kind)
            {
                case FollowUpKind.Tax: return TaxFirstReadingMonths;
                case FollowUpKind.FreeTickets: return FreeTicketsFirstMonths;
                default: return 0;
            }
        }

        /// <summary>Months from the change to the final reading. Only for kinds with <see cref="HasFinal"/>.</summary>
        public static int FinalMonths(FollowUpKind kind) => kind == FollowUpKind.FreeTickets ? FreeTicketsFinalMonths : TaxFinalReadingMonths;

        /// <summary>Months from the change when a follow-up still waiting for its final reading is removed.</summary>
        public static int GiveUpMonths(FollowUpKind kind) => kind == FollowUpKind.FreeTickets ? FreeTicketsGiveUpMonths : TaxGiveUpMonths;

        private readonly List<FollowUp> items = new();

        public IReadOnlyList<FollowUp> Items => items;

        /// <summary>
        /// Starts a follow-up for a change. Always true for valid values. If the object already has a waiting follow-up, its "before"
        /// is kept. If it was already read, the old one is replaced. If there are already six, one goes first: the oldest that
        /// already showed a card, else the oldest of all (decision 2; it leaves without a card).
        /// </summary>
        public bool Open(FollowUpKind kind, string key, int month, double before, double beforeAux)
        {
            if (string.IsNullOrEmpty(key) || month < 0 || !IsFinite(before) || !IsFinite(beforeAux))
            {
                return false;
            }

            int index = IndexOf(kind, key);
            if (index >= 0)
            {
                if (items[index].State == FollowUpState.Waiting)
                {
                    return true;
                }

                items.RemoveAt(index);
            }

            if (items.Count >= MaxOpen)
            {
                items.Remove(EvictionCandidate());
            }

            items.Add(new FollowUp(kind, key, month, before, beforeAux, 0.0, FollowUpState.Waiting));
            return true;
        }

        /// <summary>
        /// Stores a reading ("after") taken in game month <paramref name="month"/>. The card shows it again (a closed card comes back
        /// with the 6-month tax reading). <paramref name="final"/> marks the last reading of the follow-up.
        /// Returns false when there is no such follow-up or the value is not finite.
        /// </summary>
        public bool Measure(FollowUpKind kind, string key, double after, bool final, int month)
        {
            int index = IndexOf(kind, key);
            if (index < 0 || !IsFinite(after) || month < 0)
            {
                return false;
            }

            items[index] = items[index] with
            {
                After = after,
                State = final ? FollowUpState.Final : FollowUpState.Measured,
                ReadMonth = month,
                Dismissed = false,
            };
            return true;
        }

        /// <summary>Keeps the star's tax goal seen while a tax is followed (§3.2 rule 8).</summary>
        public void SeeStarGoal(string key, double goal)
        {
            int index = IndexOf(FollowUpKind.Tax, key);
            if (index >= 0 && IsFinite(goal))
            {
                items[index] = items[index] with { StarGoal = goal };
            }
        }

        /// <summary>Which reading the follow-up needs in game month <paramref name="month"/>. None when there is no follow-up.</summary>
        public ReadingStep DueReading(FollowUpKind kind, string key, int month)
        {
            FollowUp f = Find(kind, key);
            if (f == null)
            {
                return ReadingStep.None;
            }

            if (f.State == FollowUpState.Waiting)
            {
                return month - f.StartMonth >= FirstMonths(kind) ? ReadingStep.First : ReadingStep.None;
            }

            if (HasFinal(kind) && f.State == FollowUpState.Measured)
            {
                return month - f.StartMonth >= FinalMonths(kind) ? ReadingStep.Final : ReadingStep.None;
            }

            return ReadingStep.None;
        }

        /// <summary>True when the card of this follow-up shows in game month <paramref name="month"/>.</summary>
        public static bool CardShown(FollowUp f, int month)
        {
            return f != null && f.State != FollowUpState.Waiting && !f.Dismissed && month - f.ReadMonth < CardMonths;
        }

        /// <summary>The player closed the card. A tax follow-up still waits for its 6-month reading. Returns false when none.</summary>
        public bool Dismiss(FollowUpKind kind, string key)
        {
            int index = IndexOf(kind, key);
            if (index < 0 || items[index].State == FollowUpState.Waiting)
            {
                return false;
            }

            items[index] = items[index] with { Dismissed = true };
            return true;
        }

        /// <summary>Closes a follow-up without a card: its building was demolished or its line deleted (§3.2 rule 7).</summary>
        public bool Close(FollowUpKind kind, string key)
        {
            int index = IndexOf(kind, key);
            if (index < 0)
            {
                return false;
            }

            items.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Removes the follow-ups that have ended in game month <paramref name="month"/>: a waiting one with no reading after
        /// <see cref="WaitMonths"/>; a read one whose card is over (not for a tax follow-up still waiting for its second reading);
        /// a final one whose card is over; one that starts after this month. Returns how many.
        /// </summary>
        public int Expire(int month)
        {
            return items.RemoveAll(f =>
            {
                if (f.StartMonth > month)
                {
                    return true;   // From a damaged file: a change of the future
                }

                if (f.State == FollowUpState.Waiting)
                {
                    return month - f.StartMonth >= WaitMonths;
                }

                if (HasFinal(f.Kind) && f.State == FollowUpState.Measured)
                {
                    return month - f.StartMonth >= GiveUpMonths(f.Kind);
                }

                return !CardShown(f, month);
            });
        }

        public FollowUp Find(FollowUpKind kind, string key)
        {
            int index = IndexOf(kind, key);
            return index >= 0 ? items[index] : null;
        }

        /// <summary>Empties the list: a new city starts with none (§6 rule 4).</summary>
        public void Clear() => items.Clear();

        /// <summary>
        /// Restores the list from a saved file. A file older than version 5 has no list: the result is empty. Invalid entries,
        /// duplicates and entries beyond <see cref="MaxOpen"/> are dropped.
        /// </summary>
        public void Restore(int fileVersion, IEnumerable<FollowUp> restored)
        {
            items.Clear();
            if (fileVersion < FirstVersionWithFollowUps || restored == null)
            {
                return;
            }

            foreach (FollowUp f in restored.Where(f => f != null && !string.IsNullOrEmpty(f.Key) && IsFinite(f.Before) && IsFinite(f.BeforeAux) && IsFinite(f.After) && f.StartMonth >= 0 && f.ReadMonth >= 0))
            {
                if (items.Count >= MaxOpen)
                {
                    break;
                }

                if (IndexOf(f.Kind, f.Key) < 0)
                {
                    items.Add(f);
                }
            }
        }

        private FollowUp EvictionCandidate()
        {
            FollowUp[] read = items.Where(f => f.State != FollowUpState.Waiting).ToArray();
            FollowUp[] pool = read.Length > 0 ? read : items.ToArray();
            return pool.OrderBy(f => f.StartMonth).First();
        }

        private int IndexOf(FollowUpKind kind, string key)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind == kind && string.Equals(items[i].Key, key, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
