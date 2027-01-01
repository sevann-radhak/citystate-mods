using System;
using MemoryPack;
using SaveGuard.Core;

namespace SaveGuard.Game
{
    public sealed class MemoryPackCodec : ISaveCodec
    {
        private readonly Action<string> log;
        private bool logged;

        public MemoryPackCodec(Action<string> log)
        {
            this.log = log;
        }

        public bool TryRead(byte[] data, out SaveHead head)
        {
            head = null;
            try
            {
                SaveInfo info = MemoryPackSerializer.Deserialize<SaveInfo>(data);
                if (info == null) return false;
                head = new SaveHead
                {
                    CityName = info.cityName ?? "",
                    SaveName = info.saveName ?? "",
                    Ticks = info.saveUtcTicks,
                    Population = info.population,
                    Months = info.totalMonths,
                    SaveVersion = info.saveVersion,
                    AutoSave = info.isAutoSave,
                };
                return true;
            }
            catch (Exception ex)
            {
                // Once: the list of the saves can have many files of the same kind.
                if (!logged) log("Save Guard: a saveInfo.csm cannot be read: " + ex);
                logged = true;
                return false;
            }
        }

        public byte[] Rewrite(byte[] data, string saveName, long ticks)
        {
            SaveInfo info = MemoryPackSerializer.Deserialize<SaveInfo>(data);
            info.saveName = saveName;
            info.isAutoSave = false;
            info.saveUtcTicks = ticks;
            return MemoryPackSerializer.Serialize(info);
        }
    }
}
