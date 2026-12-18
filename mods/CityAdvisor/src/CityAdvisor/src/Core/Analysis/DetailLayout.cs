using System;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// U-01 (1.3.0 audit): the heights of the cause, the "If you do nothing" line and the fix in the detail box of a problem
    /// card. Inputs are the measured full heights (0 = no text), the room above the buttons, one measured text line and the gap.
    /// The sum never passes the room. The fix keeps two lines first; the consequence goes before the fix is cut to one line;
    /// the cause goes last. Then each text grows back in whole lines: fix to two lines, consequence to two, cause in full,
    /// fix in full. The card in the list always shows every text in full.
    /// </summary>
    public static class DetailLayout
    {
        public static (float Cause, float Consequence, float Fix) Split(float room, float line, float gap, float cause, float consequence, float fix)
        {
            float c = cause > 0f ? Math.Min(cause, line) : 0f;
            float q = consequence > 0f ? Math.Min(consequence, line) : 0f;
            float f = Math.Min(fix, 2f * line);

            float Used() => c + (c > 0f ? gap : 0f) + q + (q > 0f ? gap : 0f) + f;

            void Grow(ref float x, float target)
            {
                while (x < target)
                {
                    float before = x;
                    x += Math.Min(line, target - x);
                    if (Used() > room)
                    {
                        x = before;
                        return;
                    }
                }
            }

            if (Used() > room) q = 0f;
            if (Used() > room) f = Math.Min(fix, line);
            if (Used() > room) c = 0f;
            f = Math.Max(0f, Math.Min(f, room));

            Grow(ref f, Math.Min(fix, 2f * line));
            if (consequence > 0f) Grow(ref q, Math.Min(consequence, 2f * line));
            if (cause > 0f) Grow(ref c, cause);
            Grow(ref f, fix);
            return (c, q, f);
        }
    }
}
