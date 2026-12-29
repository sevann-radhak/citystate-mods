using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>
    /// The game particle of each look of a place. The only place that knows which particle a look uses. Only the six particle types
    /// of 1.7 are used here.
    /// </summary>
    internal static class PlaceLooks
    {
        /// <summary>
        /// The flame particle of a flame look. False: the place is not drawn (sparks). <paramref name="sizeStep"/> and
        /// <paramref name="quality"/> are kept for the other looks; they are not used yet.
        /// </summary>
        internal static bool TryFlame(PlaceLook look, int sizeStep, EffectsQuality quality, out FireSmoke.Plume plume)
        {
            switch (look)
            {
                case PlaceLook.SmallFlame:
                    plume = FireSmoke.Plume.FlamesSmall;
                    return true;
                case PlaceLook.WindowFlame:
                case PlaceLook.LowFlame:
                    plume = FireSmoke.Plume.Flames;
                    return true;
                case PlaceLook.RoofFlame:
                case PlaceLook.WallFlame:
                    plume = FireSmoke.Plume.FlamesLarge;
                    return true;
                default:
                    // Sparks: not drawn.
                    plume = FireSmoke.Plume.Flames;
                    return false;
            }
        }

        /// <summary>The smoke particle of a smoke look at one moment.</summary>
        /// <param name="look">The look of the place.</param>
        /// <param name="stage">The stage of the smoke of the fire now.</param>
        /// <param name="smoulderIsBlack">True when a smoulder has its black smoke (its flames have come), or the building is lost.</param>
        internal static FireSmoke.Plume Smoke(PlaceLook look, SmokeLook stage, bool smoulderIsBlack)
        {
            if (look == PlaceLook.SmoulderSmoke)
            {
                if (stage == SmokeLook.Steam) return FireSmoke.Plume.Steam;
                return smoulderIsBlack ? FireSmoke.Plume.Smoke : FireSmoke.Plume.Thin;
            }

            switch (stage)
            {
                case SmokeLook.Thin: return FireSmoke.Plume.Thin;
                case SmokeLook.Steam: return FireSmoke.Plume.Steam;
                default: return FireSmoke.Plume.Smoke;
            }
        }
    }
}
