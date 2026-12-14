using System;
using DoomDriver.Phone;
using UnityEngine;

/// <summary>
/// Coordinates reel playback timing, pause/resume state, Doomscroll Streak progression,
/// and emits decoupled events for UI, XP progression, and ReelMediaPlayer.
/// </summary>
public class ReelsManager : MonoBehaviour
{
    [Header("Media Player (Optional)")]
    [SerializeField] private ReelMediaPlayer mediaPlayer;

    [Header("Timing & XP")]
    public float reelDuration = 5f;
    [SerializeField, Min(0.1f)] private float baseXpPerSecond = ReelXpCalculator.DefaultBaseXpPerSecond;
    [SerializeField, Min(0f)] private float seriesCompletionBonusRatio = ReelXpCalculator.DefaultSeriesCompletionBonusRatio;
    [Tooltip("Reaction grace window (seconds) at the start of a new reel. If Space is released within this time, progress resets to 0 without marking the reel interrupted (so the next phone raise only needs 1 full reel to earn a streak).")]
    [SerializeField, Min(0f)] private float interruptionGraceThreshold = ReelPlaybackTracker.DefaultInterruptionGraceThreshold;

    [Header("Doomscroll Streak")]
    [Tooltip("XP multipliers indexed by consecutive uninterrupted reels (0 = base, 1 = 1st uninterrupted reel, etc.).")]
    [SerializeField] private float[] streakMultipliers = { 1.0f, 1.25f, 1.5f, 2.0f };

    [Tooltip("Grace period (seconds) after releasing Space before the Doomscroll Streak resets, giving the player a brief glance at the road.")]
    [SerializeField, Min(0f)] private float streakReleaseGraceSeconds = 0.5f;

    [Header("Optional Bonus Reels (MVP Disabled)")]
    [Tooltip("Enable rare Viral/Gold reels for bonus XP. Disabled by default for MVP.")]
    [SerializeField] private bool enableBonusReels = false;
    [SerializeField, Range(0f, 1f)] private float viralReelChance = 0.1f;
    [SerializeField, Min(1f)] private float viralReelXpMultiplier = 2.0f;

    public float DefaultReelDuration => reelDuration;
    public float NormalizedReelProgress => playbackTracker != null ? playbackTracker.NormalizedProgress : 0f;
    public bool IsPlaybackActive => isActive;
    public bool IsPaused => isPaused;
    public float ReelDuration => playbackTracker != null ? playbackTracker.Duration : Mathf.Max(ReelPlaybackTracker.MinDuration, reelDuration);
    public float CurrentLengthTierMultiplier => ReelXpCalculator.GetLengthTierMultiplier(ReelDuration);
    public int CurrentStreakCount => streakTracker != null ? streakTracker.CurrentStreakCount : 0;
    public float StreakXpMultiplier => streakTracker != null ? streakTracker.CurrentMultiplier : 1.0f;
    public float DefaultStreakReleaseGraceSeconds => defaultStreakReleaseGraceSeconds;
    public float[] DefaultStreakMultipliers => defaultStreakMultipliers;
    public bool IsCurrentReelBonus => isCurrentReelBonus;

    /// <summary>Fired whenever normalized progress [0..1] of the current reel changes (or resets to 0).</summary>
    public event Action<float> OnReelProgressChanged;

    /// <summary>Fired once when a reel finishes. Argument is true when completed in one continuous hold without lowering the phone.</summary>
    public event Action<bool> OnReelCompleted;

    /// <summary>Fired once when a reel finishes with full duration, length tier, streak, and series XP breakdown.</summary>
    public event Action<ReelCompletionResult> OnReelCompletedDetailed;

    /// <summary>Fired whenever the active ReelDefinition changes (e.g. start or swipe).</summary>
    public event Action<ReelDefinition> OnClipChanged;

    /// <summary>Fired when reels active state toggles (raising/lowering phone during delivery).</summary>
    public event Action<bool> OnPlaybackActiveChanged;

    /// <summary>Fired when Doomscroll Streak count or XP multiplier changes (count, multiplier).</summary>
    public event Action<int, float> OnStreakChanged;

    /// <summary>Fired when a fresh reel clip should be selected and started.</summary>
    public event Action OnClipStartRequested;

    /// <summary>Fired when an existing paused reel clip should resume.</summary>
    public event Action OnClipResumeRequested;

    /// <summary>Fired when game-level pause toggles.</summary>
    public event Action<bool> OnPauseStateChanged;

    /// <summary>Fired when the active delivery ends and reel session state is cleared.</summary>
    public event Action OnSessionReset;

    /// <summary>Optional hook fired when a Viral/Gold bonus reel starts (disabled by default for MVP).</summary>
    public event Action<bool> OnBonusReelStateChanged;

    private ReelPlaybackTracker playbackTracker;
    private DoomscrollStreakTracker streakTracker;
    private float durationScale = 1f;
    private float currentClipBaseDuration = 5f;
    private ReelDefinition currentReelDef;
    private bool isSwiping;
    private bool isActive;
    private bool isPaused;
    private bool subscribedToMedia;
    private float streakGraceTimer;
    private bool pendingStreakBreak;
    private float[] defaultStreakMultipliers;
    private float defaultStreakReleaseGraceSeconds;
    private bool isCurrentReelBonus;

    private void Awake()
    {
        defaultStreakMultipliers = streakMultipliers != null ? (float[])streakMultipliers.Clone() : DoomscrollStreakTracker.DefaultMultipliers;
        defaultStreakReleaseGraceSeconds = streakReleaseGraceSeconds;
        EnsureTrackers();
        if (mediaPlayer == null)
            mediaPlayer = GetComponent<ReelMediaPlayer>();
    }

    private void OnEnable()
    {
        SubscribeToMediaPlayer();
    }

    private void Start()
    {
        EnsureTrackers();
        SubscribeToMediaPlayer();
        OnReelProgressChanged?.Invoke(0f);
        OnStreakChanged?.Invoke(0, StreakXpMultiplier);
    }

    private void OnDisable()
    {
        UnsubscribeFromMediaPlayer();
    }

    private void EnsureTrackers()
    {
        if (playbackTracker == null)
            playbackTracker = new ReelPlaybackTracker(reelDuration, interruptionGraceThreshold);

        if (streakTracker == null)
            streakTracker = new DoomscrollStreakTracker(streakMultipliers);
    }

    private void SubscribeToMediaPlayer()
    {
        if (mediaPlayer == null || subscribedToMedia)
            return;

        mediaPlayer.OnSwipeCompleted += HandleSwipeCompleted;
        mediaPlayer.OnClipSelected += HandleClipSelected;
        subscribedToMedia = true;
    }

    private void UnsubscribeFromMediaPlayer()
    {
        if (mediaPlayer == null || !subscribedToMedia)
            return;

        mediaPlayer.OnSwipeCompleted -= HandleSwipeCompleted;
        mediaPlayer.OnClipSelected -= HandleClipSelected;
        subscribedToMedia = false;
    }

    private void HandleClipSelected(ReelDefinition reelDef)
    {
        currentReelDef = reelDef;
        currentClipBaseDuration = reelDef != null ? reelDef.EffectiveDuration : reelDuration;
        RollBonusReelState();
        ApplyEffectiveDuration();
        OnClipChanged?.Invoke(reelDef);
    }

    private void RollBonusReelState()
    {
        bool nextBonus = enableBonusReels && viralReelChance > 0f && UnityEngine.Random.value < viralReelChance;
        if (isCurrentReelBonus != nextBonus)
        {
            isCurrentReelBonus = nextBonus;
            OnBonusReelStateChanged?.Invoke(isCurrentReelBonus);
        }
    }

    private void ApplyEffectiveDuration()
    {
        EnsureTrackers();
        float baseDur = currentClipBaseDuration > 0f ? currentClipBaseDuration : reelDuration;
        float effective = Mathf.Max(ReelPlaybackTracker.MinDuration, baseDur * durationScale);
        playbackTracker.SetDuration(effective);

        if (mediaPlayer != null)
        {
            mediaPlayer.SetPlaybackSpeedMultiplier(durationScale > 0.01f ? 1f / durationScale : 1f);
        }
    }

    private void OnValidate()
    {
        if (playbackTracker != null)
        {
            playbackTracker.SetDuration(reelDuration);
            playbackTracker.SetInterruptionGraceThreshold(interruptionGraceThreshold);
        }

        if (streakTracker != null)
        {
            streakTracker.SetMultipliers(streakMultipliers);
        }
    }

    public void SetStreakMultipliers(float[] customMultipliers)
    {
        EnsureTrackers();
        streakMultipliers = customMultipliers;
        streakTracker.SetMultipliers(customMultipliers);
        OnStreakChanged?.Invoke(streakTracker.CurrentStreakCount, streakTracker.CurrentMultiplier);
    }

    public void SetStreakReleaseGraceSeconds(float seconds)
    {
        streakReleaseGraceSeconds = Mathf.Max(0f, seconds);
    }

    public void ResetPerkModifiers()
    {
        SetDurationScale(1f);
        SetStreakMultipliers(defaultStreakMultipliers);
        SetStreakReleaseGraceSeconds(defaultStreakReleaseGraceSeconds);
    }

    public void SetReelDuration(float newDuration)
    {
        EnsureTrackers();
        float baseRef = Mathf.Max(ReelPlaybackTracker.MinDuration, reelDuration);
        reelDuration = Mathf.Max(ReelPlaybackTracker.MinDuration, newDuration);
        durationScale = Mathf.Clamp(reelDuration / baseRef, 0.25f, 2f);
        ApplyEffectiveDuration();
    }

    /// <summary>
    /// Scales all reel durations proportionally (used by perks like Fast-Forward Algorithm, e.g. 0.8f = -20%).
    /// </summary>
    public void SetDurationScale(float scale)
    {
        durationScale = Mathf.Clamp(scale, 0.25f, 2f);
        ApplyEffectiveDuration();
    }

    public void SetActive(bool active)
    {
        EnsureTrackers();

        if (isActive == active)
            return;

        isActive = active;
        OnPlaybackActiveChanged?.Invoke(active);

        if (active)
        {
            // Player raised the phone again within the road-glance grace window -> preserve streak & reel!
            pendingStreakBreak = false;
            streakGraceTimer = 0f;

            if (isSwiping)
                return;

            bool needsNewClip = playbackTracker.BeginOrResume();
            if (needsNewClip)
            {
                OnClipStartRequested?.Invoke();
                OnReelProgressChanged?.Invoke(0f);
            }
            else
            {
                OnClipResumeRequested?.Invoke();
                OnReelProgressChanged?.Invoke(playbackTracker.NormalizedProgress);
            }
        }
        else
        {
            float previousProgress = playbackTracker.NormalizedProgress;

            if (streakReleaseGraceSeconds > 0f)
            {
                // Hold streak & uninterrupted flag briefly so the player can glance at the road (~0.5s)
                playbackTracker.Pause(markInterrupted: false);
                pendingStreakBreak = true;
                streakGraceTimer = streakReleaseGraceSeconds;
            }
            else
            {
                playbackTracker.Pause(markInterrupted: true);
                ResetStreakWithNotification();
            }

            if (!Mathf.Approximately(previousProgress, playbackTracker.NormalizedProgress))
            {
                OnReelProgressChanged?.Invoke(playbackTracker.NormalizedProgress);
            }
        }
    }

    /// <summary>
    /// Freezes or resumes playback on game pause without interrupting the current reel
    /// or hiding progress tracking.
    /// </summary>
    public void SetPaused(bool paused)
    {
        EnsureTrackers();

        if (isPaused == paused)
            return;

        isPaused = paused;
        OnPauseStateChanged?.Invoke(paused);
    }

    /// <summary>
    /// Clears current reel progress, streak, and clip state when leaving an active delivery.
    /// </summary>
    public void ResetSession()
    {
        EnsureTrackers();

        isSwiping = false;
        isActive = false;
        isPaused = false;
        pendingStreakBreak = false;
        streakGraceTimer = 0f;

        playbackTracker.ResetSession();
        ResetStreakWithNotification();
        OnSessionReset?.Invoke();
        OnPlaybackActiveChanged?.Invoke(false);
        OnReelProgressChanged?.Invoke(0f);
    }

    private void ResetStreakWithNotification()
    {
        if (streakTracker != null && streakTracker.Reset())
        {
            OnStreakChanged?.Invoke(0, streakTracker.CurrentMultiplier);
        }
    }

    private void Update()
    {
        if (isPaused)
            return;

        // Tick the road-glance grace timer while the phone is lowered
        if (!isActive && pendingStreakBreak)
        {
            streakGraceTimer -= Time.deltaTime;
            if (streakGraceTimer <= 0f)
            {
                pendingStreakBreak = false;
                streakGraceTimer = 0f;
                EnsureTrackers();
                playbackTracker.MarkInterrupted();
                ResetStreakWithNotification();
            }
            return;
        }

        if (!isActive || isSwiping)
            return;

        EnsureTrackers();
        if (!playbackTracker.HasActiveClip)
            return;

        float previousProgress = playbackTracker.NormalizedProgress;
        bool completed = playbackTracker.Tick(Time.deltaTime, out bool withoutInterruption);
        float currentProgress = playbackTracker.NormalizedProgress;

        if (!Mathf.Approximately(previousProgress, currentProgress))
        {
            OnReelProgressChanged?.Invoke(currentProgress);
        }

        if (completed)
        {
            UpdateStreakOnCompletion(withoutInterruption);

            float clipMult = currentReelDef != null ? currentReelDef.XpMultiplier : 1f;
            if (isCurrentReelBonus)
            {
                clipMult *= Mathf.Max(1f, viralReelXpMultiplier);
            }
            string title = currentReelDef != null ? currentReelDef.Title : "Reel";
            string seriesId = currentReelDef != null ? currentReelDef.SeriesId : string.Empty;
            int partIndex = currentReelDef != null ? currentReelDef.PartIndex : 0;
            int totalParts = currentReelDef != null ? currentReelDef.TotalPartsInSeries : 0;

            ReelCompletionResult result = ReelXpCalculator.Calculate(
                playbackTracker.Duration,
                baseXpPerSecond,
                StreakXpMultiplier,
                withoutInterruption,
                clipMult,
                title,
                seriesId,
                partIndex,
                totalParts,
                seriesCompletionBonusRatio);

            Debug.Log($"<color=#FBBF24>[ReelsManager]</color> 🎬 Completed '{result.ReelTitle}' ({result.DurationSeconds:F1}s, tier x{result.LengthTierMultiplier:0.##}, streak x{result.StreakMultiplier:0.##}) -> +{result.FinalXp:F0} XP");

            bool hasMediaSwipe = mediaPlayer != null && mediaPlayer.HasClips;
            if (hasMediaSwipe)
                isSwiping = true;

            OnReelCompleted?.Invoke(withoutInterruption);
            OnReelCompletedDetailed?.Invoke(result);

            if (!hasMediaSwipe)
            {
                playbackTracker.BeginNextReel();
                OnReelProgressChanged?.Invoke(0f);
            }
        }
    }

    private void UpdateStreakOnCompletion(bool withoutInterruption)
    {
        int previousStreak = streakTracker.CurrentStreakCount;
        float previousMultiplier = streakTracker.CurrentMultiplier;
        float newMultiplier = streakTracker.RegisterReelCompleted(withoutInterruption);

        if (streakTracker.CurrentStreakCount != previousStreak ||
            !Mathf.Approximately(previousMultiplier, newMultiplier))
        {
            OnStreakChanged?.Invoke(streakTracker.CurrentStreakCount, newMultiplier);
        }
    }

    private void HandleSwipeCompleted()
    {
        isSwiping = false;
        playbackTracker.BeginNextReel();
        OnReelProgressChanged?.Invoke(0f);
    }
}
