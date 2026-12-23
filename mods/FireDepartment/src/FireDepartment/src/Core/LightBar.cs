using System;

namespace FireDepartment.Core
{
    /// <summary>What one light of a fire truck shows: off, its first colour or its second colour (the colours of the vehicle).</summary>
    internal enum Beam { Off, First, Second }

    /// <summary>
    /// The flashing lights of a fire truck. One cycle: the left light flashes two times, then the right light flashes two times.
    /// A cycle is 1 second on the road and 1.5 seconds at the fire. The colours change with each cycle.
    /// </summary>
    internal static class LightBar
    {
        // Seconds of one cycle: on the road, and at the fire.
        private const double DrivingCycle = 1.0;
        private const double OnSiteCycle = 1.5;

        // In one half of the cycle, g runs from 0 to 1. The light is on for g below the first end, and from the second start to the second end.
        private const double FirstFlashEnd = 0.2;
        private const double SecondFlashStart = 0.35;
        private const double SecondFlashEnd = 0.55;

        /// <summary>The beams at a time in seconds of the lights' own clock. Both sides are never on together.</summary>
        internal static void At(double seconds, bool onSite, out Beam left, out Beam right)
        {
            double cycle = onSite ? OnSiteCycle : DrivingCycle;
            double time = Math.Max(0.0, seconds);
            double cycles = Math.Floor(time / cycle);
            double fraction = time / cycle - cycles;

            bool leftHalf = fraction < 0.5;
            double g = leftHalf ? fraction * 2.0 : (fraction - 0.5) * 2.0;
            bool on = g < FirstFlashEnd || (g >= SecondFlashStart && g < SecondFlashEnd);

            // Even cycle: left first colour, right second. Odd cycle: the other way round.
            bool leftRed = (long)cycles % 2 == 0;
            bool first = leftHalf == leftRed;
            Beam beam = !on ? Beam.Off : first ? Beam.First : Beam.Second;
            left = leftHalf ? beam : Beam.Off;
            right = leftHalf ? Beam.Off : beam;
        }
    }
}
