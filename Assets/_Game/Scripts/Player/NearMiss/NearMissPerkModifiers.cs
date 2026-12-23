using System;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Pure, immutable effect of the run-scoped near-miss perks (Adrenaline Junkie, Razor's Edge,
    /// Daredevil, Clip Farming) on near-miss scoring. Values come from the perk assets' level values;
    /// <see cref="None"/> means "no perks owned" and leaves every setting unchanged.
    /// </summary>
    public readonly struct NearMissPerkModifiers
    {
        public static readonly NearMissPerkModifiers None = new NearMissPerkModifiers(0f, 0f, 0f, 0, 0f, 1f);

        /// <summary>Adrenaline Junkie: +% on every near-miss bonus and on the per-delivery cap fraction.</summary>
        public float BonusPercent { get; }

        /// <summary>Razor's Edge: added to the RAZOR tier multiplier (x2 + 1 = x3).</summary>
        public float RazorMultiplierBonus { get; }

        /// <summary>Daredevil: +% on the streak timeout.</summary>
        public float StreakTimeoutPercent { get; }

        /// <summary>Daredevil: collisions per delivery that do not break an active streak.</summary>
        public int StreakShields { get; }

        /// <summary>Clip Farming: XP granted per CLOSE near-miss.</summary>
        public float XpPerNearMiss { get; }

        /// <summary>Clip Farming: XP multiplier for a RAZOR near-miss.</summary>
        public float RazorXpMultiplier { get; }

        /// <summary>Razor's Edge: extra +% on the per-delivery near-miss cap (independent of Adrenaline Junkie).</summary>
        public float CapBonusPercent { get; }

        public NearMissPerkModifiers(
            float bonusPercent,
            float razorMultiplierBonus,
            float streakTimeoutPercent,
            int streakShields,
            float xpPerNearMiss,
            float razorXpMultiplier,
            float capBonusPercent = 0f)
        {
            BonusPercent = Math.Max(0f, bonusPercent);
            RazorMultiplierBonus = Math.Max(0f, razorMultiplierBonus);
            StreakTimeoutPercent = Math.Max(0f, streakTimeoutPercent);
            StreakShields = Math.Max(0, streakShields);
            XpPerNearMiss = Math.Max(0f, xpPerNearMiss);
            RazorXpMultiplier = Math.Max(1f, razorXpMultiplier);
            CapBonusPercent = Math.Max(0f, capBonusPercent);
        }

        public decimal BonusMultiplier => 1m + (decimal)BonusPercent / 100m;

        /// <summary>Returns new scoring settings with the perk effects applied (input is not changed).</summary>
        public NearMissScoringSettings Apply(NearMissScoringSettings settings)
        {
            return new NearMissScoringSettings(
                settings.BaseBonus * BonusMultiplier,
                settings.RazorMultiplier + (decimal)RazorMultiplierBonus,
                settings.StreakStepBonus,
                settings.MaxStreakSteps,
                settings.StreakTimeoutSeconds * (1f + StreakTimeoutPercent / 100f));
        }

        /// <summary>Cap fraction raised by Adrenaline Junkie and Razor's Edge so high multipliers are not wasted.</summary>
        public decimal ApplyToCapFraction(decimal capFraction)
        {
            return capFraction * (1m + ((decimal)BonusPercent + (decimal)CapBonusPercent) / 100m);
        }

        public float CalculateXp(NearMissTier tier)
        {
            if (tier == NearMissTier.None || XpPerNearMiss <= 0f) return 0f;
            return tier == NearMissTier.Razor ? XpPerNearMiss * RazorXpMultiplier : XpPerNearMiss;
        }
    }
}
