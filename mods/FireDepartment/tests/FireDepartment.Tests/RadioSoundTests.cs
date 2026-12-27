using System;
using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class RadioSoundTests
    {
        private const int Rate = 24000;

        [Fact]
        public void Lines_are_cut_at_long_silences_and_not_at_short_pauses()
        {
            var sound = new List<float>();
            Silence(sound, 0.5);
            Tone(sound, 1.0, 1000);
            Silence(sound, 2.0);
            Tone(sound, 0.7, 800);
            Silence(sound, 0.6); // a pause inside a sentence
            Tone(sound, 0.7, 800);
            Silence(sound, 2.0);
            Tone(sound, 1.2, 600);

            List<SpeechPart> parts = RadioSound.Split(sound.ToArray(), Rate);

            Assert.Equal(3, parts.Count);
            Assert.InRange(parts[0].Start / (double)Rate, 0.4, 0.5);
            Assert.InRange(parts[0].Length / (double)Rate, 1.0, 1.15);
            Assert.InRange(parts[1].Length / (double)Rate, 2.0, 2.15);
            Assert.Equal(sound.Count, parts[2].Start + parts[2].Length);
        }

        [Fact]
        public void Faint_noise_is_silence_and_a_tick_is_not_a_line()
        {
            var sound = new List<float>();
            Tone(sound, 1.0, 1000);
            Tone(sound, 1.0, 1000, 0.005f);
            Tone(sound, 0.05, 1000);
            Tone(sound, 1.0, 1000, 0.005f);
            Tone(sound, 1.0, 1000);

            Assert.Equal(2, RadioSound.Split(sound.ToArray(), Rate).Count);
        }

        [Fact]
        public void A_silent_recording_has_no_lines() => Assert.Empty(RadioSound.Split(new float[Rate * 3], Rate));

        [Fact]
        public void Two_channels_become_their_mean() => Assert.Equal(new[] { 0.5f, -0.25f }, RadioSound.Mono(new[] { 1f, 0f, 0f, -0.5f }, 2));

        [Theory]
        [InlineData(60, false)]
        [InlineData(1000, true)]
        [InlineData(9000, false)]
        public void Only_the_band_of_a_radio_passes(double hertz, bool passes)
        {
            var sound = new List<float>();
            Tone(sound, 1.0, hertz);
            float[] samples = sound.ToArray();

            RadioSound.Band(samples, Rate);

            float peak = samples.Skip(Rate / 2).Max(Math.Abs);
            if (passes) Assert.True(peak > 0.4f, peak.ToString());
            else Assert.True(peak < 0.05f, peak.ToString());
        }

        [Fact]
        public void The_effect_adds_a_click_at_both_ends_and_a_light_noise()
        {
            var sound = new List<float>();
            Tone(sound, 1.0, 1000, 0.1f);
            float[] samples = sound.ToArray();

            float[] line = RadioSound.Effect(samples, new SpeechPart(0, samples.Length), Rate);

            int edge = (line.Length - samples.Length) / 2;
            Assert.True(edge > 0);
            Assert.True(line.Take(Rate / 100).Max(Math.Abs) > 0.05f);
            Assert.True(line.Skip(line.Length - Rate / 100).Max(Math.Abs) > 0.02f);
            float between = line.Skip(edge / 2).Take(edge / 3).Max(Math.Abs);
            Assert.InRange(between, 0.001f, 0.08f);
            Assert.InRange(line.Skip(edge + Rate / 2).Take(Rate / 4).Max(Math.Abs), 0.6f, 1f); // a quiet voice gets the common level
            Assert.All(line, value => Assert.InRange(value, -1f, 1f));
            Assert.Equal(line, RadioSound.Effect(samples, new SpeechPart(0, samples.Length), Rate));
            Assert.Equal(0.1f, samples.Max(), 3); // the recording is not changed
        }

        private static void Silence(List<float> sound, double seconds) => sound.AddRange(new float[(int)(seconds * Rate)]);

        private static void Tone(List<float> sound, double seconds, double hertz, float height = 0.5f)
        {
            int count = (int)(seconds * Rate);
            for (int i = 0; i < count; i++) sound.Add(height * (float)Math.Sin(2.0 * Math.PI * hertz * i / Rate));
        }
    }
}
