namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>Level of a school, used to shade its colour. Unknown or new levels are <see cref="Default"/>.</summary>
    public enum EducationLevel
    {
        Default,
        Primary,
        Secondary,
        Higher,
    }

    /// <summary>Maps a coverage service to its education level.</summary>
    public static class EducationLevels
    {
        public static EducationLevel Of(CoverageService? service)
        {
            if (!service.HasValue)
            {
                return EducationLevel.Default;
            }

            switch (service.Value)
            {
                case CoverageService.Elementary: return EducationLevel.Primary;
                case CoverageService.HighSchool: return EducationLevel.Secondary;
                case CoverageService.University: return EducationLevel.Higher;
                default: return EducationLevel.Default;
            }
        }
    }
}
