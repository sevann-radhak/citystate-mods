using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>One spoken line in a recording: the first sample and the number of samples.</summary>
    public readonly struct SpeechPart
    {
        public SpeechPart(int start, int length)
        {
            Start = start;
            Length = length;
        }

        public int Start { get; }

        public int Length { get; }
    }

    /// <summary>Cuts a recording of several lines at its silences, and makes a line sound like a radio. All sound is mono.</summary>
    public static class RadioSound
    {
        /// <summary>Near silence of this length (seconds) or more ends a line. Shorter pauses are part of the sentence.</summary>
        public const double LineSilence = 0.8;

        /// <summary>The narrow band of a radio, in hertz.</summary>
        public const double LowestHertz = 300.0, HighestHertz = 3000.0;

        private const double Window = 0.02; // seconds
        private const double QuietShare = 0.03; // of the loudest sample: a window below it is silent
        private const double QuietLeast = 0.003;
        private const int PadWindows = 3; // kept around a line: soft starts and ends
        private const double ShortestLine = 0.3; // seconds of sound: less is a noise, not a line

        private const float Level = 0.8f; // the loudest sample of the voice of each line
        private const float Noise = 0.02f;
        private const float Click = 0.3f;
        private const double ClickSeconds = 0.015, EdgeSeconds = 0.08; // the click, and the whole part before and after the voice

        /// <summary>One channel: the mean of the channels of each moment.</summary>
        public static float[] Mono(float[] samples, int channels)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (channels <= 1) return samples;

            var mono = new float[samples.Length / channels];
            for (int i = 0; i < mono.Length; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += samples[i * channels + c];
                mono[i] = sum / channels;
            }
            return mono;
        }

        /// <summary>The lines of a recording, in their order.</summary>
        public static List<SpeechPart> Split(float[] samples, int rate)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (rate <= 0) throw new ArgumentOutOfRangeException(nameof(rate));

            var parts = new List<SpeechPart>();
            float peak = Peak(samples);
            double quiet = Math.Max(QuietLeast, peak * QuietShare);
            int size = Math.Max(1, (int)(rate * Window));
            int windows = (samples.Length + size - 1) / size;
            int silentToEnd = (int)Math.Round(LineSilence / Window);

            int first = -1, last = -1, loud = 0;
            for (int w = 0; w <= windows; w++)
            {
                bool end = w == windows;
                if (!end && Rms(samples, w * size, size) > quiet)
                {
                    if (first < 0) first = w;
                    last = w;
                    loud++;
                    continue;
                }
                if (first < 0 || (!end && w - last < silentToEnd)) continue;

                if (loud * Window >= ShortestLine - 1e-9)
                {
                    int from = Math.Max(0, (first - PadWindows) * size);
                    int to = (int)Math.Min(samples.Length, (long)(last + 1 + PadWindows) * size);
                    parts.Add(new SpeechPart(from, to - from));
                }
                first = -1;
                loud = 0;
            }
            return parts;
        }

        /// <summary>
        /// The line as heard on a radio: the narrow band, the same level for every line, a light noise, and a short click at the
        /// start and at the end. The result is longer than the line, and the same for the same input.
        /// </summary>
        public static float[] Effect(float[] samples, SpeechPart part, int rate)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));

            var voice = new float[part.Length];
            Array.Copy(samples, part.Start, voice, 0, part.Length);
            Band(voice, rate);
            float peak = Peak(voice);
            float gain = peak > 0f ? Level / peak : 0f;

            int edge = (int)(rate * EdgeSeconds), click = (int)(rate * ClickSeconds);
            var result = new float[part.Length + 2 * edge];
            var random = new Random(part.Length);
            for (int i = 0; i < result.Length; i++) result[i] = (float)(random.NextDouble() * 2.0 - 1.0) * Noise;
            Band(result, rate); // the noise comes through the same radio
            for (int i = 0; i < part.Length; i++) result[edge + i] += voice[i] * gain;
            for (int i = 0; i < click; i++)
            {
                float fade = 1f - (float)i / click;
                result[i] += (float)(random.NextDouble() * 2.0 - 1.0) * Click * fade;
                result[result.Length - click + i] += (float)(random.NextDouble() * 2.0 - 1.0) * Click * fade;
            }
            for (int i = 0; i < result.Length; i++) result[i] = Math.Max(-1f, Math.Min(1f, result[i]));
            return result;
        }

        /// <summary>Takes away what is below and above the band of a radio.</summary>
        public static void Band(float[] samples, int rate)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));

            double top = Math.Min(HighestHertz, rate * 0.45);
            for (int pass = 0; pass < 2; pass++) // two times: a steeper edge
            {
                Filter(samples, rate, LowestHertz, high: true);
                Filter(samples, rate, top, high: false);
            }
        }

        // A second order filter (Robert Bristow-Johnson), Q = 0.707.
        private static void Filter(float[] samples, int rate, double hertz, bool high)
        {
            double w = 2.0 * Math.PI * hertz / rate;
            double cos = Math.Cos(w), alpha = Math.Sin(w) / Math.Sqrt(2.0);
            double a0 = 1.0 + alpha, a1 = -2.0 * cos, a2 = 1.0 - alpha;
            double b0 = (high ? 1.0 + cos : 1.0 - cos) / 2.0;
            double b1 = high ? -(1.0 + cos) : 1.0 - cos;
            double x1 = 0.0, x2 = 0.0, y1 = 0.0, y2 = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                double x = samples[i];
                double y = (b0 * x + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1;
                x1 = x;
                y2 = y1;
                y1 = y;
                samples[i] = (float)y;
            }
        }

        private static float Peak(float[] samples)
        {
            float peak = 0f;
            foreach (float sample in samples) peak = Math.Max(peak, Math.Abs(sample));
            return peak;
        }

        private static double Rms(float[] samples, int from, int count)
        {
            int to = Math.Min(samples.Length, from + count);
            double sum = 0.0;
            for (int i = from; i < to; i++) sum += (double)samples[i] * samples[i];
            return to > from ? Math.Sqrt(sum / (to - from)) : 0.0;
        }
    }
}
