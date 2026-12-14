using System;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Immutable XP and metadata payload emitted when a reel completes.
    /// </summary>
    public readonly struct ReelCompletionResult
    {
        public readonly float DurationSeconds;
        public readonly float BaseXp;
        public readonly float LengthTierMultiplier;
        public readonly float StreakMultiplier;
        public readonly float ClipXpMultiplier;
        public readonly float SeriesBonusXp;
        public readonly float FinalXp;
        public readonly bool WithoutInterruption;
        public readonly string ReelTitle;
        public readonly string SeriesId;
        public readonly int PartIndex;
        public readonly int TotalPartsInSeries;
        public readonly bool IsSeriesCompleted;

        public ReelCompletionResult(
            float durationSeconds,
            float baseXp,
            float lengthTierMultiplier,
            float streakMultiplier,
            float clipXpMultiplier,
            float seriesBonusXp,
            float finalXp,
            bool withoutInterruption,
            string reelTitle,
            string seriesId,
            int partIndex,
            int totalPartsInSeries,
            bool isSeriesCompleted)
        {
            DurationSeconds = durationSeconds;
            BaseXp = baseXp;
            LengthTierMultiplier = lengthTierMultiplier;
            StreakMultiplier = streakMultiplier;
            ClipXpMultiplier = clipXpMultiplier;
            SeriesBonusXp = seriesBonusXp;
            FinalXp = finalXp;
            WithoutInterruption = withoutInterruption;
            ReelTitle = reelTitle;
            SeriesId = seriesId;
            PartIndex = partIndex;
            TotalPartsInSeries = totalPartsInSeries;
            IsSeriesCompleted = isSeriesCompleted;
        }
    }

    /// <summary>
    /// Pure C# XP calculator for reels: scales base XP linearly with clip duration,
    /// applies a risk-reward multiplier for longer reels, applies Doomscroll Streak,
    /// and awards an optional bonus upon finishing a multi-part series.
    /// </summary>
    public static class ReelXpCalculator
    {
        // Tuned against the run XP curve (50 XP for Lv 1 -> 2, +25 per level): a 4s reel = 20 XP,
        // an 8s reel = 50 XP, so reels level about as fast as the old flat 25 XP/reel but reward longer clips.
        public const float DefaultBaseXpPerSecond = 5f;
        public const float DefaultSeriesCompletionBonusRatio = 0.5f;

        /// <summary>
        /// Risk-reward multiplier based on reel duration: longer clips require more road-distraction risk
        /// and therefore grant more XP per second.
        /// </summary>
        public static float GetLengthTierMultiplier(float durationSeconds)
        {
            if (durationSeconds >= 20f) return 1.8f;
            if (durationSeconds >= 12f) return 1.5f;
            if (durationSeconds >= 7f) return 1.25f;
            return 1.0f;
        }

        public static ReelCompletionResult Calculate(
            float durationSeconds,
            float baseXpPerSecond,
            float streakMultiplier,
            bool withoutInterruption,
            float clipXpMultiplier = 1f,
            string reelTitle = "",
            string seriesId = "",
            int partIndex = 0,
            int totalPartsInSeries = 0,
            float seriesCompletionBonusRatio = DefaultSeriesCompletionBonusRatio)
        {
            float safeDuration = Math.Max(0.1f, durationSeconds);
            float safeXpPerSec = Math.Max(0.1f, baseXpPerSecond);
            float safeStreak = Math.Max(1.0f, streakMultiplier);
            float safeClipMult = Math.Max(0.1f, clipXpMultiplier);

            float lengthMult = GetLengthTierMultiplier(safeDuration);
            float baseXp = safeDuration * safeXpPerSec;
            float coreXp = baseXp * lengthMult * safeClipMult * safeStreak;

            bool hasSeries = !string.IsNullOrEmpty(seriesId) && totalPartsInSeries > 1;
            bool isSeriesCompleted = hasSeries && partIndex >= totalPartsInSeries;
            float seriesBonus = isSeriesCompleted ? coreXp * Math.Max(0f, seriesCompletionBonusRatio) : 0f;
            float finalXp = (float)Math.Round(coreXp + seriesBonus);

            return new ReelCompletionResult(
                durationSeconds: safeDuration,
                baseXp: baseXp,
                lengthTierMultiplier: lengthMult,
                streakMultiplier: safeStreak,
                clipXpMultiplier: safeClipMult,
                seriesBonusXp: seriesBonus,
                finalXp: finalXp,
                withoutInterruption: withoutInterruption,
                reelTitle: reelTitle ?? string.Empty,
                seriesId: seriesId ?? string.Empty,
                partIndex: partIndex,
                totalPartsInSeries: totalPartsInSeries,
                isSeriesCompleted: isSeriesCompleted);
        }
    }
}
