using System.IO;
using System.Linq;
using System.Text;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class WavTests
    {
        // A WAV file in memory. A "LIST" part of an odd size stands before the data, as programs write them.
        private static byte[] File(int bits, int channels, byte[] data, int format = 1, int rate = 44100, bool extensible = false)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(0);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(extensible ? 40 : 16);
            w.Write((ushort)(extensible ? 0xFFFE : format));
            w.Write((ushort)channels);
            w.Write(rate);
            w.Write(rate * channels * bits / 8);
            w.Write((ushort)(channels * bits / 8));
            w.Write((ushort)bits);
            if (extensible)
            {
                w.Write((ushort)22);
                w.Write((ushort)bits);
                w.Write(0);
                w.Write((ushort)format);
                w.Write(new byte[14]);
            }
            w.Write(Encoding.ASCII.GetBytes("LIST"));
            w.Write(3);
            w.Write(new byte[4]);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(data.Length);
            w.Write(data);
            w.Flush();
            return stream.ToArray();
        }

        [Fact]
        public void Reads_16_bit_stereo()
        {
            WavSound sound = Wav.Read(File(16, 2, new byte[] { 0x00, 0x40, 0x00, 0x80, 0xFF, 0x7F, 0x00, 0x00 }));
            Assert.Equal(2, sound.Channels);
            Assert.Equal(44100, sound.Rate);
            Assert.Equal(2, sound.Length);
            Assert.Equal(new[] { 0.5f, -1f, 32767f / 32768f, 0f }, sound.Samples);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Reads_24_bit_mono(bool extensible)
        {
            WavSound sound = Wav.Read(File(24, 1, new byte[] { 0x00, 0x00, 0x40, 0x00, 0x00, 0x80, 0x00, 0x00, 0xC0 }, extensible: extensible));
            Assert.Equal(1, sound.Channels);
            Assert.Equal(new[] { 0.5f, -1f, -0.5f }, sound.Samples);
        }

        [Fact]
        public void A_half_moment_at_the_end_is_left_out()
        {
            Assert.Equal(1, Wav.Read(File(16, 2, new byte[] { 1, 0, 2, 0, 3, 0 })).Length);
        }

        [Fact]
        public void Refuses_what_it_cannot_read()
        {
            byte[] data = { 0, 0, 0, 0 };
            Assert.Throws<InvalidDataException>(() => Wav.Read(new byte[0]));
            Assert.Throws<InvalidDataException>(() => Wav.Read(Encoding.ASCII.GetBytes("this is not a sound file")));
            Assert.Throws<InvalidDataException>(() => Wav.Read(File(8, 1, data)));
            Assert.Throws<InvalidDataException>(() => Wav.Read(File(16, 6, data)));
            Assert.Throws<InvalidDataException>(() => Wav.Read(File(16, 1, data, format: 3)));
            Assert.Throws<InvalidDataException>(() => Wav.Read(File(16, 1, data, rate: 0)));
            Assert.Throws<InvalidDataException>(() => Wav.Read(File(16, 1, new byte[0])));
            byte[] whole = File(16, 1, data);
            Assert.Throws<InvalidDataException>(() => Wav.Read(whole.Take(whole.Length - 2).ToArray()));
        }
    }
}
