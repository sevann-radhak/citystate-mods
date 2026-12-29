using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// The explosions of one fire while it burns: each frame it says whether the next explosion goes off now. Nothing here knows the
    /// game. Asking allocates nothing.
    /// </summary>
    public sealed class ExplosionRun
    {
        private readonly IReadOnlyList<Explosion> _plan;
        private int _next;
        private double _dueAt = double.NaN; // real seconds when the next explosion became due; NaN: not due yet

        /// <summary>A run of a plan. The explosions before <paramref name="elapsed"/> do not happen: nothing repeats after a load.</summary>
        /// <param name="plan">The plan of the fire, sorted by time (see <see cref="ExplosionPlan.Of"/>).</param>
        /// <param name="elapsed">Game seconds since the fire started.</param>
        public ExplosionRun(IReadOnlyList<Explosion> plan, double elapsed)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _next = ExplosionPlan.FirstAfter(plan, elapsed);
        }

        /// <summary>
        /// Called each frame. Looks at the next explosion of the plan: not yet due, or none left, gives false. When the option is off,
        /// the explosion is skipped without asking the gate. A due explosion asks the gate: start gives true, drop skips it, wait gives
        /// false and asks again next frame.
        /// </summary>
        /// <param name="elapsed">Game seconds since the fire started.</param>
        /// <param name="now">Real seconds of the play clock, not counting pauses.</param>
        /// <param name="crewThere">True when the crew is at the fire.</param>
        /// <param name="on">True when explosions are on in the options.</param>
        /// <param name="gate">The gate of the city.</param>
        /// <param name="explosion">The explosion that goes off now, when the result is true.</param>
        public bool TryNext(double elapsed, double now, bool crewThere, bool on, ExplosionGate gate, out Explosion explosion)
        {
            if (gate == null) throw new ArgumentNullException(nameof(gate));
            explosion = default;
            while (_next < _plan.Count)
            {
                Explosion next = _plan[_next];
                if (next.Time > elapsed) return false;

                if (!on)
                {
                    _next++;
                    _dueAt = double.NaN;
                    continue;
                }

                if (double.IsNaN(_dueAt)) _dueAt = now;
                switch (gate.Ask(next.Size, now, _dueAt, crewThere))
                {
                    case GateAnswer.Start:
                        _next++;
                        _dueAt = double.NaN;
                        explosion = next;
                        return true;
                    case GateAnswer.Drop:
                        _next++;
                        _dueAt = double.NaN;
                        continue;
                    default:
                        return false;
                }
            }
            return false;
        }
    }
}
