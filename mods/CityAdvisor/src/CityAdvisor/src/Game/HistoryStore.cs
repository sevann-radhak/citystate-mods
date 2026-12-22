using CityAdvisor.src.Core.History;
using System;
using System.IO;
using System.Threading;

namespace CityAdvisor.src.Game
{
    /// <summary>The mod's folder in a save of the city (the folder of OnSave and OnLoadData), for <see cref="HistoryVault"/>.</summary>
    public sealed class HistoryFolder : IHistoryFolder
    {
        /// <summary>Tries for a file in use by another program (an antivirus or a cloud copy holds it for a moment).</summary>
        private const int ReadTries = 3;

        private readonly string folder;

        public HistoryFolder(string folder)
        {
            this.folder = folder;
        }

        public bool Exists(string name) => File.Exists(Path.Combine(folder, name));

        public byte[] Read(string name)
        {
            for (int i = 1; ; i++)
            {
                try
                {
                    return File.ReadAllBytes(Path.Combine(folder, name));
                }
                catch (IOException) when (i < ReadTries)
                {
                    Thread.Sleep(50);
                }
            }
        }

        public void Write(string name, byte[] data) => File.WriteAllBytes(Path.Combine(folder, name), data);

        public void Delete(string name) => File.Delete(Path.Combine(folder, name));
    }
}
