using FireDepartment.Game;
using UnityEngine;

namespace FireDepartment.UI
{
    internal static class CameraJump
    {
        /// <summary>Called by button clicks, which the game does not protect.</summary>
        internal static void To(float x, float z)
        {
            ModLog.Try("Camera", () =>
            {
                var place = new Vector3(x, 0f, z);
                place.y = SGModEdit.GroundHeight(place);
                Metropolis_Camera._.MoveCameraTo(place);
            });
        }
    }
}
