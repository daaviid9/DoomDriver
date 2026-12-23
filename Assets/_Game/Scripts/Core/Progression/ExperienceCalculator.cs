using System;

namespace DoomDriver.Progression
{
    /// <summary>
    /// Configurable parameters for the run-scoped XP curve.
    /// Formula for XP required to advance from level L (1-based) to L+1:
    /// (baseXpToLevelUp + xpIncrementPerLevel * (L - 1)) * (xpGrowthMultiplier ^ (L - 1)).
    /// </summary>
    [Serializable]
    public struct ExperienceCurveConfig
    {
        public float baseXpToLevelUp;
        public float xpIncrementPerLevel;
        public float xpGrowthMultiplier;

        public static ExperienceCurveConfig Default => new ExperienceCurveConfig
        {
            baseXpToLevelUp = 60f,
            xpIncrementPerLevel = 30f,
            xpGrowthMultiplier = 1.10f
        };

        public ExperienceCurveConfig(float baseXpToLevelUp, float xpIncrementPerLevel = 25f, float xpGrowthMultiplier = 1.0f)
        {
            this.baseXpToLevelUp = MathF.Max(1f, baseXpToLevelUp);
            this.xpIncrementPerLevel = MathF.Max(0f, xpIncrementPerLevel);
            this.xpGrowthMultiplier = MathF.Max(1f, xpGrowthMultiplier);
        }

        public ExperienceCurveConfig Sanitized()
        {
            return new ExperienceCurveConfig(baseXpToLevelUp, xpIncrementPerLevel, xpGrowthMultiplier);
        }
    }

    public readonly struct XpGrantResult
    {
        public int PreviousLevel { get; }
        public int NewLevel { get; }
        public float NewCurrentXp { get; }
        public float XpToNextLevel { get; }
        public int LevelsGained { get; }
        public float XpAdded { get; }

        public XpGrantResult(
            int previousLevel,
            int newLevel,
            float newCurrentXp,
            float xpToNextLevel,
            int levelsGained,
            float xpAdded)
        {
            PreviousLevel = previousLevel;
            NewLevel = newLevel;
            NewCurrentXp = newCurrentXp;
            XpToNextLevel = xpToNextLevel;
            LevelsGained = levelsGained;
            XpAdded = xpAdded;
        }
    }

    /// <summary>
    /// Pure C# XP curve and level-up math calculator.
    /// Handles streak scaling and multi-level XP overflow cleanly.
    /// </summary>
    public sealed class ExperienceCalculator
    {
        private ExperienceCurveConfig config;

        public ExperienceCurveConfig Config => config;

        public ExperienceCalculator(ExperienceCurveConfig? config = null)
        {
            SetConfig(config ?? ExperienceCurveConfig.Default);
        }

        public void SetConfig(ExperienceCurveConfig newConfig)
        {
            config = newConfig.Sanitized();
        }

        /// <summary>
        /// Computes XP awarded for completing one reel with the active Doomscroll Streak multiplier.
        /// </summary>
        public static float CalculateReelXp(float baseReelXp, float streakMultiplier)
        {
            if (float.IsNaN(baseReelXp) || float.IsInfinity(baseReelXp) || baseReelXp <= 0f)
                return 0f;

            float safeMultiplier = float.IsNaN(streakMultiplier) || float.IsInfinity(streakMultiplier)
                ? 1.0f
                : MathF.Max(0.1f, streakMultiplier);

            return baseReelXp * safeMultiplier;
        }

        /// <summary>
        /// Returns total XP required to advance from <paramref name="currentLevel"/> to <paramref name="currentLevel"/> + 1.
        /// </summary>
        public float GetXpRequiredForNextLevel(int currentLevel)
        {
            int levelIndex = Math.Max(1, currentLevel) - 1;
            float linearTerm = config.baseXpToLevelUp + config.xpIncrementPerLevel * levelIndex;
            float growthTerm = config.xpGrowthMultiplier > 1f
                ? MathF.Pow(config.xpGrowthMultiplier, levelIndex)
                : 1f;

            return MathF.Max(1f, MathF.Round(linearTerm * growthTerm, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Applies an XP delta to the current level/XP state and resolves single or multi-level overflow.
        /// </summary>
        public XpGrantResult AddXp(int currentLevel, float currentXp, float xpDelta)
        {
            int safeLevel = Math.Max(1, currentLevel);
            float safeXp = float.IsNaN(currentXp) || float.IsInfinity(currentXp) ? 0f : MathF.Max(0f, currentXp);

            if (float.IsNaN(xpDelta) || float.IsInfinity(xpDelta) || xpDelta <= 0f)
            {
                return new XpGrantResult(
                    safeLevel,
                    safeLevel,
                    safeXp,
                    GetXpRequiredForNextLevel(safeLevel),
                    0,
                    0f);
            }

            int startLevel = safeLevel;
            float workingXp = safeXp + xpDelta;
            int levelsGained = 0;

            while (true)
            {
                float required = GetXpRequiredForNextLevel(safeLevel);
                if (workingXp + 0.0001f < required)
                    break;

                workingXp = MathF.Max(0f, workingXp - required);
                safeLevel++;
                levelsGained++;
            }

            float nextRequired = GetXpRequiredForNextLevel(safeLevel);
            return new XpGrantResult(
                startLevel,
                safeLevel,
                workingXp,
                nextRequired,
                levelsGained,
                xpDelta);
        }
    }
}

