using UnityEngine;
using DoomDriver.Economy;
using DoomDriver.Environment;
using DoomDriver.NearMiss;
using DoomDriver.Progression;

namespace DoomDriver.Economy
{
    /// <summary>
    /// Calculates the final DeliveryResult upon delivery completion and submits it to GameManager.
    /// Adheres to SoC: isolates financial payout, overtime bonus, damage, and missed-turn penalty calculations
    /// from DeliveryProgressTracker.
    /// </summary>
    public class DeliveryRewardCalculator : MonoBehaviour
    {
        [Header("Penalty Settings")]
        [Tooltip("Amount deducted per vehicle HP lost upon delivery.")]
        [SerializeField] private float damagePenaltyPerHp = 0.05f;

        [Header("Optional Scene Reference")]
        [SerializeField] private VehicleHealth vehicleHealth;
        [SerializeField] private NearMissTracker nearMissTracker;

        private void Awake()
        {
            if (vehicleHealth == null)
            {
                vehicleHealth = FindFirstObjectByType<VehicleHealth>();
            }

            if (nearMissTracker == null)
            {
                nearMissTracker = FindFirstObjectByType<NearMissTracker>();
            }

            if (nearMissTracker == null)
            {
                Debug.LogWarning("[DeliveryRewardCalculator] No NearMissTracker in scene: near-miss bonus will always be 0. Run DoomDriver > Gameplay > Near-Miss > 1. Wire Near-Miss System.", this);
            }
        }

        private void OnEnable()
        {
            if (DeliveryProgressTracker.Instance != null)
            {
                DeliveryProgressTracker.Instance.OnTargetDistanceReached -= HandleTargetDistanceReached;
                DeliveryProgressTracker.Instance.OnTargetDistanceReached += HandleTargetDistanceReached;
            }
        }

        private void Start()
        {
            if (DeliveryProgressTracker.Instance != null)
            {
                DeliveryProgressTracker.Instance.OnTargetDistanceReached -= HandleTargetDistanceReached;
                DeliveryProgressTracker.Instance.OnTargetDistanceReached += HandleTargetDistanceReached;
            }
        }

        private void OnDisable()
        {
            if (DeliveryProgressTracker.Instance != null)
            {
                DeliveryProgressTracker.Instance.OnTargetDistanceReached -= HandleTargetDistanceReached;
            }
        }

        private void HandleTargetDistanceReached(DeliveryOrder order, bool isOvertime, float overtimePenalty, float elapsedSeconds)
        {
            if (vehicleHealth == null)
            {
                vehicleHealth = FindFirstObjectByType<VehicleHealth>();
            }

            int lostHp = vehicleHealth != null
                ? Mathf.Clamp(vehicleHealth.MaxHealth - vehicleHealth.CurrentHealth, 0, vehicleHealth.MaxHealth)
                : 0;
            int unabsorbedCollisions = vehicleHealth != null ? vehicleHealth.UnabsorbedCollisionsThisDelivery : 0;

            decimal missedPenalty = RouteController.Instance != null ? RouteController.Instance.TotalMissedTurnPenalty : 0m;
            bool isQuotaMet = ShiftManager.Instance != null && ShiftManager.Instance.IsQuotaMet;
            int overtimeBonusPercent = ShiftManager.Instance != null ? ShiftManager.Instance.OvertimeBonusPercent : 0;

            DeliveryRewardModifiers perkModifiers = BuildPerkModifiers(unabsorbedCollisions);
            decimal nearMissBonus = nearMissTracker != null ? nearMissTracker.TotalBonus : 0m;
            int nearMissCount = nearMissTracker != null ? nearMissTracker.NearMissCount : 0;

            DeliveryResult result = Calculate(
                order,
                isOvertime,
                overtimePenalty,
                elapsedSeconds,
                lostHp,
                damagePenaltyPerHp,
                missedPenalty,
                isQuotaMet,
                overtimeBonusPercent,
                perkModifiers,
                nearMissBonus,
                nearMissCount
            );

            Debug.Log($"<color=green>[DeliveryRewardCalculator]</color> Delivery Succeeded! Base: {result.BaseFee:F2}€, Tip: {result.TimeTip:F2}€, Damage: -{result.DamagePenalty:F2}€, Missed: -{result.MissedTurnPenalty:F2}€, NearMiss: +{result.NearMissBonus:F2}€ ({result.NearMissCount}x), Net: {result.NetEarnings:F2}€");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetDeliveryReward(result);
                GameManager.Instance.CompleteDelivery();
            }
        }

        private static DeliveryRewardModifiers BuildPerkModifiers(int unabsorbedCollisions)
        {
            RunProgressionManager progression = RunProgressionManager.Instance;
            if (progression == null)
            {
                return DeliveryRewardModifiers.None;
            }

            bool isRaining = WeatherManager.Instance != null && WeatherManager.Instance.CurrentState.NormalizedRainIntensity > 0.01f;
            float rainXTip = progression.GetPerkValue(RoguelikePerkType.RainXWindshield);
            float hotBagTip = progression.GetPerkValue(RoguelikePerkType.ThermalHotBag);
            float hotBagFine = progression.GetPerkSecondaryValue(RoguelikePerkType.ThermalHotBag);
            bool hasVip = progression.HasPerk(RoguelikePerkType.VipExpress);
            float vipThreshold = hasVip ? progression.GetPerkValue(RoguelikePerkType.VipExpress) : 0f;

            return new DeliveryRewardModifiers(
                rainXTipBonusPercent: rainXTip,
                isRaining: isRaining,
                thermalHotBagTipBonusPercent: hotBagTip,
                thermalHotBagFinePerCollision: hotBagFine,
                unabsorbedCollisionCount: unabsorbedCollisions,
                vipExpressThresholdPercent: vipThreshold,
                vipExpressTipMultiplier: hasVip ? 2f : 1f
            );
        }

        /// <summary>
        /// Pure calculation method for delivery rewards and deductions (unit-testable).
        /// </summary>
        public static DeliveryResult Calculate(
            DeliveryOrder order,
            bool isOvertime,
            float overtimePenalty,
            float elapsedSeconds,
            int lostHp,
            float damagePenaltyPerHp,
            decimal missedTurnPenalty,
            bool isQuotaMet,
            int overtimeBonusPercent)
        {
            return Calculate(
                order,
                isOvertime,
                overtimePenalty,
                elapsedSeconds,
                lostHp,
                damagePenaltyPerHp,
                missedTurnPenalty,
                isQuotaMet,
                overtimeBonusPercent,
                DeliveryRewardModifiers.None);
        }

        /// <summary>
        /// Pure calculation method for delivery rewards and deductions with roguelike perk modifiers (unit-testable).
        /// </summary>
        public static DeliveryResult Calculate(
            DeliveryOrder order,
            bool isOvertime,
            float overtimePenalty,
            float elapsedSeconds,
            int lostHp,
            float damagePenaltyPerHp,
            decimal missedTurnPenalty,
            bool isQuotaMet,
            int overtimeBonusPercent,
            DeliveryRewardModifiers perkModifiers,
            decimal nearMissBonus = 0m,
            int nearMissCount = 0)
        {
            decimal basePayout = order != null ? (decimal)order.BasePayout : 15m;
            decimal maxTip = order != null ? (decimal)order.MaxTip : 5m;
            float timeLimit = order != null ? order.TimeLimit : 45f;
            decimal timeTip = 0m;
            decimal penaltyDecimal = 0m;

            if (!isOvertime)
            {
                timeTip = maxTip;

                if (isQuotaMet && overtimeBonusPercent > 0)
                {
                    decimal bonusMultiplier = 1m + (overtimeBonusPercent / 100m);
                    timeTip = System.Math.Round(timeTip * bonusMultiplier, 2, System.MidpointRounding.AwayFromZero);
                }

                if (perkModifiers.IsRaining && perkModifiers.RainXTipBonusPercent > 0f)
                {
                    decimal rainMultiplier = 1m + ((decimal)perkModifiers.RainXTipBonusPercent / 100m);
                    timeTip = System.Math.Round(timeTip * rainMultiplier, 2, System.MidpointRounding.AwayFromZero);
                }

                if (perkModifiers.ThermalHotBagTipBonusPercent > 0f)
                {
                    decimal hotBagMultiplier = 1m + ((decimal)perkModifiers.ThermalHotBagTipBonusPercent / 100m);
                    timeTip = System.Math.Round(timeTip * hotBagMultiplier, 2, System.MidpointRounding.AwayFromZero);
                }

                if (RunPerkRules.IsVipExpressEligible(isOvertime, elapsedSeconds, timeLimit, perkModifiers.VipExpressThresholdPercent))
                {
                    timeTip = System.Math.Round(timeTip * (decimal)perkModifiers.VipExpressTipMultiplier, 2, System.MidpointRounding.AwayFromZero);
                }
            }
            else
            {
                penaltyDecimal = (decimal)overtimePenalty;
            }

            decimal adjustedBaseFee = System.Math.Max(0m, basePayout - penaltyDecimal);
            decimal baseDamagePenalty = (decimal)(lostHp * damagePenaltyPerHp);
            decimal hotBagCollisionFine = RunPerkRules.GetThermalHotBagExtraFine(
                perkModifiers.UnabsorbedCollisionCount,
                perkModifiers.ThermalHotBagFinePerCollision);
            decimal totalDamagePenalty = baseDamagePenalty + hotBagCollisionFine;

            return new DeliveryResult(
                baseFee: adjustedBaseFee,
                timeTip: timeTip,
                damagePenalty: totalDamagePenalty,
                missedTurnPenalty: missedTurnPenalty,
                isPlaceholder: false,
                elapsedSeconds: elapsedSeconds,
                damageHp: lostHp,
                nearMissBonus: nearMissBonus,
                nearMissCount: nearMissCount
            );
        }
    }
}

