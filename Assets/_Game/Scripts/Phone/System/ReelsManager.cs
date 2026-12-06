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

    [Header("Timing")]
    public float reelDuration = 5f;
    [Tooltip("Reaction grace window (seconds) at the start of a new reel. If Space is released within this time, progress resets to 0 without marking the reel interrupted (so the next phone raise only needs 1 full reel to earn a streak).")]
    [SerializeField, Min(0f)] private float interruptionGraceThreshold = ReelPlaybackTracker.DefaultInterruptionGraceThreshold;

    [Header("Doomscroll Streak")]
    [Tooltip("XP multipliers indexed by consecutive uninterrupted reels (0 = base, 1 = 1st uninterrupted reel, etc.).")]
    [SerializeField] private float[] streakMultipliers = { 1.0f, 1.25f, 1.5f, 2.0f };

    public float NormalizedReelProgress => playbackTracker != null ? playbackTracker.NormalizedProgress : 0f;
    public bool IsPlaybackActive => isActive;
    public bool IsPaused => isPaused;
    public float ReelDuration => playbackTracker != null ? playbackTracker.Duration : Mathf.Max(ReelPlaybackTracker.MinDuration, reelDuration);
    public int CurrentStreakCount => streakTracker != null ? streakTracker.CurrentStreakCount : 0;
    public float StreakXpMultiplier => streakTracker != null ? streakTracker.CurrentMultiplier : 1.0f;

    /// <summary>Fired whenever normalized progress [0..1] of the current reel changes (or resets to 0).</summary>
    public event Action<float> OnReelProgressChanged;

    /// <summary>Fired once when a reel finishes. Argument is true when completed in one continuous hold without lowering the phone.</summary>
    public event Action<bool> OnReelCompleted;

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

    private ReelPlaybackTracker playbackTracker;
    private DoomscrollStreakTracker streakTracker;
    private bool isSwiping;
    private bool isActive;
    private bool isPaused;
    private bool subscribedToMedia;

    private void Awake()
    {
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
        subscribedToMedia = true;
    }

    private void UnsubscribeFromMediaPlayer()
    {
        if (mediaPlayer == null || !subscribedToMedia)
            return;

        mediaPlayer.OnSwipeCompleted -= HandleSwipeCompleted;
        subscribedToMedia = false;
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

    public void SetReelDuration(float newDuration)
    {
        EnsureTrackers();
        reelDuration = Mathf.Max(ReelPlaybackTracker.MinDuration, newDuration);
        playbackTracker.SetDuration(reelDuration);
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
            playbackTracker.Pause();
            ResetStreakWithNotification();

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
        if (isPaused || !isActive || isSwiping)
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

            bool hasMediaSwipe = mediaPlayer != null && mediaPlayer.HasClips;
            if (hasMediaSwipe)
                isSwiping = true;

            OnReelCompleted?.Invoke(withoutInterruption);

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
