using System;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// 1.8.0: a click on a button of the game or of another mod while the camera follows a vehicle. For a short
    /// time City Advisor does not move the camera. If the camera moved far, another code moved it: the follow stops.
    /// Pure logic.
    /// </summary>
    public sealed class FollowRelease
    {
        public const float WaitSeconds = 1f;
        public const float MovedMeters = 40f;

        private bool waiting;
        private float clickedAt;
        private float clickX;
        private float clickZ;

        /// <summary>True while the one-second wait runs.</summary>
        public bool Waiting => waiting;

        /// <summary>A click outside City Advisor. The screen centre on the ground at the click is kept.</summary>
        public void Clicked(float now, float x, float z)
        {
            waiting = true;
            clickedAt = now;
            clickX = x;
            clickZ = z;
        }

        /// <summary>
        /// True once when other code moved the camera during the wait. False when the wait ends without a move, or
        /// when there is no wait.
        /// </summary>
        public bool ShouldStop(float now, float x, float z)
        {
            if (!waiting)
            {
                return false;
            }

            float dx = x - clickX;
            float dz = z - clickZ;
            if (Math.Sqrt((dx * dx) + (dz * dz)) > MovedMeters)
            {
                Clear();
                return true;
            }

            if (now - clickedAt >= WaitSeconds)
            {
                Clear();
            }

            return false;
        }

        public void Clear()
        {
            waiting = false;
        }
    }
}
