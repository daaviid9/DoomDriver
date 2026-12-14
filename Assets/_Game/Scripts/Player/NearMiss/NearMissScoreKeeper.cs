using System;

namespace DoomDriver.NearMiss
{
    /// <summary>Immutable scoring tunables (built from NearMissConfig).</summary>
    public readonly struct NearMissScoringSettings
    {
        public decimal BaseBonus { get; }
        public decimal RazorMultiplier { get; }
        public decimal StreakStepBonus { get; }
        public int MaxStreakSteps { get; }
        public float StreakTimeoutSeconds { get; }

        public NearMissScoringSettings(
            decimal baseBonus,
            decimal razorMultiplier,
            decimal streakStepBonus,
            int maxStreakSteps,
            float streakTimeoutSeconds)
        {
            if (baseBonus < 0m) throw new ArgumentOutOfRangeException(nameof(baseBonus));
            if (razorMultiplier < 1m) throw new ArgumentOutOfRangeException(nameof(razorMultiplier));
            if (streakStepBonus < 0m) throw new ArgumentOutOfRangeException(nameof(streakStepBonus));
            if (maxStreakSteps < 0) throw new ArgumentOutOfRangeException(nameof(maxStreakSteps));
            if (streakTimeoutSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(streakTimeoutSeconds));

            BaseBonus = baseBonus;
            RazorMultiplier = razorMultiplier;
            StreakStepBonus = streakStepBonus;
            MaxStreakSteps = maxStreakSteps;
            StreakTimeoutSeconds = streakTimeoutSeconds;
        }
    }

    /// <summary>Result of one registered near-miss.</summary>
    public readonly struct NearMissAward
    {
        public NearMissTier Tier { get; }
        public decimal Bonus { get; }
        public int Streak { get; }
        /// <summary>True when the per-delivery cap cut this award (fully or partially).</summary>
        public bool IsCapped { get; }

        public NearMissAward(NearMissTier tier, decimal bonus, int streak, bool isCapped)
        {
            Tier = tier;
            Bonus = bonus;
            Streak = streak;
            IsCapped = isCapped;
        }
    }

    /// <summary>
    /// Pure per-delivery near-miss scoring: streak escalation, streak timeout and a bonus cap,
    /// so near-misses reward skill without breaking the economy balance.
    /// </summary>
    public sealed class NearMissScoreKeeper
    {
        private NearMissScoringSettings settings;
        private float lastNearMissTime = float.NegativeInfinity;
        private int streakShields;
        private int streakShieldsUsed;

        public int Count { get; private set; }
        public int Streak { get; private set; }
        public decimal TotalBonus { get; private set; }
        public decimal BonusCap { get; private set; }
        public int StreakShieldsRemaining => Math.Max(0, streakShields - streakShieldsUsed);

        public NearMissScoreKeeper(NearMissScoringSettings settings)
        {
            this.settings = settings;
        }

        public static decimal CalculateCap(decimal basePayout, decimal capFraction)
        {
            if (basePayout <= 0m || capFraction <= 0m) return 0m;
            return Math.Round(basePayout * capFraction, 2, MidpointRounding.AwayFromZero);
        }

        public void Reset(decimal bonusCap)
        {
            Count = 0;
            Streak = 0;
            TotalBonus = 0m;
            BonusCap = Math.Max(0m, bonusCap);
            lastNearMissTime = float.NegativeInfinity;
            streakShieldsUsed = 0;
        }

        /// <summary>Swaps the tunables (e.g. a perk drafted mid-delivery) and keeps count, streak and earned bonus.</summary>
        public void ApplySettings(NearMissScoringSettings newSettings)
        {
            settings = newSettings;
        }

        /// <summary>Changes the cap and keeps the earned bonus (a lower cap never takes money back).</summary>
        public void SetBonusCap(decimal bonusCap)
        {
            BonusCap = Math.Max(0m, bonusCap);
        }

        /// <summary>Collisions per delivery that do not break an active streak. Shields used so far are kept.</summary>
        public void SetStreakShields(int shieldsPerDelivery)
        {
            streakShields = Math.Max(0, shieldsPerDelivery);
        }

        /// <summary>
        /// Uses a streak shield if a streak is active and a shield is left. Returns true when the streak was saved;
        /// a collision without an active streak never spends a shield.
        /// </summary>
        public bool TryConsumeStreakShield()
        {
            if (Streak == 0 || StreakShieldsRemaining == 0) return false;
            streakShieldsUsed++;
            return true;
        }

        public NearMissAward Register(NearMissTier tier, float time)
        {
            if (tier == NearMissTier.None) throw new ArgumentException("Cannot register a non near-miss.", nameof(tier));

            if (time - lastNearMissTime > settings.StreakTimeoutSeconds) Streak = 0;

            Streak++;
            Count++;
            lastNearMissTime = time;

            decimal tierMultiplier = tier == NearMissTier.Razor ? settings.RazorMultiplier : 1m;
            int streakSteps = Math.Min(Streak - 1, settings.MaxStreakSteps);
            decimal streakMultiplier = 1m + settings.StreakStepBonus * streakSteps;
            decimal rawBonus = Math.Round(settings.BaseBonus * tierMultiplier * streakMultiplier, 2, MidpointRounding.AwayFromZero);

            decimal remaining = Math.Max(0m, BonusCap - TotalBonus);
            decimal bonus = Math.Min(rawBonus, remaining);
            TotalBonus += bonus;

            return new NearMissAward(tier, bonus, Streak, bonus < rawBonus);
        }

        /// <summary>Breaks the streak (e.g. on a collision). Returns true if a streak was active.</summary>
        public bool BreakStreak()
        {
            if (Streak == 0) return false;
            Streak = 0;
            return true;
        }
    }
}
