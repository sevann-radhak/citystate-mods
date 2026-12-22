namespace SaveGuard.Core
{
    public sealed class CityView
    {
        public string City, CityName;
        public long RealSize;
        public BackupInfo[] Backups;
    }

    public sealed class GuardView
    {
        public CityView[] Cities = new CityView[0];
        public long TotalSize;
        public bool Ready, Passive, Failed;
        public int Jobs;
    }
}
