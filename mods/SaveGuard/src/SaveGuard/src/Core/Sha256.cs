using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace SaveGuard.Core
{
    // SHA-256 of Windows. The managed one of the game's runtime is slow, and in a restore the player waits for it.
    // Without bcrypt.dll, or with a wrong result for a known text, the managed one does the work.
    internal sealed class Sha256 : IDisposable
    {
        private const string Known = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"; // of "abc"
        private static readonly IntPtr Algorithm = Open();

        private readonly SHA256 _managed;
        private IntPtr _hash;

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(out IntPtr algorithm, string name, string implementation, uint flags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptCreateHash(IntPtr algorithm, out IntPtr hash, IntPtr state, int stateSize, IntPtr secret, int secretSize, uint flags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptHashData(IntPtr hash, byte[] data, int size, uint flags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptFinishHash(IntPtr hash, byte[] result, int size, uint flags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptDestroyHash(IntPtr hash);

        public Sha256() : this(Algorithm) { }

        internal Sha256(IntPtr algorithm)
        {
            if (algorithm != IntPtr.Zero && BCryptCreateHash(algorithm, out _hash, IntPtr.Zero, 0, IntPtr.Zero, 0, 0) == 0) return;
            _hash = IntPtr.Zero;
            _managed = SHA256.Create();
        }

        public bool Native => _managed == null;

        public void Add(byte[] data, int count)
        {
            if (_managed != null) _managed.TransformBlock(data, 0, count, null, 0);
            else Check(BCryptHashData(_hash, data, count, 0));
        }

        public string Finish()
        {
            byte[] result;
            if (_managed != null)
            {
                _managed.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                result = _managed.Hash;
            }
            else
            {
                result = new byte[32];
                Check(BCryptFinishHash(_hash, result, result.Length, 0));
            }
            return BitConverter.ToString(result).Replace("-", "").ToLowerInvariant();
        }

        public void Dispose()
        {
            _managed?.Dispose();
            if (_hash != IntPtr.Zero) BCryptDestroyHash(_hash);
            _hash = IntPtr.Zero;
        }

        private static void Check(int status)
        {
            if (status != 0) throw new CryptographicException("bcrypt status 0x" + status.ToString("x8"));
        }

        private static IntPtr Open()
        {
            try
            {
                if (BCryptOpenAlgorithmProvider(out IntPtr algorithm, "SHA256", null, 0) != 0) return IntPtr.Zero;
                using (var sha = new Sha256(algorithm))
                {
                    byte[] text = Encoding.ASCII.GetBytes("abc");
                    sha.Add(text, text.Length);
                    return sha.Finish() == Known ? algorithm : IntPtr.Zero;
                }
            }
            catch (DllNotFoundException) { return IntPtr.Zero; }
            catch (EntryPointNotFoundException) { return IntPtr.Zero; }
            catch (CryptographicException) { return IntPtr.Zero; }
        }
    }
}
