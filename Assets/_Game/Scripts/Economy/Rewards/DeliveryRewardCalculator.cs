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
        [SerializeField] private float damagePenaltyPerHp = 0.10f;

        public const float OvertimeTipGraceSeconds = 2.5f;
        public const float OvertimeTipDecaySeconds = 10.0f;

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
            int maxPenalizedHp = vehicleHealth != null ? vehicleHealth.BaseMaxHealth : 100;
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
                nearMissCount,
                maxPenalizedHp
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
            float hotBagFinePercent = progression.GetPerkSecondaryValue(RoguelikePerkType.ThermalHotBag);
            bool hasVip = progression.HasPerk(RoguelikePerkType.VipExpress);
            float vipThreshold = hasVip ? progression.GetPerkValue(RoguelikePerkType.VipExpress) : 0f;
            float frameDiscount = progression.GetPerkLevel(RoguelikePerkType.ReinforcedFrame) * 10f;

            return new DeliveryRewardModifiers(
                rainXTipBonusPercent: rainXTip,
                isRaining: isRaining,
                thermalHotBagTipBonusPercent: hotBagTip,
                thermalHotBagFinePerCollision: 0f,
                unabsorbedCollisionCount: unabsorbedCollisions,
                vipExpressThresholdPercent: vipThreshold,
                vipExpressTipMultiplier: hasVip ? 2f : 1f,
                thermalHotBagFinePercentPerCollision: hotBagFinePercent,
                reinforcedFrameDamageDiscountPercent: frameDiscount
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
            int nearMissCount = 0,
            int maxPenalizedHp = 100)
        {
            decimal basePayout = order != null ? (decimal)order.BasePayout : 15m;
            decimal maxTip = order != null ? (decimal)order.MaxTip : 5m;
            float timeLimit = order != null ? order.TimeLimit : 45f;
            decimal timeTip = 0m;
            decimal penaltyDecimal = 0m;

            if (!isOvertime)
            {
                // Additive tip bonus stacking prevents runaway 4.3x multiplicative payouts.
                decimal bonusPercent = 0m;

                if (isQuotaMet && overtimeBonusPercent > 0)
                {
                    bonusPercent += overtimeBonusPercent;
                }

                if (perkModifiers.IsRaining && perkModifiers.RainXTipBonusPercent > 0f)
                {
                    bonusPercent += (decimal)perkModifiers.RainXTipBonusPercent;
                }

                if (perkModifiers.ThermalHotBagTipBonusPercent > 0f)
                {
                    bonusPercent += (decimal)perkModifiers.ThermalHotBagTipBonusPercent;
                }

                if (RunPerkRules.IsVipExpressEligible(isOvertime, elapsedSeconds, timeLimit, perkModifiers.VipExpressThresholdPercent))
                {
                    bonusPercent += (decimal)((perkModifiers.VipExpressTipMultiplier - 1f) * 100f);
                }

                timeTip = System.Math.Round(maxTip * (1m + bonusPercent / 100m), 2, System.MidpointRounding.AwayFromZero);
            }
            else
            {
                penaltyDecimal = (decimal)overtimePenalty;
                // Smooth overtime tip decay: short grace window on base tip, then linear drop to 0 (no bonus multipliers).
                if (elapsedSeconds > timeLimit)
                {
                    float overtimeSeconds = elapsedSeconds - timeLimit;
                    if (overtimeSeconds <= OvertimeTipGraceSeconds)
                    {
                        timeTip = maxTip;
                    }
                    else if (overtimeSeconds < OvertimeTipGraceSeconds + OvertimeTipDecaySeconds)
                    {
                        float t = (overtimeSeconds - OvertimeTipGraceSeconds) / OvertimeTipDecaySeconds;
                        timeTip = System.Math.Round(maxTip * (decimal)(1f - t), 2, System.MidpointRounding.AwayFromZero);
                    }
                }
            }

            decimal adjustedBaseFee = System.Math.Max(0m, basePayout - penaltyDecimal);
            // Cap penalized HP to base vehicle Max HP so defensive Max HP perks (Reinforced Frame) never raise damage fines.
            int penalizedHp = maxPenalizedHp > 0 ? System.Math.Min(System.Math.Max(0, lostHp), maxPenalizedHp) : System.Math.Max(0, lostHp);
            decimal baseDamagePenalty = (decimal)(penalizedHp * damagePenaltyPerHp);
            if (perkModifiers.ReinforcedFrameDamageDiscountPercent > 0f)
            {
                decimal discountFactor = 1m - ((decimal)perkModifiers.ReinforcedFrameDamageDiscountPercent / 100m);
                baseDamagePenalty = System.Math.Round(baseDamagePenalty * discountFactor, 2, System.MidpointRounding.AwayFromZero);
            }

            decimal hotBagCollisionFine = perkModifiers.ThermalHotBagFinePercentPerCollision > 0f
                ? RunPerkRules.GetThermalHotBagPercentFine(
                    perkModifiers.UnabsorbedCollisionCount,
                    perkModifiers.ThermalHotBagFinePercentPerCollision,
                    maxTip)
                : RunPerkRules.GetThermalHotBagExtraFine(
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

