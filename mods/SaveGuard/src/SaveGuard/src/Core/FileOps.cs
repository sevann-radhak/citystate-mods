using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SaveGuard.Core
{
    public static class FileOps
    {
        private const int BufferSize = 1 << 20;
        [ThreadStatic] private static byte[] _buffer;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateHardLinkW(string newFileName, string existingFileName, IntPtr securityAttributes);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDiskFreeSpaceExW(string folder, out ulong available, out ulong total, out ulong free);

        // False for a read-only file too: Windows does not delete such a link, and its attribute is the one of the first file.
        public static bool HardLink(string newPath, string existingPath)
        {
            try
            {
                return (File.GetAttributes(existingPath) & FileAttributes.ReadOnly) == 0 && CreateHardLinkW(newPath, existingPath, IntPtr.Zero);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        // The drive of the folder itself, also when it is a link to another drive.
        public static long FreeSpace(string folder)
        {
            ulong available, total, free;
            if (!GetDiskFreeSpaceExW(folder, out available, out total, out free)) throw new IOException("No free space for " + folder);
            return (long)Math.Min(available, long.MaxValue);
        }

        // A staged file is a hard link to a file of a live save. With these share flags the game can still move, replace and delete it.
        public static FileStream OpenShared(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
        }

        public static string Hash(string path)
        {
            byte[] buffer = _buffer ?? (_buffer = new byte[BufferSize]);
            using (var stream = OpenShared(path))
            using (var sha = new Sha256())
            {
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) sha.Add(buffer, read);
                return sha.Finish();
            }
        }

        public static string Hash(byte[] bytes)
        {
            using (var sha = new Sha256())
            {
                sha.Add(bytes, bytes.Length);
                return sha.Finish();
            }
        }

        public static string CopyAndHash(string from, string to)
        {
            byte[] buffer = _buffer ?? (_buffer = new byte[BufferSize]);
            using (var source = OpenShared(from))
            using (var target = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            using (var sha = new Sha256())
            {
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    sha.Add(buffer, read);
                    target.Write(buffer, 0, read);
                }
                target.Flush(true);
                return sha.Finish();
            }
        }
    }
}
