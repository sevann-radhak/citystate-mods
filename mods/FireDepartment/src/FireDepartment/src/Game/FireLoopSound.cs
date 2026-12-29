using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The sound of the fires: one looping source, at the nearest fire within its reach, from the camera. It fades out before it moves to
    /// another fire. The file is Sounds/fire-loop.wav of the mod folder; a missing or bad file leaves the sound silent.
    /// </summary>
    internal sealed class FireLoopSound
    {
        // Against the siren of the game: a share of its volume and of its reach, as the pump and the water.
        private const float VolumeShare = 0.5f;
        private const float ReachShare = 0.5f;

        // The longest time step of a fade, in real seconds.
        private const double MaxFadeSeconds = 0.1;

        // Read one time for the whole launch. Null: no sound.
        private static AudioClip clip;
        private static bool loaded;

        private readonly Transform parent;
        private AudioSource source;
        private bool made;
        private float baseVolume; // the volume of the source at full: a share of the siren
        private float reach; // metres: the maximum distance of the source
        private float unit; // the volume of the fire heard now, 0 to 1 (FireSoundRules), with the fade
        private ActiveFire heard; // the fire heard now, or null

        // The fires that count this frame, with their distances. Grown only when a fire is added.
        private double[] distances = Array.Empty<double>();
        private ActiveFire[] fires = Array.Empty<ActiveFire>();
        private FireEffects[] shown = Array.Empty<FireEffects>();

        internal FireLoopSound(Transform parent)
        {
            this.parent = parent;
        }

        internal static void Load()
        {
            if (loaded) return;
            loaded = true;
            clip = FireSounds.ReadClip("fire-loop.wav");
        }

        /// <summary>Each frame, after the lights of the fires. In a pause the sound waits. The fires without effects do not count.</summary>
        internal void Update(Dictionary<ActiveFire, FireEffects> effects)
        {
            var camera = Metropolis_Camera.cam;
            if (!Settings.Current.fireSounds || camera == null)
            {
                Stop();
                return;
            }
            if (!made) Make();
            if (source == null) return;

            Vector3 eye = camera.transform.position;
            int count = Gather(effects, eye);
            int index = FireSoundRules.Choose(distances, count, IndexOf(heard, count), reach);
            ActiveFire chosen = index >= 0 ? fires[index] : null;

            bool paused = Time.deltaTime <= 0f;
            if (paused)
            {
                if (source.isPlaying) source.Pause();
                return;
            }

            // Another fire, or none: the sound fades out first, then it moves.
            double target = 0.0;
            if (chosen == heard || unit <= 0f)
            {
                if (chosen != heard)
                {
                    heard = chosen;
                    if (chosen != null)
                    {
                        source.transform.position = shown[index].Center;
                        source.pitch = (float)FireSoundRules.Pitch(shown[index].Character);
                    }
                }
                if (heard != null) target = FireSoundRules.Volume(shown[index].Character, heard.Intensity);
            }

            unit = (float)FireSoundRules.Step(unit, target, Math.Min(Time.unscaledDeltaTime, MaxFadeSeconds));
            source.volume = baseVolume * unit;
            if (heard == null && unit <= 0f)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            source.UnPause();
            if (!source.isPlaying) source.Play();
        }

        /// <summary>Silence: the fire is not heard, and the source stops.</summary>
        internal void Stop()
        {
            heard = null;
            unit = 0f;
            if (source == null) return;
            source.volume = 0f;
            if (source.isPlaying) source.Stop();
        }

        // The fires that count, from the effects: not small, not saved, with a place to burn. Returns their number.
        private int Gather(Dictionary<ActiveFire, FireEffects> effects, Vector3 eye)
        {
            int count = 0;
            foreach (KeyValuePair<ActiveFire, FireEffects> pair in effects)
            {
                ActiveFire fire = pair.Key;
                FireEffects burning = pair.Value;
                if (fire.Level == FireLevel.Small || fire.Phase == FirePhase.Saved || !burning.HasPlaces) continue;
                if (count == fires.Length) Grow();
                fires[count] = fire;
                shown[count] = burning;
                distances[count] = (burning.Center - eye).magnitude;
                count++;
            }
            return count;
        }

        // Only when there are more fires than before: the arrays keep their size otherwise.
        private void Grow()
        {
            int size = Math.Max(4, fires.Length * 2);
            Array.Resize(ref distances, size);
            Array.Resize(ref fires, size);
            Array.Resize(ref shown, size);
        }

        private int IndexOf(ActiveFire fire, int count)
        {
            if (fire == null) return -1;
            for (int i = 0; i < count; i++)
            {
                if (fires[i] == fire) return i;
            }
            return -1;
        }

        // In the mixer group of the siren of the game, with its 3D settings. The siren must be there: the next frame tries again.
        private void Make()
        {
            AudioSource siren = TrafficManager._.siren;
            if (siren == null) return;
            made = true;
            source = FireSounds.MakeSource(siren, parent, "Fire sound", clip, VolumeShare, ReachShare);
            if (source == null) return;
            baseVolume = source.volume;
            reach = source.maxDistance;
        }
    }
}
