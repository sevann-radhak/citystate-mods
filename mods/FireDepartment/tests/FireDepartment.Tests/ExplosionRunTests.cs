using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ExplosionRunTests
    {
        private static Explosion Small(double time) => new Explosion(ExplosionSize.Small, time, false, 0.5, 0);
        private static Explosion Large(double time) => new Explosion(ExplosionSize.Large, time, true, 1.0, 0);

        [Fact]
        public void Nothing_happens_before_the_first_time()
        {
            var run = new ExplosionRun(new[] { Small(50) }, 10);
            var gate = new ExplosionGate();
            Assert.False(run.TryNext(49.9, 0, false, true, gate, out _));
        }

        [Fact]
        public void A_due_explosion_starts_at_once_when_the_gate_is_free()
        {
            var run = new ExplosionRun(new[] { Small(50) }, 10);
            Assert.True(run.TryNext(50, 3, false, true, new ExplosionGate(), out Explosion e));
            Assert.Equal(50, e.Time);
            Assert.False(run.TryNext(60, 4, false, true, new ExplosionGate(), out _));
        }

        [Fact]
        public void A_wait_is_asked_again_and_then_starts()
        {
            // A start at 0 s keeps the gate quiet until 8 s. The explosion is due at 5 s: 3 s of wait is not too long.
            var gate = new ExplosionGate();
            Assert.Equal(GateAnswer.Start, gate.Ask(ExplosionSize.Small, 0, 0, false));
            var run = new ExplosionRun(new[] { Small(5) }, 0);
            Assert.False(run.TryNext(5, 5, false, true, gate, out _));
            Assert.False(run.TryNext(5, 7.9, false, true, gate, out _));
            Assert.True(run.TryNext(5, 8, false, true, gate, out Explosion e));
            Assert.Equal(5, e.Time);
        }

        [Fact]
        public void A_wait_that_lasts_too_long_is_dropped_and_nothing_is_left()
        {
            // Quiet until 8 s. Due at 3 s: more than 4 s of wait, so it is dropped; the next one is dropped the same way.
            var gate = new ExplosionGate();
            gate.Ask(ExplosionSize.Small, 0, 0, false);
            var run = new ExplosionRun(new[] { Small(3), Small(6) }, 0);
            Assert.False(run.TryNext(6, 3, false, true, gate, out _));
            Assert.False(run.TryNext(100, 20, false, true, gate, out _));
        }

        [Fact]
        public void A_large_explosion_is_dropped_when_the_crew_is_there()
        {
            var run = new ExplosionRun(new[] { Large(20), Small(21) }, 0);
            var gate = new ExplosionGate();
            Assert.True(run.TryNext(21, 1, true, true, gate, out Explosion e));
            Assert.Equal(ExplosionSize.Small, e.Size);
        }

        [Fact]
        public void Option_off_skips_without_asking_and_does_not_show_late()
        {
            var run = new ExplosionRun(new[] { Small(5), Small(20) }, 0);
            var gate = new ExplosionGate();
            Assert.False(run.TryNext(10, 1, false, false, gate, out _));
            // The gate was never asked, so it is free now, and the first explosion is not shown late.
            Assert.True(run.TryNext(20, 2, false, true, gate, out Explosion e));
            Assert.Equal(20, e.Time);
        }

        [Fact]
        public void Load_in_the_middle_does_not_repeat_explosions()
        {
            var plan = new[] { Small(5), Small(30), Small(60) };
            var run = new ExplosionRun(plan, 40);
            var gate = new ExplosionGate();
            Assert.True(run.TryNext(60, 1, false, true, gate, out Explosion e));
            Assert.Equal(60, e.Time);
            Assert.False(run.TryNext(90, 20, false, true, gate, out _));
        }

        [Fact]
        public void Null_plan_or_gate_is_an_error()
        {
            Assert.Throws<ArgumentNullException>(() => new ExplosionRun(null, 0));
            var run = new ExplosionRun(new Explosion[0], 0);
            Assert.Throws<ArgumentNullException>(() => run.TryNext(0, 0, false, true, null, out _));
        }

        [Fact]
        public void TryNext_allocates_nothing()
        {
            var run = new ExplosionRun(new[] { Small(5), Small(30) }, 0);
            var gate = new ExplosionGate();
            run.TryNext(1, 0, false, true, gate, out _); // warm up
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) run.TryNext(1, i * 0.01, false, true, gate, out _);
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.Equal(0, after - before);
        }
    }
}
