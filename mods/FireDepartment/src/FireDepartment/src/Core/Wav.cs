using System;
using System.IO;

namespace FireDepartment.Core
{
    /// <summary>The sound of a WAV file: samples from -1 to 1, the channels of one moment one after the other.</summary>
    public sealed class WavSound
    {
        internal WavSound(int channels, int rate, float[] samples)
        {
            Channels = channels;
            Rate = rate;
            Samples = samples;
        }

        /// <summary>1 (mono) or 2 (stereo).</summary>
        public int Channels { get; }

        /// <summary>Samples of one channel in a second.</summary>
        public int Rate { get; }

        /// <summary>All samples of all channels.</summary>
        public float[] Samples { get; }

        /// <summary>Samples of one channel.</summary>
        public int Length => Samples.Length / Channels;
    }

    /// <summary>Reads a WAV file with PCM samples of 16 or 24 bit, mono or stereo. Any other file is an <see cref="InvalidDataException"/>.</summary>
    public static class Wav
    {
        private const int HeaderBytes = 12; // "RIFF", size, "WAVE"
        private const int ChunkHeaderBytes = 8;
        private const int FormatBytes = 16;
        private const int ExtensibleBytes = 40;
        private const int Pcm = 1;
        private const int Extensible = 0xFFFE;
        private const int LowestRate = 8000, HighestRate = 192000;

        public static WavSound Read(byte[] file)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (file.Length < HeaderBytes || !Is(file, 0, "RIFF") || !Is(file, 8, "WAVE")) throw new InvalidDataException("Not a WAV file.");

            int channels = 0, rate = 0, bits = 0, data = -1, dataBytes = 0;
            int at = HeaderBytes;
            while (at <= file.Length - ChunkHeaderBytes)
            {
                long size = Number(file, at + 4, 4);
                int body = at + ChunkHeaderBytes;
                if (size > file.Length - body) throw new InvalidDataException("A part of the file is cut off.");

                if (Is(file, at, "fmt "))
                {
                    if (size < FormatBytes) throw new InvalidDataException("The format part is too short.");
                    int format = (int)Number(file, body, 2);
                    if (format == Extensible && size >= ExtensibleBytes) format = (int)Number(file, body + 24, 2);
                    if (format != Pcm) throw new InvalidDataException("Only PCM sound is read, not format " + format + ".");
                    channels = (int)Number(file, body + 2, 2);
                    rate = (int)Number(file, body + 4, 4);
                    bits = (int)Number(file, body + 14, 2);
                }
                else if (Is(file, at, "data"))
                {
                    data = body;
                    dataBytes = (int)size;
                }
                // A part with an odd size has one more byte after it.
                long next = body + size + (size & 1);
                if (next > file.Length) break;
                at = (int)next;
            }

            if (channels < 1 || channels > 2) throw new InvalidDataException("Only mono and stereo are read.");
            if (bits != 16 && bits != 24) throw new InvalidDataException("Only 16 and 24 bit are read.");
            if (rate < LowestRate || rate > HighestRate) throw new InvalidDataException("Sample rate out of range: " + rate + ".");
            if (data < 0) throw new InvalidDataException("The file has no sound data.");

            int width = bits / 8;
            int count = dataBytes / (width * channels) * channels; // whole moments only
            if (count == 0) throw new InvalidDataException("The file has no samples.");

            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                int p = data + i * width;
                if (width == 2) samples[i] = (short)(file[p] | file[p + 1] << 8) / 32768f;
                else samples[i] = ((file[p] << 8 | file[p + 1] << 16 | file[p + 2] << 24) >> 8) / 8388608f;
            }
            return new WavSound(channels, rate, samples);
        }

        private static bool Is(byte[] file, int at, string name)
        {
            for (int i = 0; i < name.Length; i++)
            {
                if (file[at + i] != name[i]) return false;
            }
            return true;
        }

        // Little end first.
        private static long Number(byte[] file, int at, int bytes)
        {
            long value = 0;
            for (int i = 0; i < bytes; i++) value |= (long)file[at + i] << (8 * i);
            return value;
        }
    }
}
