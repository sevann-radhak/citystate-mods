using System;

namespace CityAdvisor.src.Core.Domain
{
    /// <summary>How a private school is paid (LotData.privateSchoolMode): 0, 1, 2.</summary>
    public enum PrivateSchoolMode { Taxed = 0, TaxExempt = 1, Vouchers = 2 }

    /// <summary>
    /// One private school of the base game. The city does not run it: no level, no usage advice.
    /// Monthly: positive = the city collects; negative = the city pays; 0 = nothing.
    /// </summary>
    public sealed record PrivateSchool(int LotIndex, ServiceKind Kind, string Name, bool Built, float Pupils, float Places,
        PrivateSchoolMode Mode, float Quality, float Monthly, int PupilsMissing, float X, float Y, float Z)
    {
        /// <summary>The share (%) of the pupils in private schools. 0 without pupils.</summary>
        public static int SharePercent(double privatePupils, double publicPupils)
        {
            double total = privatePupils + publicPupils;
            return total > 0.0 ? (int)Math.Round(100.0 * privatePupils / total) : 0;
        }
    }
}
