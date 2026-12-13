using System;

namespace DoomDriver.NearMiss
{
    public enum NearMissTier
    {
        None = 0,
        Close = 1,
        Razor = 2
    }

    /// <summary>
    /// Pure geometry rules deciding what counts as a near-miss (no MonoBehaviour, EditMode-testable).
    /// A near-miss requires BOTH a real threat (the player was on a collision course inside the
    /// reaction window) AND a tight lateral gap at the moment the obstacle passes the player.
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
        /// Evaluated once, when the obstacle passes the player. Returns the earned tier or None.
        /// </summary>
        public static NearMissTier EvaluatePass(
            bool wasThreat,
            float lateralGap,
            float forwardSpeed,
            float minSpeed,
            float closeGap,
            float razorGap)
        {
            if (!wasThreat) return NearMissTier.None;
            if (forwardSpeed < minSpeed) return NearMissTier.None;
            if (lateralGap < 0f) return NearMissTier.None;
            if (lateralGap <= razorGap) return NearMissTier.Razor;
            if (lateralGap <= closeGap) return NearMissTier.Close;

            return NearMissTier.None;
        }
    }
}
