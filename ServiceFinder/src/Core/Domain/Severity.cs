namespace ServiceFinder.src.Core.Domain
{
    /// <summary>How serious a diagnosis is. Higher values are more urgent.</summary>
    public enum Severity
    {
        Ok = 0,
        Info = 1,
        Warning = 2,
        Critical = 3,
    }
}
