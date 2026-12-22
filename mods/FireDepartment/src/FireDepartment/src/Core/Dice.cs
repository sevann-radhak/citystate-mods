using System;

namespace FireDepartment.Core
{
    /// <summary>Source of random numbers. Each value is in [0, 1).</summary>
    public interface IDice
    {
        /// <summary>Next value in [0, 1).</summary>
        double Next();
    }

    /// <summary>Random numbers from a fixed seed: the same seed gives the same sequence.</summary>
    public sealed class SeededDice : IDice
    {
        private readonly Random _random;

        /// <summary>Create the sequence for a seed.</summary>
        public SeededDice(int seed)
        {
            _random = new Random(seed);
        }

        /// <summary>Next value in [0, 1).</summary>
        public double Next()
        {
            return _random.NextDouble();
        }
    }
}
