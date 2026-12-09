using DoomDriver.Economy;
using UnityEngine;
using UnityEngine.Video;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Data-driven configuration for a single DoomTok reel clip.
    /// Stores the VideoClip, optional fallback AudioClip, minimum order difficulty,
    /// XP scaling multiplier, and optional series metadata.
    /// </summary>
    [CreateAssetMenu(fileName = "Reel_New", menuName = "DoomDriver/Phone/Reel Definition")]
    public class ReelDefinition : ScriptableObject
    {
        [Header("Media")]
        [Tooltip("Video clip asset (.webm VP8 or .mp4) played on the phone screen.")]
        [SerializeField] private VideoClip videoClip;

        [Tooltip("Optional separate audio track. Leave null when audio is embedded inside the video.")]
        [SerializeField] private AudioClip fallbackAudioClip;

        [Header("Metadata & Progression")]
        [SerializeField] private string title;

        [Tooltip("Minimum delivery order difficulty required for this reel to appear. Easy clips also appear on Medium/Hard.")]
        [SerializeField] private DifficultyLevel minOrderDifficulty = DifficultyLevel.Easy;

        [Tooltip("Override duration in seconds. When <= 0, uses videoClip.length automatically.")]
        [SerializeField, Min(0f)] private float durationOverrideSeconds = 0f;

        [Tooltip("Per-clip XP multiplier applied on top of length and streak scaling.")]
        [SerializeField, Min(0.1f)] private float xpMultiplier = 1.0f;

        [Header("Optional Series")]
        [Tooltip("Leave empty for standalone clips. Clips sharing a seriesId chain in partIndex order.")]
        [SerializeField] private string seriesId;
        [SerializeField, Min(0)] private int partIndex = 0;
        [SerializeField, Min(0)] private int totalPartsInSeries = 0;

        public VideoClip VideoClip => videoClip;
        public AudioClip FallbackAudioClip => fallbackAudioClip;
        public string Title => string.IsNullOrWhiteSpace(title) ? name : title;
        public DifficultyLevel MinOrderDifficulty => minOrderDifficulty;
        public float XpMultiplier => Mathf.Max(0.1f, xpMultiplier);
        public string SeriesId => seriesId;
        public int PartIndex => partIndex;
        public int TotalPartsInSeries => totalPartsInSeries;

        /// <summary>
        /// Effective duration in seconds (uses durationOverrideSeconds if > 0, otherwise videoClip.length, or 5s fallback).
        /// </summary>
        public float EffectiveDuration
        {
            get
            {
                if (durationOverrideSeconds > 0f)
                    return durationOverrideSeconds;

                if (videoClip != null && videoClip.length > 0.1d)
                    return (float)videoClip.length;

                return 5f;
            }
        }

        public void Configure(
            VideoClip clip,
            AudioClip audio,
            string reelTitle,
            DifficultyLevel difficulty,
            float overrideDuration = 0f,
            float customXpMultiplier = 1f,
            string series = "",
            int part = 0,
            int totalParts = 0)
        {
            videoClip = clip;
            fallbackAudioClip = audio;
            title = reelTitle;
            minOrderDifficulty = difficulty;
            durationOverrideSeconds = Mathf.Max(0f, overrideDuration);
            xpMultiplier = Mathf.Max(0.1f, customXpMultiplier);
            seriesId = series ?? string.Empty;
            partIndex = Mathf.Max(0, part);
            totalPartsInSeries = Mathf.Max(0, totalParts);
        }
    }
}
