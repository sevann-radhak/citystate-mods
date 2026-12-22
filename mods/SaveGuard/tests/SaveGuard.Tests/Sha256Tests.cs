using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class Sha256Tests
    {
        private static string Hash(Sha256 sha, byte[] data, int step)
        {
            var part = new byte[step];
            for (int i = 0; i < data.Length; i += step)
            {
                int count = Math.Min(step, data.Length - i);
                Array.Copy(data, i, part, 0, count);
                sha.Add(part, count);
            }
            return sha.Finish();
        }

        [Fact]
        public void Windows_gives_the_fast_one_and_without_it_the_managed_one_works()
        {
            using (var fast = new Sha256()) Assert.True(fast.Native);
            using (var slow = new Sha256(IntPtr.Zero)) Assert.False(slow.Native);
        }

        [Theory]
        [InlineData("", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
        [InlineData("abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
        public void Published_values(string text, string expected)
        {
            byte[] data = Encoding.ASCII.GetBytes(text);
            using (var fast = new Sha256()) Assert.Equal(expected, Hash(fast, data, 16));
            using (var slow = new Sha256(IntPtr.Zero)) Assert.Equal(expected, Hash(slow, data, 16));
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(55, 55)]
        [InlineData(56, 7)]
        [InlineData(64, 64)]
        [InlineData(1000, 333)]
        [InlineData((1 << 20) + 17, 1 << 20)]
        public void Both_give_the_same_value_as_the_framework(int size, int step)
        {
            var data = new byte[size];
            new Random(size).NextBytes(data);
            string expected = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            using (var fast = new Sha256()) Assert.Equal(expected, Hash(fast, data, step));
            using (var slow = new Sha256(IntPtr.Zero)) Assert.Equal(expected, Hash(slow, data, step));
        }

        [Fact]
        public void Hash_of_a_file_and_of_its_copy()
        {
            string folder = Directory.CreateTempSubdirectory("sg-sha").FullName;
            try
            {
                string from = Path.Combine(folder, "a"), to = Path.Combine(folder, "b");
                var data = new byte[3_000_001];
                new Random(3).NextBytes(data);
                File.WriteAllBytes(from, data);
                string expected = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
                Assert.Equal(expected, FileOps.CopyAndHash(from, to));
                Assert.Equal(expected, FileOps.Hash(from));
                Assert.Equal(data, File.ReadAllBytes(to));
                File.WriteAllBytes(from, Array.Empty<byte>());
                Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", FileOps.CopyAndHash(from, to));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
