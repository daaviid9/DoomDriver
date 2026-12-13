using System;
using DoomDriver.Economy;
using UnityEngine;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Lives on the player vehicle. Turns NearMissDetector hits into per-delivery rewards via the pure
    /// NearMissScoreKeeper (streaks, timeout, payout cap) and breaks the streak on any collision.
    /// The bonus is only paid out through DeliveryRewardCalculator on a successful delivery.
    /// Scoring only: no detection geometry, UI or VFX.
    /// </summary>
    public class NearMissTracker : MonoBehaviour
    {
        [SerializeField] private NearMissConfig config;

        [Tooltip("Defaults to the NearMissDetector on this GameObject.")]
        [SerializeField] private NearMissDetector detector;

        [Tooltip("Defaults to the VehicleCollisionHandler on this GameObject.")]
        [SerializeField] private VehicleCollisionHandler collisionHandler;

        private NearMissScoreKeeper scoreKeeper;

        public int NearMissCount => scoreKeeper != null ? scoreKeeper.Count : 0;
        public int CurrentStreak => scoreKeeper != null ? scoreKeeper.Streak : 0;
        public decimal TotalBonus => scoreKeeper != null ? scoreKeeper.TotalBonus : 0m;

        /// <summary>Fired for every registered near-miss (also when the payout cap reduced the bonus to 0).</summary>
        public event Action<NearMissAward, ObstacleType> OnNearMiss;

        /// <summary>Fired when a collision ended an active streak.</summary>
        public event Action OnStreakBroken;

        private void Awake()
        {
            if (detector == null) detector = GetComponent<NearMissDetector>();
            if (collisionHandler == null) collisionHandler = GetComponent<VehicleCollisionHandler>();

            if (config == null)
            {
                Debug.LogError("[NearMissTracker] Missing NearMissConfig. Near-miss rewards disabled.", this);
                enabled = false;
                return;
            }

            scoreKeeper = new NearMissScoreKeeper(config.ToScoringSettings());
            scoreKeeper.Reset(CalculateCurrentCap());
        }

        private void OnEnable()
        {
            if (detector != null) detector.OnNearMissDetected += HandleNearMissDetected;
            if (collisionHandler != null) collisionHandler.OnObstacleHit += HandleObstacleHit;
        }

        private void OnDisable()
        {
            if (detector != null) detector.OnNearMissDetected -= HandleNearMissDetected;
            if (collisionHandler != null) collisionHandler.OnObstacleHit -= HandleObstacleHit;
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryStarted += HandleDeliveryStarted;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
            }
        }

        private void HandleDeliveryStarted()
        {
            scoreKeeper?.Reset(CalculateCurrentCap());
        }

        private decimal CalculateCurrentCap()
        {
            DeliveryOrder order = OrderManager.Instance != null ? OrderManager.Instance.SelectedOrder : null;
            float basePayout = order != null ? order.BasePayout : config.FallbackBasePayout;

            return NearMissScoreKeeper.CalculateCap((decimal)basePayout, (decimal)config.BonusCapFraction);
        }

        private void HandleNearMissDetected(NearMissTier tier, ObstacleType type)
        {
            if (scoreKeeper == null) return;

            NearMissAward award = scoreKeeper.Register(tier, Time.time);
            OnNearMiss?.Invoke(award, type);
        }

        private void HandleObstacleHit(ObstacleType type, int damage)
        {
            if (scoreKeeper != null && scoreKeeper.BreakStreak())
            {
                OnStreakBroken?.Invoke();
            }
        }
    }
}
