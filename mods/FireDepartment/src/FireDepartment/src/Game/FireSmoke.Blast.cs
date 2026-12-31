using System;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// The picture of one medium or large explosion (see <see cref="BlastShape"/> and <see cref="BlastPicture"/>), started here because
    /// the smoke of the fires already runs once in each frame. The smoke and the flames of the fires do not change.
    /// </summary>
    internal sealed partial class FireSmoke
    {
        private readonly BlastSquare[] blastSquares = new BlastSquare[BlastShape.MaxSquares];
        private BlastPicture blastPicture;
        private bool blasting, blastFailed;
        private BlastFacts blastFacts;
        private Vector3 blastMiddle; // at the ground
        private float blastStart;

        /// <summary>
        /// Starts the picture of a medium or large explosion. It takes the place of one that still runs. A pause stops it.
        /// </summary>
        /// <param name="size">Medium or large.</param>
        /// <param name="at">Middle of the fireball.</param>
        /// <param name="ground">Height of the ground of the building.</param>
        /// <param name="half">Half of the larger side of the building, in metres.</param>
        /// <param name="quality">The option of the player.</param>
        internal void Blast(ExplosionSize size, Vector3 at, float ground, float half, EffectsQuality quality)
        {
            if (blastFailed || size == ExplosionSize.Small) return;
            blasting = true;
            blastFacts = new BlastFacts { Size = size, Quality = quality, Height = at.y - ground, HalfBuilding = half };
            blastMiddle = new Vector3(at.x, ground, at.z);
            blastStart = Time.time;
        }

        /// <summary>No more picture of the explosion, at once.</summary>
        internal void StopBlast()
        {
            blasting = false;
            blastPicture?.Hide();
        }

        // Each frame, after the smoke of the fires. An error stops the pictures of explosions only, with one line in the log.
        private void DrawBlast()
        {
            if (!blasting) return;
            try
            {
                double seconds = Time.time - blastStart;
                Camera camera = Metropolis_Camera.cam;
                if (BlastShape.Over(seconds) || !Settings.Current.explosions || camera == null)
                {
                    StopBlast();
                    return;
                }
                if (blastPicture == null) blastPicture = new BlastPicture();
                float wind = VPIGFloraManager._.windDirection * Mathf.Deg2Rad, windSpeed = Smoke._.windSpeed; // as the smoke of the fires
                blastFacts.WindX = Mathf.Cos(wind) * windSpeed;
                blastFacts.WindZ = Mathf.Sin(wind) * windSpeed;
                Vector3 toEye = camera.transform.position - (blastMiddle + Vector3.up * (float)blastFacts.Height);
                bool far = toEye.sqrMagnitude > BlastShape.FarMetres * BlastShape.FarMetres;
                Vector3 eye = toEye.normalized;
                int count = BlastShape.Fill(blastSquares, blastFacts, seconds, far, eye.x, eye.y, eye.z);
                blastPicture.Show(blastSquares, count, blastMiddle, camera.transform, seconds);
            }
            catch (Exception ex)
            {
                ModLog.Error("Explosion picture", ex);
                blastFailed = true;
                StopBlast();
            }
        }

        private void ReleaseBlast()
        {
            blastPicture?.Destroy();
            blastPicture = null;
        }
    }
}
