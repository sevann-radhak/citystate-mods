namespace SaveGuard.Core
{
    public interface ISaveCodec
    {
        bool TryRead(byte[] data, out SaveHead head);
        byte[] Rewrite(byte[] data, string saveName, long ticks);
    }
}
