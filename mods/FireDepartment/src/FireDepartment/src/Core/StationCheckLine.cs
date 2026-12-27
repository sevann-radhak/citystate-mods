namespace FireDepartment.Core
{
    /// <summary>The one log line for a fire station that had no model after a load.</summary>
    public static class StationCheckLine
    {
        /// <summary>repaired: the game has a model now. error: why the repair failed, null when there is no error.</summary>
        public static string Of(int lot, string styleId, int floors, bool repaired, string error)
        {
            string line = "Fire station without a model after the load: lot " + lot + ", style "
                + (string.IsNullOrEmpty(styleId) ? "(none)" : styleId) + ", floors " + floors + ". "
                + (repaired ? "Repaired." : "Not repaired.");
            return error == null ? line : line + " " + error;
        }
    }
}
