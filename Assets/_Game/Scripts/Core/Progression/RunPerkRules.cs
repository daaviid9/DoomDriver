using System;

namespace DoomDriver.Progression
{
    /// <summary>
    /// Immutable modifier snapshot supplied to DeliveryRewardCalculator for unit-testable perk math.
    /// </summary>
    public readonly struct DeliveryRewardModifiers
    {
        public float RainXTipBonusPercent { get; }
        public bool IsRaining { get; }
        public float ThermalHotBagTipBonusPercent { get; }
        public float ThermalHotBagFinePerCollision { get; }
        public float ThermalHotBagFinePercentPerCollision { get; }
        public int UnabsorbedCollisionCount { get; }
        public float VipExpressThresholdPercent { get; }
        public float VipExpressTipMultiplier { get; }
        public float ReinforcedFrameDamageDiscountPercent { get; }

        public DeliveryRewardModifiers(
            float rainXTipBonusPercent = 0f,
            bool isRaining = false,
            float thermalHotBagTipBonusPercent = 0f,
            float thermalHotBagFinePerCollision = 0f,
            int unabsorbedCollisionCount = 0,
            float vipExpressThresholdPercent = 0f,
            float vipExpressTipMultiplier = 1f,
            float thermalHotBagFinePercentPerCollision = 0f,
            float reinforcedFrameDamageDiscountPercent = 0f)
        {
            RainXTipBonusPercent = Math.Max(0f, rainXTipBonusPercent);
            IsRaining = isRaining;
            ThermalHotBagTipBonusPercent = Math.Max(0f, thermalHotBagTipBonusPercent);
            ThermalHotBagFinePerCollision = Math.Max(0f, thermalHotBagFinePerCollision);
            ThermalHotBagFinePercentPerCollision = Math.Max(0f, thermalHotBagFinePercentPerCollision);
            UnabsorbedCollisionCount = Math.Max(0, unabsorbedCollisionCount);
            VipExpressThresholdPercent = Math.Max(0f, vipExpressThresholdPercent);
            VipExpressTipMultiplier = Math.Max(1f, vipExpressTipMultiplier);
            ReinforcedFrameDamageDiscountPercent = Math.Clamp(reinforcedFrameDamageDiscountPercent, 0f, 90f);
        }

        public static DeliveryRewardModifiers None => new DeliveryRewardModifiers(
            vipExpressTipMultiplier: 1f);
    }

    /// <summary>
    /// Pure C# rules and math helpers for all roguelike Algorithm Perks.
    /// Kept free of UnityEngine scene/MonoBehaviour dependencies for direct EditMode testing.
    /// </summary>
    public static class RunPerkRules
    {
        public static readonly float[] AlgorithmOverdriveStreakMultipliers = { 1.0f, 1.5f, 2.0f, 3.0f };

        /// <summary>
        /// Computes multiplicative driving speed & acceleration scale from Heavy Foot (%) and Post-Reel Adrenaline (%).
        /// </summary>
        public static float GetSpeedMultiplier(float heavyFootBonusPercent, float adrenalineBonusPercent)
        {
            float heavyFactor = 1f + Math.Max(0f, heavyFootBonusPercent) / 100f;
            float adrenalineFactor = 1f + Math.Max(0f, adrenalineBonusPercent) / 100f;
            return heavyFactor * adrenalineFactor;
        }

        /// <summary>
        /// Computes reel duration scale from Fast-Forward Algorithm reduction percentage (e.g. 20 -> 0.80f).
        /// </summary>
        public static float GetEffectiveReelDurationScale(float reductionPercent)
        {
            float clampedReduction = Math.Clamp(reductionPercent, 0f, 75f);
            return Math.Clamp(1f - (clampedReduction / 100f), 0.25f, 1f);
        }

        /// <summary>
        /// Returns effective per-missed-turn fine (0 when No-Penalty Reroute is active).
        /// </summary>
        public static float GetEffectiveMissedTurnPenalty(float basePenaltyPerTurn, bool hasNoPenaltyReroute)
        {
            return hasNoPenaltyReroute ? 0f : Math.Max(0f, basePenaltyPerTurn);
        }

        /// <summary>
        /// Computes discounted daily bills after Tax Write-Off percentage reduction.
        /// </summary>
        public static float GetDiscountedDailyBills(float rawBills, float discountPercent)
        {
            float safeBills = Math.Max(0f, rawBills);
            if (safeBills <= 0f) return 0f;

            float clampedDiscount = Math.Clamp(discountPercent, 0f, 95f);
            float discounted = safeBills * (1f - clampedDiscount / 100f);
            return (float)Math.Round(Math.Max(0f, discounted), 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Computes spilled-food damage fine added by Thermal Hot-Bag per unabsorbed collision (flat EUR legacy helper).
        /// </summary>
        public static decimal GetThermalHotBagExtraFine(int collisionCount, float finePerCollision)
        {
            if (collisionCount <= 0 || finePerCollision <= 0f) return 0m;
            decimal total = (decimal)collisionCount * (decimal)finePerCollision;
            return Math.Round(total, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Computes spilled-food damage fine as a % of base tip per unabsorbed collision (fair on Easy/Medium/Hard).
        /// </summary>
        public static decimal GetThermalHotBagPercentFine(int collisionCount, float percentOfTipPerCollision, decimal baseTip)
        {
            if (collisionCount <= 0 || percentOfTipPerCollision <= 0f || baseTip <= 0m) return 0m;
            decimal perHit = baseTip * ((decimal)percentOfTipPerCollision / 100m);
            return Math.Round(perHit * collisionCount, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// True when a delivery finishes on time with strictly more than the configured % of time limit remaining.
        /// </summary>
        public static bool IsVipExpressEligible(bool isOvertime, float elapsedSeconds, float timeLimitSeconds, float thresholdPercent)
        {
            if (isOvertime || timeLimitSeconds <= 0.001f || thresholdPercent <= 0f)
                return false;

            float remainingSeconds = Math.Max(0f, timeLimitSeconds - elapsedSeconds);
            float remainingRatioPercent = (remainingSeconds / timeLimitSeconds) * 100f;
            return remainingRatioPercent > thresholdPercent;
        }
    }
}

