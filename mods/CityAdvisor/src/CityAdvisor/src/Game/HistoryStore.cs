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

        /// <summary>
        /// 1.7.0 A1: the folder of the save is &lt;save&gt;/core/mods/&lt;id&gt;. Before a new save the game moves the autosave folder to
        /// autosave_previous, so the file of an autosave that was in use can be there. Only an autosave folder has one. Never throws.
        /// </summary>
        public IHistoryFolder Fallback
        {
            get
            {
                try
                {
                    DirectoryInfo id = new DirectoryInfo(folder);
                    DirectoryInfo core = id.Parent?.Parent;
                    DirectoryInfo save = core?.Parent;
                    if (core?.Name != "core" || save?.Name != "autosave" || save.Parent == null)
                    {
                        return null;
                    }
                    string tail = Path.GetRelativePath(save.FullName, id.FullName);
                    return new HistoryFolder(Path.Combine(save.Parent.FullName, "autosave_previous", tail));
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        public bool Exists(string name) => File.Exists(Path.Combine(folder, name));

        /// <summary>
        /// The file's bytes. <paramref name="wait"/>: the load tries ReadTries times with a short wait; a retry reads once (R5), so no
        /// frame of the game waits here.
        /// </summary>
        public byte[] Read(string name, bool wait)
        {
            for (int i = 1; ; i++)
            {
                try
                {
                    return File.ReadAllBytes(Path.Combine(folder, name));
                }
                catch (IOException) when (wait && i < ReadTries)
                {
                    Thread.Sleep(50);
                }
            }
        }

        public void Write(string name, byte[] data) => File.WriteAllBytes(Path.Combine(folder, name), data);

        public void Delete(string name) => File.Delete(Path.Combine(folder, name));
    }
}
