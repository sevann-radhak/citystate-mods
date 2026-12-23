using System;

namespace FireDepartment.Core
{
    /// <summary>Pressure on the fire department: rises without losses, falls with losses. Moves once a month.</summary>
    public sealed class Pressure
    {
        /// <summary>Lowest value.</summary>
        public const double Min = 0.5;

        /// <summary>Highest value.</summary>
        public const double Max = 2.0;

        private const double Start = 1.0;

        // The value keeps 60 % of itself and moves 40 % toward the target.
        private const double Keep = 0.6;
        private const double Pull = 0.4;

        private const double TargetNoLoss = 1.4;
        private const double TargetOneLoss = 1.0;
        private const double TargetManyLosses = 0.6;

        // Random change each month: -0.35 to +0.35.
        private const double NoiseMin = -0.35;
        private const double NoiseRange = 0.7;

        /// <summary>Current pressure, between Min and Max.</summary>
        public double Value { get; private set; } = Start;

        /// <summary>Update the pressure for one month, given the losses of the last 12 months.</summary>
        public void Month(int lossesIn12Months, IDice dice)
        {
            double target;
            if (lossesIn12Months <= 0) target = TargetNoLoss;
            else if (lossesIn12Months == 1) target = TargetOneLoss;
            else target = TargetManyLosses;

            double noise = NoiseMin + NoiseRange * dice.Next();
            Value = Math.Clamp(Keep * Value + Pull * target + noise, Min, Max);
        }

        /// <summary>Set the value from a saved game. NaN and infinite values give the start value.</summary>
        public void Load(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                Value = Start;
                return;
            }
            Value = Math.Clamp(value, Min, Max);
        }
    }
}
