using System;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Pure C# tracker for uninterrupted Doomscroll Streak counts and XP multipliers.
    /// Multipliers are configurable so designers can tune tiers in the Inspector
    /// or override them with perks (e.g., Algorithm Overdrive).
    /// </summary>
    public sealed class DoomscrollStreakTracker
    {
        public static readonly float[] DefaultMultipliers = { 1.0f, 1.25f, 1.5f, 2.0f };

        private float[] tierMultipliers;

        public int CurrentStreakCount { get; private set; }
        public float CurrentMultiplier => GetMultiplierForStreak(CurrentStreakCount);

        public DoomscrollStreakTracker(float[] multipliers = null)
        {
            SetMultipliers(multipliers);
        }

        public void SetMultipliers(float[] multipliers)
        {
            float[] source = (multipliers != null && multipliers.Length > 0) ? multipliers : DefaultMultipliers;
            tierMultipliers = new float[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                tierMultipliers[i] = Math.Max(0.1f, source[i]);
            }
        }

        public float GetMultiplierForStreak(int streakCount)
        {
            if (tierMultipliers == null || tierMultipliers.Length == 0)
                return 1.0f;

            int index = Math.Clamp(streakCount, 0, tierMultipliers.Length - 1);
            return tierMultipliers[index];
        }

        /// <summary>
        /// Updates streak on reel completion and returns the multiplier earned for that reel.
        /// </summary>
        public float RegisterReelCompleted(bool withoutInterruption)
        {
            if (withoutInterruption)
            {
                CurrentStreakCount++;
            }
            else
            {
                CurrentStreakCount = 0;
            }

            return CurrentMultiplier;
        }

        /// <summary>
        /// Resets streak back to 0 (base tier). Returns true if the streak actually changed.
        /// </summary>
        public bool Reset()
        {
            if (CurrentStreakCount == 0)
                return false;

            CurrentStreakCount = 0;
            return true;
        }
    }
}
