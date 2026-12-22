using System;
using System.IO;
using System.Text;

namespace SaveGuard.Tests
{
    // Repeats the game's write steps: core and other files are written as new files and then swapped in.
    public sealed class GameSimulator
    {
        private readonly TestWorld world;
        private readonly string city;

        public GameSimulator(TestWorld world, string city)
        {
            this.world = world;
            this.city = city;
        }

        // Autosave: delete autosave_previous, move autosave to autosave_previous, write a new autosave.
        public string Autosave(SaveSpec spec)
        {
            string slot = world.SlotDir(city, "autosave");
            string previous = world.SlotDir(city, "autosave_previous");
            world.Forget(slot);
            world.Forget(previous);
            if (Directory.Exists(previous)) Directory.Delete(previous, true);
            if (Directory.Exists(slot)) MoveFolder(slot, previous);
            Write(slot, spec, Directory.Exists(previous) ? previous : null);
            return slot;
        }

        // Manual save or overwrite of a slot: all files are written again.
        public string Manual(string slot, SaveSpec spec)
        {
            string dir = world.SlotDir(city, slot);
            world.Forget(dir);
            Write(dir, spec, null);
            return dir;
        }

        public void Write(string dir, SaveSpec spec, string copyFrom)
        {
            bool overwrite = Directory.Exists(dir);
            Directory.CreateDirectory(dir);
            int rev = spec.Revision;

            string core = Path.Combine(dir, "core");
            string coreTmp = Path.Combine(dir, "core.tmp");
            string coreOld = Path.Combine(dir, "core.old");
            if (Directory.Exists(coreTmp)) Directory.Delete(coreTmp, true);
            Directory.CreateDirectory(coreTmp);
            foreach (var n in TestWorld.CoreNames)
                File.WriteAllBytes(Path.Combine(coreTmp, n + ".csm"), Bytes(n + " r" + rev));
            string mods = Path.Combine(coreTmp, "mods", TestWorld.ModId);
            Directory.CreateDirectory(mods);
            File.WriteAllBytes(Path.Combine(mods, "data.txt"), Bytes("data r" + rev));
            if (Directory.Exists(core))
            {
                if (Directory.Exists(coreOld)) Directory.Delete(coreOld, true);
                MoveFolder(core, coreOld);
            }
            MoveFolder(coreTmp, core);

            WriteReplace(Path.Combine(dir, "flow.csm"), Bytes("flow r" + rev), overwrite);
            WriteReplace(Path.Combine(dir, "saveInfo.csm"), FakeCodec.Build(spec), overwrite);

            string terrains = Path.Combine(dir, "terrains");
            Directory.CreateDirectory(terrains);
            for (int i = 0; i < 16; i++)
            {
                string name = (i % 4) + "_" + (i / 4) + ".csm";
                string target = Path.Combine(terrains, name);
                bool changed = rev == 0 || (i + rev) % 4 == 0;
                string from = copyFrom == null ? null : Path.Combine(copyFrom, "terrains", name);
                if (!overwrite && !changed && from != null && File.Exists(from))
                    File.Copy(from, target);
                else
                    WriteReplace(target, Bytes("terrain " + name + " r" + rev), overwrite);
            }
        }

        // Windows itself (antivirus, indexer) sometimes opens a new file for a moment, and then its folder cannot move. Measured without
        // the mod: 5 of 1000 simulated saves. LockTests proves that the mod's own open files do not block these moves.
        private static void MoveFolder(string from, string to)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.Move(from, to);
                    return;
                }
                catch (IOException) when (attempt < 40)
                {
                    System.Threading.Thread.Sleep(50);
                }
            }
        }

        private static void WriteReplace(string path, byte[] data, bool replace)
        {
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (replace && File.Exists(path)) File.Replace(tmp, path, path + ".old");
            else File.Move(tmp, path);
        }

        private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
    }
}
