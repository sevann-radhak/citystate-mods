using System;

namespace CityChallenges.Game
{
    /// <summary>
    /// The options of the mod, kept with SGModSettings. Plain fields only: JsonUtility cannot write lists of mod classes.
    /// The field names are the file's keys: do not rename them.
    /// </summary>
    [Serializable]
    public sealed class ModSettings
    {
        /// <summary>The follow panel is shown.</summary>
        public bool showPanel = true;

        /// <summary>Medal notices are shown. Fireworks and the cash prize are not affected.</summary>
        public bool showNotices = true;

        /// <summary>Fireworks at each new city year, from mayor level 2. On by default.</summary>
        public bool yearlyFireworks = true;

        /// <summary>Pay a cash prize for live medals. Off by default.</summary>
        public bool prize = false;

        /// <summary>The benefits of the chosen path are paid, and the yearly festival with them. On by default. Off: nothing is paid.</summary>
        public bool benefits = true;

        /// <summary>Follow panel place (top left corner, screen units), saved after a drag. Below 0: not placed yet.</summary>
        public float panelX = -1f;

        /// <summary>Follow panel place (top left corner, screen units), saved after a drag. Below 0: not placed yet.</summary>
        public float panelY = -1f;

        /// <summary>The welcome guide was shown once.</summary>
        public bool guideSeen = false;

        /// <summary>The "What's new" card that the player has seen (WhatsNewRule.CardVersion). Empty after 1.0.</summary>
        public string seenVersion = "";
    }
}
