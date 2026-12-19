using System;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>The game version the copied formulas were checked with (P9). Information only: the self-checks decide.</summary>
    public static class GameFingerprint
    {
        /// <summary>SHA256 of Assembly-CSharp.dll ("Early Access v1.2") where the formulas were checked (2026-12-19).</summary>
        public const string Verified = "e1f161fc24a20627129f86c06aebea9b344e6eea7b7593350f65627ad77b3ff8";

        /// <summary>True when the hash is the verified one (case ignored). Null when the hash is unknown (null or empty).</summary>
        public static bool? IsVerified(string sha256Hex)
        {
            return string.IsNullOrEmpty(sha256Hex) ? (bool?)null : string.Equals(sha256Hex, Verified, StringComparison.OrdinalIgnoreCase);
        }
    }
}
