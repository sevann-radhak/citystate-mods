using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

namespace SaveGuard.Core
{
    public sealed class SlotFile
    {
        public string Rel, Full;
        public long Size, Time;
    }

    internal static class Layout
    {
        public const long ReserveBytes = 1024L * 1024 * 1024;

        private static readonly string[] CoreFiles =
        {
            "misc", "economy", "paths", "buildings", "roads", "intersections", "props", "fences",
        };

        public static string Id8(string id)
        {
            return id.Substring(0, 8);
        }

        public static string NewId()
        {
            return Guid.NewGuid().ToString("N");
        }

        public static string Native(string rel)
        {
            return rel.Replace('/', '\\');
        }

        public static string Rel(string root, string full)
        {
            return full.Substring(root.Length + 1).Replace('\\', '/');
        }

        public static bool SameCity(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static string FolderName(DateTime local, BackupKind kind)
        {
            string word = kind == BackupKind.Autosave ? "Autosave" : kind == BackupKind.Opened ? "Opened" : "Manual";
            return local.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture) + " " + word;
        }

        // The folder of a restored save, like a save of the game: "<save name>_<date>".
        public static string SlotName(string saveName, DateTime utc)
        {
            return saveName + "_" + utc.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture);
        }

        public static string SaveName(string slotName) => slotName.Split('_')[0];

        public static string FreshFolder(string parent, string name)
        {
            string candidate = Path.Combine(parent, name);
            int n = 2;
            while (Directory.Exists(candidate) || File.Exists(candidate))
            {
                candidate = Path.Combine(parent, name + " (" + n.ToString(CultureInfo.InvariantCulture) + ")");
                n++;
            }
            return candidate;
        }

        public static void Retry(Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (IOException) when (attempt < 10) { Thread.Sleep(200); }
                catch (UnauthorizedAccessException) when (attempt < 10) { Thread.Sleep(200); }
            }
        }

        public static bool SlotComplete(string slot)
        {
            if (!File.Exists(Path.Combine(slot, "saveInfo.csm"))) return false;
            if (File.Exists(Path.Combine(slot, "save.inprogress"))) return false;
            foreach (var name in CoreFiles)
            {
                if (!File.Exists(Path.Combine(slot, "core", name + ".csm"))) return false;
            }
            return true;
        }

        public static List<SlotFile> EnumerateSlot(string slot)
        {
            var list = new List<SlotFile>();
            Walk(slot, slot, list);
            list.Sort((a, b) => string.CompareOrdinal(a.Rel, b.Rel));
            return list;
        }

        public static long DirectorySize(string dir)
        {
            long total = 0;
            foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                total += new FileInfo(file).Length;
            }
            return total;
        }

        private static void Walk(string slot, string dir, List<SlotFile> list)
        {
            string terrains = Path.Combine(slot, "terrains");
            bool filtered = dir == slot || string.Equals(dir, terrains, StringComparison.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(dir))
            {
                string name = Path.GetFileName(file);
                if (filtered && (IsOld(name) || name == "save.inprogress")) continue;
                // A backup that was copied into Saves by hand still has the data file of the mod.
                if (dir == slot && name == BackupFile.FileName) continue;
                var info = new FileInfo(file);
                list.Add(new SlotFile { Rel = Rel(slot, file), Full = file, Size = info.Length, Time = info.LastWriteTimeUtc.Ticks });
            }
            foreach (var sub in Directory.GetDirectories(dir))
            {
                if (filtered && IsOld(Path.GetFileName(sub))) continue;
                Walk(slot, sub, list);
            }
        }

        private static bool IsOld(string name)
        {
            return name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".old", StringComparison.OrdinalIgnoreCase);
        }
    }
}
