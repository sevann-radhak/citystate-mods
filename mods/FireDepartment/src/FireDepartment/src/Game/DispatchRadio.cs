using System;
using System.Collections.Generic;
using System.IO;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The radio of the dispatcher and the crews: one 2D sound source. The lines are cut from Sounds/radio/dispatch-en.wav and
    /// crew-en.wav of the mod folder; without both files, each with all its lines, the radio is silent.
    /// </summary>
    internal sealed class DispatchRadio
    {
        // The lines of each voice, read one time for the whole launch. Null: no radio.
        private static AudioClip[][] clips;
        private static bool loaded;

        private readonly Transform parent;
        private readonly RadioDesk desk = new RadioDesk(new SeededDice(Environment.TickCount));
        private AudioSource source;
        private Vector3? lastOut; // where the last fire ended: its closing lines are heard near it

        internal DispatchRadio(Transform parent)
        {
            this.parent = parent;
        }

        internal static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                string folder = Path.Combine(Settings.Folder, "Sounds", "radio");
                string dispatch = Path.Combine(folder, "dispatch-en.wav"), crew = Path.Combine(folder, "crew-en.wav");
                if (!File.Exists(dispatch) || !File.Exists(crew))
                {
                    ModLog.Info("Radio: no files Sounds/radio/dispatch-en.wav and crew-en.wav, the radio is off");
                    return;
                }
                AudioClip[] dispatcher = ReadLines(dispatch, RadioRules.DispatchLines);
                AudioClip[] crews = dispatcher == null ? null : ReadLines(crew, RadioRules.CrewLines);
                if (crews != null) clips = new[] { dispatcher, crews }; // in the order of RadioVoice
            }
            catch (Exception ex)
            {
                ModLog.Warning("Radio: the files in Sounds/radio are not used: " + ex.Message);
            }
        }

        private static AudioClip[] ReadLines(string path, int expected)
        {
            WavSound sound = Wav.Read(File.ReadAllBytes(path));
            float[] mono = RadioSound.Mono(sound.Samples, sound.Channels);
            List<SpeechPart> parts = RadioSound.Split(mono, sound.Rate);
            string name = Path.GetFileName(path);
            if (parts.Count != expected)
            {
                ModLog.Warning("Radio: Sounds/radio/" + name + " has " + parts.Count + " lines, not " + expected + ", the radio is off");
                return null;
            }

            var lines = new AudioClip[expected];
            for (int i = 0; i < expected; i++)
            {
                float[] samples = RadioSound.Effect(mono, parts[i], sound.Rate);
                lines[i] = AudioClip.Create(name + " " + i, samples.Length, 1, sound.Rate, false);
                lines[i].SetData(samples, 0);
            }
            return lines;
        }

        internal void Alarm(ActiveFire fire, IReadOnlyList<ActiveFire> active)
        {
            if (clips == null) return;
            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot != null) desk.Alarm(fire, City.KindOf(lot), active);
        }

        internal void Ended(ActiveFire fire, FireOutcome outcome, IReadOnlyList<ActiveFire> active)
        {
            if (clips == null) return;
            LotUnit lot = City.Lot(fire.LotIndex);
            lastOut = lot == null ? (Vector3?)null : lot.data.center;
            desk.Ended(fire, outcome, active);
        }

        /// <summary>For another city.</summary>
        internal void Reset()
        {
            desk.Clear();
            lastOut = null;
            if (source != null) source.Stop();
        }

        /// <summary>Each frame, after the fires. In a pause the radio waits.</summary>
        internal void Update(IReadOnlyList<ActiveFire> active, Trucks trucks)
        {
            if (clips == null) return;
            bool paused = Time.deltaTime <= 0f;
            if (!paused) desk.Advance(Time.unscaledDeltaTime);
            desk.Watch(active);

            Settings settings = Settings.Current;
            if (!settings.radio)
            {
                desk.Silence();
                if (source != null) source.Stop();
                return;
            }
            if (source == null && !Make()) return;
            if (paused)
            {
                source.Pause();
                return;
            }
            source.UnPause();

            bool busy = source.isPlaying;
            if (!busy && desk.Waiting == 0) return;
            RadioTier tier = TierNow(active, trucks);
            source.volume = RadioRules.Volume(settings.radioVolume, tier);
            if (!desk.TryNext(busy, settings.radioCalls, tier, out RadioTake take, out _)) return;
            source.clip = clips[(int)take.Voice][take.Line];
            source.Play();
        }

        private RadioTier TierNow(IReadOnlyList<ActiveFire> active, Trucks trucks)
        {
            if (Metropolis_Camera.cam == null) return RadioTier.Far;
            Vector3 eye = Metropolis_Camera.cam.transform.position;
            float fireMetres = float.PositiveInfinity;
            for (int i = 0; i < active.Count; i++)
            {
                LotUnit lot = City.Lot(active[i].LotIndex);
                if (lot != null) fireMetres = Mathf.Min(fireMetres, Vector3.Distance(eye, lot.data.center));
            }
            if (active.Count == 0 && lastOut is Vector3 at) fireMetres = Vector3.Distance(eye, at);
            return RadioRules.TierOf(trucks.NearestMetres(eye), fireMetres);
        }

        // In the mixer group of the siren of the game.
        private bool Make()
        {
            AudioSource siren = TrafficManager._.siren;
            if (siren == null) return false; // the next frame tries again

            var host = new GameObject("Fire radio");
            host.transform.SetParent(parent, false);
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = siren.outputAudioMixerGroup;
            source.spatialBlend = 0f;
            return true;
        }
    }
}
