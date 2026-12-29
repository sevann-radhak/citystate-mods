using System;

namespace CityChallenges.Logic
{
    /// <summary>Why the inside view ends. None: it goes on.</summary>
    public enum InsideEnd { None, ModelGone, Moved, Following, OtherScreen, CameraTaken, PlayerMoved }

    /// <summary>What the inside view reads in one frame. The offsets are horizontal distances in metres; the height is never compared.</summary>
    public struct InsideFrame
    {
        public bool ModelCurrent;
        public bool HolderMoved;
        public bool Following;
        public bool OtherScreen;
        public float FollowerOff;
        public float LookOff;
        public bool MoveInput;
    }

    /// <summary>The rules that end the inside view and the light of its lamps. Pure code: no Unity types.</summary>
    public static class InsideRules
    {
        /// <summary>A camera follower this far from our point means somebody else took the camera, in metres.</summary>
        public const float FollowerLimit = 0.5f;

        /// <summary>A look-at this far from our point is a move of the map (with an input), in metres.</summary>
        public const float LookLimit = 0.01f;

        /// <summary>
        /// The reason the view ends, in this order: the model is gone; the holder moved; the game follows an agent; another screen is open;
        /// the camera follower was taken; the player moved the map (look offset with a move input). Else None.
        /// </summary>
        public static InsideEnd Judge(InsideFrame frame)
        {
            if (!frame.ModelCurrent) return InsideEnd.ModelGone;
            if (frame.HolderMoved) return InsideEnd.Moved;
            if (frame.Following) return InsideEnd.Following;
            if (frame.OtherScreen) return InsideEnd.OtherScreen;
            if (frame.FollowerOff > FollowerLimit) return InsideEnd.CameraTaken;
            if (frame.LookOff > LookLimit && frame.MoveInput) return InsideEnd.PlayerMoved;
            return InsideEnd.None;
        }

        /// <summary>
        /// The light factor of the lamps: dayFactor to the power of (1 - dusk). Night (dusk 1) gives 1; day gives dayFactor.
        /// The dusk is limited to 0..1. A dayFactor below 1, or not a number, counts as 1.
        /// </summary>
        public static float LampFactor(float dusk, float dayFactor)
        {
            float day = float.IsNaN(dayFactor) || dayFactor < 1f ? 1f : dayFactor;
            float d = float.IsNaN(dusk) ? 0f : Math.Max(0f, Math.Min(1f, dusk));
            return (float)Math.Pow(day, 1.0 - d);
        }
    }
}
