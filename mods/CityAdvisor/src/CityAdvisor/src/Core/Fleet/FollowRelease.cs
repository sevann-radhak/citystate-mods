using System;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// 1.8.0: a click on a button of the game or of another mod while the camera follows a vehicle. For a short
    /// time City Advisor does not move the camera. If the camera moved far, another code moved it: the follow stops.
    /// The button is looked for when the mouse goes down: at the release its own code has run already, and it can be
    /// hidden (Fire Department's message closes) or in another place (its fire icon, after the camera moved).
    /// Pure logic.
    /// </summary>
    public sealed class FollowRelease
    {
        public const float WaitSeconds = 1f;

        /// <summary>
        /// More than this away from the way City Advisor's own last move takes is a move of other code. A small number: with the panel
        /// open, or a fire near the vehicle, the camera moves only some tens of metres.
        /// </summary>
        public const float MovedMeters = 15f;

        private bool pressing;
        private bool seen;
        private float seenX;
        private float seenZ;
        private bool aimed;
        private float aimX;
        private float aimZ;
        private bool waiting;
        private float clickedAt;
        private float clickX;
        private float clickZ;

        /// <summary>True while the one-second wait runs.</summary>
        public bool Waiting => waiting;

        /// <summary>True while City Advisor must not move the camera: a button is held down, or the wait runs.</summary>
        public bool HoldsCamera => pressing || waiting;

        /// <summary>
        /// Every frame of a follow. <paramref name="pressed"/>: the mouse went down on a button that is not of City Advisor.
        /// <paramref name="held"/>: the mouse is down now. The wait starts at the release, from the screen centre of the frame
        /// before it: in the frame of the release the button may have moved the camera already.
        /// </summary>
        public void Frame(float now, bool pressed, bool held, float x, float z)
        {
            if (pressed)
            {
                pressing = true;
            }

            if (pressing && !held)
            {
                pressing = false;
                Clicked(now, seen ? seenX : x, seen ? seenZ : z);
            }

            seen = true;
            seenX = x;
            seenZ = z;
        }

        /// <summary>
        /// City Advisor moved the camera to this point. The camera can still be on its way when the mouse goes down: that way is not
        /// a move of other code.
        /// </summary>
        public void Aimed(float x, float z)
        {
            aimed = true;
            aimX = x;
            aimZ = z;
        }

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

            if (OffOwnWay(x, z) > MovedMeters)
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

        /// <summary>The distance from the way between the point of the click and the last point City Advisor moved the camera to.</summary>
        private double OffOwnWay(float x, float z)
        {
            double wayX = aimed ? aimX - clickX : 0.0;
            double wayZ = aimed ? aimZ - clickZ : 0.0;
            double length2 = (wayX * wayX) + (wayZ * wayZ);
            double dx = x - clickX;
            double dz = z - clickZ;
            double part = length2 > 0.0 ? Math.Max(0.0, Math.Min(1.0, ((dx * wayX) + (dz * wayZ)) / length2)) : 0.0;
            dx -= part * wayX;
            dz -= part * wayZ;
            return Math.Sqrt((dx * dx) + (dz * dz));
        }

        public void Clear()
        {
            pressing = false;
            seen = false;
            aimed = false;
            waiting = false;
        }
    }
}
