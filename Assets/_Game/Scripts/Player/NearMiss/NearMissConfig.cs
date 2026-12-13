using UnityEngine;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Designer-tunable near-miss detection and reward settings.
    /// Asset lives in Assets/_Game/Data/Gameplay/NearMissConfig.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "NearMissConfig", menuName = "DoomDriver/Gameplay/Near-Miss Config")]
    public class NearMissConfig : ScriptableObject
    {
        [Header("Detection")]
        [Tooltip("Reaction window in seconds. An obstacle becomes a threat when it is closer than (speed * window) and overlaps the player's line.")]
        [SerializeField, Min(0.1f)] private float threatWindowSeconds = 1.2f;

        [Tooltip("The player must still have been on the collision course at most this many seconds before passing the obstacle. Filters out ordinary early lane changes.")]
        [SerializeField, Min(0.05f)] private float lateDodgeSeconds = 0.6f;

        [Tooltip("Max side-to-side gap in meters (between body edges) that still counts as a CLOSE near-miss.")]
        [SerializeField, Min(0.01f)] private float closeGap = 0.45f;

        [Tooltip("Max side-to-side gap in meters that counts as a RAZOR near-miss. Must be <= Close Gap.")]
        [SerializeField, Min(0f)] private float razorGap = 0.2f;

        [Tooltip("Minimum forward speed (m/s) for a pass to count. Default cruise speed is 12 m/s.")]
        [SerializeField, Min(0f)] private float minSpeed = 10f;

        [Header("Reward")]
        [Tooltip("Euro bonus for a CLOSE near-miss with no streak.")]
        [SerializeField, Min(0f)] private float baseBonus = 0.5f;

        [Tooltip("Multiplier applied to the base bonus for a RAZOR near-miss.")]
        [SerializeField, Min(1f)] private float razorMultiplier = 2f;

        [Tooltip("Extra multiplier per consecutive near-miss (0.25 = +25% per streak step).")]
        [SerializeField, Min(0f)] private float streakStepBonus = 0.25f;

        [Tooltip("How many streak steps can stack (4 steps * 0.25 = max x2).")]
        [SerializeField, Min(0)] private int maxStreakSteps = 4;

        [Tooltip("Seconds without a near-miss before the streak resets.")]
        [SerializeField, Min(0.1f)] private float streakTimeoutSeconds = 6f;

        [Header("Balance Guard")]
        [Tooltip("Max near-miss bonus per delivery as a fraction of the order's base payout (0.2 = 20%).")]
        [SerializeField, Range(0f, 1f)] private float bonusCapFraction = 0.2f;

        [Tooltip("Base payout used for the cap when no order is selected (debug / test scenes).")]
        [SerializeField, Min(0f)] private float fallbackBasePayout = 15f;

        public float BonusCapFraction => bonusCapFraction;
        public float FallbackBasePayout => fallbackBasePayout;

        public NearMissDetectionSettings ToDetectionSettings()
        {
            return new NearMissDetectionSettings(
                threatWindowSeconds,
                lateDodgeSeconds,
                closeGap,
                Mathf.Min(razorGap, closeGap),
                minSpeed);
        }

        public NearMissScoringSettings ToScoringSettings()
        {
            return new NearMissScoringSettings(
                (decimal)baseBonus,
                (decimal)razorMultiplier,
                (decimal)streakStepBonus,
                maxStreakSteps,
                streakTimeoutSeconds);
        }
    }
}
