using System;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The explosions of the fires of one city: one gate, a play clock that stops in a pause, a small burst and a sound at each explosion
    /// that goes off. Owned by <see cref="FireRunner"/>. Shows and sounds only: it never changes a fire, the money, the damage or a save.
    /// </summary>
    internal sealed class Explosions
    {
        /// <summary>The largest explosion that is shown.</summary>
        internal const ExplosionSize LargestShown = ExplosionSize.Large;

        // The play clock moves at most this much per frame, in real seconds.
        private const double MaxFrameSeconds = 0.25;

        // The same level as the siren and the other sounds of the fires: one share of the siren, the full reach.
        private const float VolumeShare = 1f;
        private const float ReachShare = 1f;

        // Read one time for the whole launch. Null: no sound for that size.
        private static AudioClip small, medium, large;
        private static bool loaded;

        private readonly Transform parent;
        private readonly ExplosionGate gate = new ExplosionGate();
        private double playSeconds; // real seconds, not counting pauses: the clock of the gate
        private AudioSource source;
        private bool made;
        private float baseVolume;
        private bool pending; // a sound waits for its delay
        private double pendingAt; // play clock time when the sound starts
        private Vector3 pendingPlace;
        private ExplosionSize pendingSize;

        internal Explosions(Transform parent)
        {
            this.parent = parent;
        }

        internal static void Load()
        {
            if (loaded) return;
            loaded = true;
            small = FireSounds.ReadClip("burst-small.wav");
            medium = FireSounds.ReadClip("explosion-medium.wav");
            large = FireSounds.ReadClip("explosion-large.wav");
        }

        /// <summary>Each frame, before the fires. The clock stands still in a pause.</summary>
        internal void Frame()
        {
            if (Time.deltaTime > 0f) playSeconds += Math.Min(Time.unscaledDeltaTime, MaxFrameSeconds);
        }

        /// <summary>
        /// Asks the fire for its next explosion. When one goes off: its burst is shown, and its sound is planned at the delay from the
        /// camera. Called for a fire that burns or whose crew is there.
        /// </summary>
        internal void Check(FireEffects shown, ActiveFire fire)
        {
            if (!shown.TryExplosion(fire, playSeconds, Settings.Current.explosions, gate, out Explosion explosion)) return;
            Vector3 place = shown.Burst(explosion, fire.Elapsed);
            ModLog.Info("Explosion: " + explosion.Size + " at lot " + fire.LotIndex + (fire.Drill ? " (drill)" : ""));
            if (!Settings.Current.fireSounds) return;
            var camera = Metropolis_Camera.cam;
            double metres = camera == null ? double.NaN : (place - camera.transform.position).magnitude;
            pending = true;
            pendingAt = playSeconds + ExplosionRules.SoundDelay(metres);
            pendingPlace = place;
            pendingSize = explosion.Size;
        }

        /// <summary>Each frame, after the fires: the planned sound starts when its time has come. A pause pauses it.</summary>
        internal void PlaySound()
        {
            if (!Settings.Current.fireSounds || !Settings.Current.explosions)
            {
                Stop();
                return;
            }
            if (!made) Make();
            if (source == null) return;

            if (Time.deltaTime <= 0f)
            {
                if (source.isPlaying) source.Pause();
                return;
            }
            source.UnPause();
            if (!pending || playSeconds < pendingAt) return;

            pending = false;
            AudioClip clip = ClipOf(pendingSize);
            if (clip == null) return;
            source.clip = clip;
            source.transform.position = pendingPlace;
            source.volume = baseVolume * (float)ExplosionRules.SoundVolume(pendingSize);
            source.Play();
        }

        /// <summary>Silence: no planned sound, and the source stops.</summary>
        internal void Stop()
        {
            pending = false;
            if (source != null && source.isPlaying) source.Stop();
        }

        private static AudioClip ClipOf(ExplosionSize size)
        {
            switch (size)
            {
                case ExplosionSize.Large: return large;
                case ExplosionSize.Medium: return medium;
                default: return small;
            }
        }

        // In the mixer group of the siren of the game, as the pump and the water. The siren must be there: the next frame tries again.
        private void Make()
        {
            AudioSource siren = TrafficManager._.siren;
            if (siren == null) return;
            made = true;
            AudioClip any = small ?? medium ?? large;
            if (any == null) return;
            source = FireSounds.MakeSource(siren, parent, "Explosion sound", any, VolumeShare, ReachShare);
            if (source == null) return;
            source.loop = false;
            baseVolume = source.volume;
        }
    }
}
