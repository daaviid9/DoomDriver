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
    /// Everything is measured at BUMPER CONTACT: the moment the front of the player's car reaches the
    /// rear of the obstacle along Z. This is the same moment for a short car and a long bus, so
    /// vehicle length does not change the result.
    /// A near-miss requires a real threat (the player was on a collision course inside the reaction
    /// window), a LATE dodge (still on that course shortly before contact) AND a tight lateral gap
    /// at contact. Obstacles never move sideways, so threat + clean contact gap means the player steered away.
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
        /// Distance along Z from the player's front bumper to the obstacle's rear. Positive = still ahead.
        /// </summary>
        public static float BumperGap(float playerFrontZ, float obstacleRearZ)
        {
            return obstacleRearZ - playerFrontZ;
        }

        /// <summary>
        /// True when the obstacle's rear is ahead of the player's front within the reaction window
        /// (time to bumper contact) and the player's current line overlaps it.
        /// </summary>
        public static bool IsThreat(float bumperGap, float forwardSpeed, float threatWindowSeconds, float lateralGap)
        {
            if (bumperGap <= 0f || forwardSpeed <= 0f) return false;
            if (lateralGap >= 0f) return false;

            return bumperGap <= forwardSpeed * threatWindowSeconds;
        }

        /// <summary>
        /// Where between the previous frame (0) and the current frame (1) the bumper gap reached zero,
        /// so the contact gap/time can be interpolated instead of depending on frame rate.
        /// </summary>
        public static float ContactFraction(float previousBumperGap, float bumperGap)
        {
            if (previousBumperGap <= 0f) return 0f;
            if (bumperGap >= 0f) return 1f;

            return previousBumperGap / (previousBumperGap - bumperGap);
        }

        public static float Interpolate(float previous, float current, float fraction)
        {
            return previous + (current - previous) * fraction;
        }

        /// <summary>
        /// Evaluated once, at bumper contact with a threatening obstacle. Returns the earned tier or None.
        /// </summary>
        /// <param name="secondsSinceLastThreat">Time between the last moment the obstacle was a threat and bumper contact.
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
