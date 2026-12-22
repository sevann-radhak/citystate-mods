using System;

namespace SaveGuard.Core
{
    public sealed class CoreOptions
    {
        public string DataRoot, MarkerPath;
        public ISaveCodec Codec;
        public Action<string> Log;
        public Func<DateTime> UtcNow;
        public Func<long, DateTime> ToLocal;
        public Func<string, long> FreeSpace;
    }
}
