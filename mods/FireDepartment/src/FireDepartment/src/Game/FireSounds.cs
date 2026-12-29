using System;
using System.IO;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The sound of the pump and of the water at the nearest fire where trucks spray: two sources in all. The sounds are the files
    /// Sounds/pump.wav and Sounds/water.wav of the mod folder; a missing or bad file leaves its source silent.
    /// </summary>
    internal sealed class FireSounds
    {
        // Against the siren of the game: quieter, and heard half as far.
        private const float VolumeShare = 0.6f;
        private const float ReachShare = 0.5f;

        // Read one time for the whole launch. Null: no sound.
        private static AudioClip pumpClip, waterClip;
        private static bool loaded;

        private readonly Transform parent;
        private readonly WaterJets jets;
        private AudioSource pump, water;
        private bool made, playing;

        internal FireSounds(Transform parent, WaterJets jets)
        {
            this.parent = parent;
            this.jets = jets;
        }

        internal static void Load()
        {
            if (loaded) return;
            loaded = true;
            pumpClip = ReadClip("pump.wav");
            waterClip = ReadClip("water.wav");
        }

        // One line in the log for a file that cannot be used. Shared with the sound of the fires.
        internal static AudioClip ReadClip(string name)
        {
            try
            {
                string path = Path.Combine(Settings.Folder, "Sounds", name);
                if (!File.Exists(path))
                {
                    ModLog.Info("Sounds: no file Sounds/" + name + ", this sound is off");
                    return null;
                }
                WavSound sound = Wav.Read(File.ReadAllBytes(path));
                AudioClip clip = AudioClip.Create(name, sound.Length, sound.Channels, sound.Rate, false);
                clip.SetData(sound.Samples, 0);
                return clip;
            }
            catch (Exception ex)
            {
                ModLog.Warning("Sounds: Sounds/" + name + " is not used: " + ex.Message);
                return null;
            }
        }

        /// <summary>Each frame, after the water. In a pause the sounds wait.</summary>
        internal void Update()
        {
            if (!Settings.Current.fireSounds || !jets.TryGetSpray(out Vector3 pumpAt, out Vector3 waterAt))
            {
                Stop();
                return;
            }
            if (!made) Make();
            bool paused = Time.deltaTime <= 0f;
            Play(pump, pumpAt, paused);
            Play(water, waterAt, paused);
        }

        internal void Stop()
        {
            if (!playing) return;
            playing = false;
            if (pump != null) pump.Stop();
            if (water != null) water.Stop();
        }

        private void Play(AudioSource source, Vector3 at, bool paused)
        {
            if (source == null) return;
            source.transform.position = at;
            playing = true;
            if (paused)
            {
                if (source.isPlaying) source.Pause();
                return;
            }
            source.UnPause();
            if (!source.isPlaying) source.Play();
        }

        private void Make()
        {
            AudioSource siren = TrafficManager._.siren;
            if (siren == null) return; // the next frame tries again
            made = true;
            pump = MakeSource(siren, parent, "Fire pump sound", pumpClip, VolumeShare, ReachShare);
            water = MakeSource(siren, parent, "Fire water sound", waterClip, VolumeShare, ReachShare);
        }

        // In the mixer group of the siren of the game, with its 3D settings. The volume and the reach are shares of the siren's.
        internal static AudioSource MakeSource(AudioSource siren, Transform parent, string name, AudioClip clip, float volumeShare, float reachShare)
        {
            if (clip == null) return null;

            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            AudioSource source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = clip;
            source.outputAudioMixerGroup = siren.outputAudioMixerGroup;
            source.spatialBlend = 1f;
            source.rolloffMode = siren.rolloffMode;
            if (siren.rolloffMode == AudioRolloffMode.Custom)
            {
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, siren.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }
            source.minDistance = siren.minDistance;
            source.maxDistance = Mathf.Max(siren.minDistance + 1f, siren.maxDistance * reachShare);
            source.volume = siren.volume * volumeShare;
            source.priority = siren.priority;
            source.spread = siren.spread;
            source.dopplerLevel = 0f; // the source jumps from one truck to another
            return source;
        }
    }
}
