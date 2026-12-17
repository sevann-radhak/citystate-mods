using System;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>A 64-bit FNV-1a hash, for the fingerprint of a scan. A mutable struct: keep it in a local and call Add.</summary>
    public struct Fnv
    {
        private const ulong Basis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private ulong hash;
        private bool started;

        public static Fnv Start()
        {
            return new Fnv { hash = Basis, started = true };
        }

        public ulong Value => started ? hash : Basis;

        public void Add(int value)
        {
            if (!started)
            {
                hash = Basis;
                started = true;
            }

            unchecked
            {
                uint v = (uint)value;
                for (int i = 0; i < 4; i++)
                {
                    hash = (hash ^ (v & 0xFFu)) * Prime;
                    v >>= 8;
                }
            }
        }

        public void Add(bool value)
        {
            Add(value ? 1 : 0);
        }

        public void Add(long value)
        {
            Add((int)(value & 0xFFFFFFFFL));
            Add((int)(value >> 32));
        }

        /// <summary>A number rounded to <paramref name="scale"/> steps per unit (10 = one decimal). NaN and infinity have their own values.</summary>
        public void Add(double value, double scale)
        {
            if (double.IsNaN(value))
            {
                Add(int.MinValue);
            }
            else if (double.IsInfinity(value))
            {
                Add(value > 0 ? int.MaxValue : int.MinValue + 1);
            }
            else
            {
                Add((long)Math.Round(value * scale));
            }
        }

        public void Add(string value)
        {
            if (value == null)
            {
                Add(-1);
                return;
            }

            Add(value.Length);
            unchecked
            {
                foreach (char c in value)
                {
                    hash = (hash ^ c) * Prime;
                }
            }
        }
    }
}
