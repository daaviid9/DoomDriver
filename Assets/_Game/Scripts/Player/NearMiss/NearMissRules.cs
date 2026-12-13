using System;

namespace DoomDriver.NearMiss
{
    public enum NearMissTier
    {
        None = 0,
        Close = 1,
        Razor = 2
    }

    /// <summary>Immutable detection tunables (built from NearMissConfig).</summary>
    public readonly struct NearMissDetectionSettings
    {
        public float ThreatWindowSeconds { get; }
        public float LateDodgeSeconds { get; }
        public float CloseGap { get; }
        public float RazorGap { get; }
        public float MinSpeed { get; }

        public NearMissDetectionSettings(float threatWindowSeconds, float lateDodgeSeconds, float closeGap, float razorGap, float minSpeed)
        {
            if (threatWindowSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(threatWindowSeconds));
            if (lateDodgeSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(lateDodgeSeconds));
            if (closeGap <= 0f) throw new ArgumentOutOfRangeException(nameof(closeGap));
            if (razorGap < 0f || razorGap > closeGap) throw new ArgumentOutOfRangeException(nameof(razorGap));
            if (minSpeed < 0f) throw new ArgumentOutOfRangeException(nameof(minSpeed));

            ThreatWindowSeconds = threatWindowSeconds;
            LateDodgeSeconds = lateDodgeSeconds;
            CloseGap = closeGap;
            RazorGap = razorGap;
            MinSpeed = minSpeed;
        }
    }

    /// <summary>
    /// Pure geometry rules deciding what counts as a near-miss (no MonoBehaviour, EditMode-testable).
    /// A near-miss requires a real threat (the player was on a collision course inside the reaction
    /// window), a LATE dodge (still on that course shortly before the pass) AND a tight lateral gap
    /// at the moment the obstacle passes the player.
    /// Obstacles never move sideways, so threat + clean pass implies the player actually steered away.
    /// </summary>
    public static class NearMissRules
    {
        /// <summary>
        /// Lateral distance between the two bodies' side edges. Negative = the bodies overlap on X.
        /// </summary>
        public static float LateralGap(float playerX, float playerHalfWidth, float obstacleX, float obstacleHalfWidth)
        {
            return Math.Abs(obstacleX - playerX) - (playerHalfWidth + obstacleHalfWidth);
        }

        /// <summary>
        /// True when the obstacle is ahead, inside the reaction window (speed * seconds)
        /// and the player's current line overlaps it.
        /// </summary>
        public static bool IsThreat(float distanceAhead, float forwardSpeed, float threatWindowSeconds, float lateralGap)
        {
            if (distanceAhead <= 0f || forwardSpeed <= 0f) return false;
            if (lateralGap >= 0f) return false;

            return distanceAhead <= forwardSpeed * threatWindowSeconds;
        }

        /// <summary>
        /// Evaluated once, when a threatening obstacle passes the player. Returns the earned tier or None.
        /// </summary>
        /// <param name="secondsSinceLastThreat">Time between the last frame the obstacle was a threat and the pass.
        /// Large values mean the player left the collision course early (a normal lane change, not a dodge).</param>
        public static NearMissTier EvaluatePass(
            in NearMissDetectionSettings settings,
            float secondsSinceLastThreat,
            float lateralGap,
            float forwardSpeed)
        {
            if (secondsSinceLastThreat < 0f || secondsSinceLastThreat > settings.LateDodgeSeconds) return NearMissTier.None;
            if (forwardSpeed < settings.MinSpeed) return NearMissTier.None;
            if (lateralGap < 0f) return NearMissTier.None;
            if (lateralGap <= settings.RazorGap) return NearMissTier.Razor;
            if (lateralGap <= settings.CloseGap) return NearMissTier.Close;

            return NearMissTier.None;
        }
    }
}
