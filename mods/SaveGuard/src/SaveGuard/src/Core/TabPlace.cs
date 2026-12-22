using System.Collections.Generic;

namespace SaveGuard.Core
{
    // A rectangle by its centre, in the units of the game's window.
    public readonly struct Box
    {
        public readonly float X, Y, Width, Height;

        public Box(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Overlaps(Box other) =>
            System.Math.Abs(X - other.X) * 2f < Width + other.Width && System.Math.Abs(Y - other.Y) * 2f < Height + other.Height;
    }

    // The free place after the two tabs of the game's Save and Load window. False: the game or another mod uses it.
    public static class TabPlace
    {
        public static bool TryNext(int tabs, Box save, Box load, IEnumerable<Box> others, out Box next)
        {
            float step = load.X - save.X;
            next = new Box(load.X + step, load.Y, load.Width, load.Height);
            if (tabs != 2 || step <= 0f) return false;
            foreach (Box other in others)
            {
                if (next.Overlaps(other)) return false;
            }
            return true;
        }
    }
}
