namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// How serious a diagnosis is. Higher values are more urgent. The four levels of the panel (SPEC v8.3) are
    /// Ok, Watch, Warning ("Alert") and Critical; Info is a note that is no level of its own (shown like Ok).
    /// </summary>
    public enum Severity
    {
        Ok = 0,
        Info = 1,

        /// <summary>Not a problem yet: it becomes one if the trend goes on. Never counted as a problem.</summary>
        Watch = 2,
        Warning = 3,
        Critical = 4,
    }
}
