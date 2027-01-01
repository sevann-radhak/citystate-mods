namespace SaveGuard.Core
{
    public enum GuardEventType { BackupDone, BackupFailed, LowSpace, LimitTooSmall, RestoreDone, RestoreFailed, SecondWindow }

    public sealed class GuardEvent
    {
        public GuardEventType Type;
        public string City, Detail;
    }
}
