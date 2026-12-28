using System.Globalization;

namespace FireDepartment.Core
{
    /// <summary>
    /// Service and estate values of the lots, and the style IDs of our fire stations.
    /// A fire station is a police lot in the game's data: Hide turns it into a police lot while the
    /// fire station is not in use, Restore turns it back.
    /// </summary>
    public static class StationIds
    {
        /// <summary>Our mod ID: the style IDs of the mod start with it.</summary>
        public const string ModId = "fc531809ebd042f5a881af1f8d3bb7b8";

        /// <summary>Prefix of all style IDs of the mod.</summary>
        public const string Prefix = ModId + "/";

        /// <summary>Style ID of our own brick building. Older versions of the mod do not know it and show the first style.</summary>
        public const string BrickStyle = Prefix + "fire-brick";

        /// <summary>Police service (game value).</summary>
        public const byte PoliceService = 8;

        /// <summary>Fire service (game value).</summary>
        public const byte FireService = 9;

        /// <summary>Police estate (game value).</summary>
        public const byte PoliceEstate = 11;

        /// <summary>Fire estate (game value).</summary>
        public const byte FireEstate = 12;

        // Index used for a style ID that is not ours.
        private const int DefaultStyleIndex = 0;

        private const string StylePart = "fire-";

        /// <summary>Style ID of our station with an index. A negative index counts as 0.</summary>
        public static string StyleId(int index)
        {
            int i = index < 0 ? DefaultStyleIndex : index;
            return Prefix + StylePart + i.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>True when the style ID starts with our prefix (ordinal). Null is not ours.</summary>
        public static bool IsOurs(string styleId)
        {
            return styleId != null && styleId.StartsWith(Prefix, System.StringComparison.Ordinal);
        }

        /// <summary>
        /// True when the game names the police and fire services and estates as this mod expects. The numbers are read from
        /// the running game; a game with other numbers could give them to other buildings, so the mod changes no lot then.
        /// </summary>
        public static bool NumbersAreRight(string service8, string service9, string estate11, string estate12)
        {
            return (service8 == "Police" || service8 == "POL") && (service9 == "Fire" || service9 == "FIR")
                && (estate11 == "Police" || estate11 == "POL") && (estate12 == "Fire" || estate12 == "FIR");
        }

        /// <summary>True for a fire lot: service 9 or estate 12.</summary>
        public static bool IsFireLot(byte service, byte estate)
        {
            return service == FireService || estate == FireEstate;
        }

        /// <summary>
        /// True when a fire station must be a police station in the save. official: the fire service is not from this mod.
        /// Then another mod's stations stay as they are, but a station of this mod is still protected: its style ID is ours,
        /// or it was ours in the file of the last load. Stations of the game itself can always be loaded.
        /// </summary>
        public static bool MustHide(bool official, bool gameStations, bool wasOurs, string styleId)
        {
            return !official || (!gameStations && (wasOurs || IsOurs(styleId)));
        }

        /// <summary>Makes a fire lot a police lot for the game. Returns true when something changed.</summary>
        public static bool Hide(ref byte service, ref byte estate, ref string styleId)
        {
            if (!IsFireLot(service, estate)) return false;

            bool changed = service != PoliceService || estate != PoliceEstate;
            service = PoliceService;
            estate = PoliceEstate;

            if (!IsOurs(styleId))
            {
                styleId = StyleId(DefaultStyleIndex);
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Makes a hidden station a fire lot again. Only for a police lot with our style ID.
        /// official: the style ID is cleared. Returns true when something changed.
        /// </summary>
        public static bool Restore(ref byte service, ref byte estate, ref string styleId, bool official)
        {
            if (service != PoliceService || !IsOurs(styleId)) return false;

            bool changed = service != FireService || estate != FireEstate;
            service = FireService;
            estate = FireEstate;

            if (official && styleId != string.Empty)
            {
                styleId = string.Empty;
                changed = true;
            }
            return changed;
        }
    }
}
