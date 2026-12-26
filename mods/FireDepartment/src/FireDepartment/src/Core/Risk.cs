using System;

namespace FireDepartment.Core
{
    /// <summary>How likely a building is to catch fire and be hard to save.</summary>
    public static class Risk
    {
        // Factory: base 2.5, plus up to 1.0 for heavy industry.
        private const double FactoryBase = 2.5;
        private const double FactoryPerEstateShare = 1.0;
        private const double DefaultEstateShare = 0.5;

        private const double ShopWeight = 1.5;
        private const double OfficeWeight = 1.0;
        private const double HomeWeight = 1.0;
        private const double PublicWeight = 1.0; // school, hospital, police station: exactly 1.0

        // Education: 1.2 at 0, 0.8 at 100.
        private const double EducationTop = 1.2;
        private const double EducationSpan = 0.4;
        private const double DefaultEducation = 50.0;

        private const double MuchTrashFactor = 1.15;

        private const double MinWeight = 0.8;
        private const double MaxWeight = 4.5;

        /// <summary>Weight of a building: kind, estate share (0 to 1), education (0 to 100), and trash.</summary>
        public static double Weight(BuildingKind kind, double estateShare, double education, bool muchTrash)
        {
            // A public building has weight 1.0 for any estate share, education and trash: no other factor applies.
            if (kind == BuildingKind.Public) return PublicWeight;

            double type;
            switch (kind)
            {
                case BuildingKind.Factory:
                    type = FactoryBase + FactoryPerEstateShare * Share(estateShare);
                    break;
                case BuildingKind.Shop:
                    type = ShopWeight;
                    break;
                case BuildingKind.Office:
                    type = OfficeWeight;
                    break;
                default:
                    type = HomeWeight;
                    break;
            }

            double e = double.IsNaN(education) ? DefaultEducation : Math.Clamp(education, 0.0, 100.0);
            double educationFactor = EducationTop - EducationSpan * e / 100.0;

            double weight = type * educationFactor * (muchTrash ? MuchTrashFactor : 1.0);
            return Math.Clamp(weight, MinWeight, MaxWeight);
        }

        private static double Share(double estateShare)
        {
            if (double.IsNaN(estateShare)) return DefaultEstateShare;
            return Math.Clamp(estateShare, 0.0, 1.0);
        }
    }
}
