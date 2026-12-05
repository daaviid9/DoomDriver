using System;
using System.Collections;
using DoomDriver.Phone;
using UnityEngine;
using UnityEngine.Video;

public class ReelsManager : MonoBehaviour
{
    [Header("Video Players")]
    public VideoPlayer playerA;
    public VideoPlayer playerB;

    [Header("Render Textures")]
    public RenderTexture textureA;
    public RenderTexture textureB;

    [Header("Screen Material")]
    public Material screenMaterial; // Screen512 material

    [Header("Video Clips")]
    public VideoClip[] reelClips;
    public bool randomOrder = true;

    [Header("Timing")]
    public float reelDuration = 5f;       // How long each reel plays
    public float swipeDuration = 0.4f;    // How long the swipe animation takes
    public AnimationCurve swipeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Audio")]
    public AudioSource reelsAudioSource;  // AudioSource pre zvuk reelov
    public AudioClip[] reelAudioClips;    // Zvuky prislúchajúce k videám (ideálne 5s kúsky)

    public float NormalizedReelProgress => playbackTracker != null ? playbackTracker.NormalizedProgress : 0f;
    public bool IsPlaybackActive => isActive;
    public float ReelDuration => playbackTracker != null ? playbackTracker.Duration : Mathf.Max(ReelPlaybackTracker.MinDuration, reelDuration);

    /// <summary>
    /// Fired whenever normalized progress [0..1] of the current reel changes (or resets to 0).
    /// </summary>
    public event Action<float> OnReelProgressChanged;

    /// <summary>
    /// Fired once when a reel finishes. Argument is true when completed in one continuous hold without lowering the phone.
    /// </summary>
    public event Action<bool> OnReelCompleted;

    /// <summary>
    /// Fired when reels playback active state toggles.
    /// </summary>
    public event Action<bool> OnPlaybackActiveChanged;

    private ReelPlaybackTracker playbackTracker;
    private bool useA = true;              // Which player is currently active
    private bool isSwiping = false;
    private int lastClipIndex = -1;
    private bool isActive = false;         // Či je mobil vytiahnutý
    private bool isPaused = false;         // Či je hra zapauzovaná (ESC / PauseController)
    private Coroutine swipeCoroutine;
    private VideoPlayer swipingTargetPlayer;

    private void Awake()
    {
        EnsureTracker();
    }

    private void EnsureTracker()
    {
        if (playbackTracker == null)
        {
            playbackTracker = new ReelPlaybackTracker(reelDuration);
        }
    }

    public void SetReelDuration(float newDuration)
    {
        EnsureTracker();
        reelDuration = Mathf.Max(ReelPlaybackTracker.MinDuration, newDuration);
        playbackTracker.SetDuration(reelDuration);
    }

    private void Start()
    {
        EnsureTracker();

        if (playerA != null)
        {
            playerA.targetTexture = textureA;
            playerA.isLooping = true;
            playerA.Pause();
        }

        if (playerB != null)
        {
            playerB.targetTexture = textureB;
            playerB.isLooping = true;
            playerB.Pause();
        }

        if (reelsAudioSource != null)
        {
            reelsAudioSource.loop = true;
            reelsAudioSource.Pause();
        }

        if (screenMaterial != null)
        {
            screenMaterial.mainTexture = textureA;
            screenMaterial.mainTextureOffset = Vector2.zero;
        }

        if (reelClips == null || reelClips.Length == 0)
        {
            Debug.LogWarning("No reel clips assigned!");
        }

        OnReelProgressChanged?.Invoke(0f);
    }

    // --- Ovládanie cez PhoneSystem ---
    public void SetActive(bool active)
    {
        EnsureTracker();

        if (isActive == active)
            return;

        isActive = active;
        OnPlaybackActiveChanged?.Invoke(active);

        if (reelClips == null || reelClips.Length == 0)
            return;

        if (active)
        {
            if (isSwiping)
            {
                if (!isPaused)
                {
                    ResumeSwipingPlayback();
                }

                return;
            }

            VideoPlayer currentPlayer = useA ? playerA : playerB;
            RenderTexture currentTex = useA ? textureA : textureB;
            bool needsNewClip = playbackTracker.BeginOrResume();

            if (needsNewClip)
            {
                StartFreshClip(currentPlayer, currentTex);
                OnReelProgressChanged?.Invoke(0f);
            }
            else
            {
                if (!isPaused)
                {
                    ResumeCurrentClip(currentPlayer, currentTex);
                }
                OnReelProgressChanged?.Invoke(playbackTracker.NormalizedProgress);
            }
        }
        else
        {
            playbackTracker.Pause();
            PauseActivePlayback();
        }
    }

    /// <summary>
    /// Freezes or resumes media playback on game pause without interrupting the current reel
    /// or hiding progress tracking.
    /// </summary>
    public void SetPaused(bool paused)
    {
        EnsureTracker();

        if (isPaused == paused)
            return;

        isPaused = paused;

        if (isPaused)
        {
            PauseActivePlayback();
            return;
        }

        if (!isActive || reelClips == null || reelClips.Length == 0)
            return;

        if (isSwiping)
        {
            ResumeSwipingPlayback();
            return;
        }

        if (playbackTracker.HasActiveClip)
        {
            ResumeCurrentClip(useA ? playerA : playerB, useA ? textureA : textureB);
        }
    }

    private void ResumeSwipingPlayback()
    {
        if (swipingTargetPlayer != null && swipingTargetPlayer.isPrepared && !swipingTargetPlayer.isPlaying)
        {
            swipingTargetPlayer.Play();
        }

        if (reelsAudioSource != null && reelsAudioSource.clip != null && !reelsAudioSource.isPlaying)
        {
            reelsAudioSource.UnPause();
        }
    }

    /// <summary>
    /// Clears current reel progress and clip state when leaving an active delivery.
    /// </summary>
    public void ResetSession()
    {
        EnsureTracker();

        if (swipeCoroutine != null)
        {
            StopCoroutine(swipeCoroutine);
            swipeCoroutine = null;
        }

        isSwiping = false;
        swipingTargetPlayer = null;
        isActive = false;
        isPaused = false;

        if (playerA != null) playerA.Stop();
        if (playerB != null) playerB.Stop();

        if (reelsAudioSource != null)
        {
            reelsAudioSource.Stop();
            reelsAudioSource.clip = null;
        }

        if (screenMaterial != null)
        {
            screenMaterial.mainTexture = useA ? textureA : textureB;
            screenMaterial.mainTextureOffset = Vector2.zero;
        }

        playbackTracker.ResetSession();
        OnPlaybackActiveChanged?.Invoke(false);
        OnReelProgressChanged?.Invoke(0f);
    }

    private void StartFreshClip(VideoPlayer targetPlayer, RenderTexture targetTex)
    {
        if (targetPlayer != null)
        {
            targetPlayer.clip = PickNextClip();
            targetPlayer.targetTexture = targetTex;
            targetPlayer.isLooping = true;
            if (!isPaused)
            {
                targetPlayer.Play();
            }
            else
            {
                targetPlayer.Pause();
            }
        }
        else
        {
            PickNextClip();
        }

        if (screenMaterial != null && targetTex != null)
        {
            screenMaterial.mainTexture = targetTex;
            screenMaterial.mainTextureOffset = Vector2.zero;
        }

        PlayAudioForCurrentClip(restartFromBeginning: true);
        if (isPaused && reelsAudioSource != null && reelsAudioSource.isPlaying)
        {
            reelsAudioSource.Pause();
        }
    }

    private void ResumeCurrentClip(VideoPlayer targetPlayer, RenderTexture targetTex)
    {
        if (targetPlayer != null)
        {
            targetPlayer.targetTexture = targetTex;
            if (!targetPlayer.isPlaying)
                targetPlayer.Play();
        }

        if (screenMaterial != null && targetTex != null)
        {
            screenMaterial.mainTexture = targetTex;
        }

        if (reelsAudioSource != null && reelsAudioSource.clip != null && !reelsAudioSource.isPlaying)
        {
            reelsAudioSource.UnPause();
        }
    }

    private void PauseActivePlayback()
    {
        VideoPlayer currentPlayer = useA ? playerA : playerB;
        if (currentPlayer != null && currentPlayer.isPlaying)
            currentPlayer.Pause();

        if (swipingTargetPlayer != null && swipingTargetPlayer.isPlaying)
            swipingTargetPlayer.Pause();

        if (reelsAudioSource != null && reelsAudioSource.isPlaying)
            reelsAudioSource.Pause();
    }

    private void PlayAudioForCurrentClip(bool restartFromBeginning)
    {
        if (reelsAudioSource == null || reelAudioClips == null || lastClipIndex < 0 || lastClipIndex >= reelAudioClips.Length)
            return;

        AudioClip targetAudio = reelAudioClips[lastClipIndex];
        if (targetAudio == null)
            return;

        if (restartFromBeginning || reelsAudioSource.clip != targetAudio)
        {
            reelsAudioSource.clip = targetAudio;
            reelsAudioSource.Play();
        }
        else if (!reelsAudioSource.isPlaying)
        {
            reelsAudioSource.UnPause();
        }
    }

    private void Update()
    {
        if (isPaused || !isActive || isSwiping || reelClips == null || reelClips.Length == 0)
            return;

        EnsureTracker();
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
            OnReelCompleted?.Invoke(withoutInterruption);
            swipeCoroutine = StartCoroutine(SwipeToNextReel());
        }
    }

    private VideoClip PickNextClip()
    {
        if (reelClips.Length == 1)
        {
            lastClipIndex = 0;
            return reelClips[0];
        }

        int index;
        if (randomOrder)
        {
            // Pick random, but not the same as last time
            do
            {
                index = UnityEngine.Random.Range(0, reelClips.Length);
            } while (index == lastClipIndex);
        }
        else
        {
            // Sequential
            index = (lastClipIndex + 1) % reelClips.Length;
        }

        lastClipIndex = index;
        return reelClips[index];
    }

    private IEnumerator SwipeToNextReel()
    {
        isSwiping = true;

        // Prepare the OTHER player with next clip
        VideoPlayer currentPlayer = useA ? playerA : playerB;
        VideoPlayer nextPlayer = useA ? playerB : playerA;
        RenderTexture nextTex = useA ? textureB : textureA;
        swipingTargetPlayer = nextPlayer;

        if (nextPlayer != null)
        {
            nextPlayer.clip = PickNextClip();
            nextPlayer.targetTexture = nextTex;
            nextPlayer.isLooping = true;
            nextPlayer.Prepare();

            while (!nextPlayer.isPrepared || isPaused)
                yield return null;

            if (isActive && !isPaused)
            {
                nextPlayer.Play();
            }
            else
            {
                nextPlayer.Pause();
            }
        }
        else
        {
            PickNextClip();
        }

        // Sync audio to the next clip (playing only if still active and unpaused)
        if (isActive && !isPaused)
        {
            PlayAudioForCurrentClip(restartFromBeginning: true);
        }
        else if (reelsAudioSource != null && reelAudioClips != null && lastClipIndex >= 0 && lastClipIndex < reelAudioClips.Length)
        {
            reelsAudioSource.Stop();
            reelsAudioSource.clip = reelAudioClips[lastClipIndex];
            reelsAudioSource.Play();
            reelsAudioSource.Pause();
        }

        // Animate swipe: blend from current texture to next
        float elapsed = 0f;
        float safeSwipeDuration = Mathf.Max(0.01f, swipeDuration);
        while (elapsed < safeSwipeDuration)
        {
            if (isPaused)
            {
                yield return null;
                continue;
            }

            elapsed += Time.deltaTime;
            float t = swipeCurve.Evaluate(Mathf.Clamp01(elapsed / safeSwipeDuration));

            if (screenMaterial != null)
            {
                if (t > 0.5f && nextTex != null)
                    screenMaterial.mainTexture = nextTex;

                screenMaterial.mainTextureOffset = new Vector2(0, -t);
            }

            yield return null;
        }

        // Finalize: new texture fully visible, offset back to 0
        if (screenMaterial != null)
        {
            if (nextTex != null)
                screenMaterial.mainTexture = nextTex;
            screenMaterial.mainTextureOffset = Vector2.zero;
        }

        if (currentPlayer != null)
            currentPlayer.Stop();

        useA = !useA;
        swipingTargetPlayer = null;
        swipeCoroutine = null;
        isSwiping = false;

        playbackTracker.BeginNextReel(isActive);
        OnReelProgressChanged?.Invoke(0f);

        if (!isActive)
        {
            PauseActivePlayback();
        }
    }

    private void OnDestroy()
    {
        // Reset material offset so it doesn't persist after play
        if (screenMaterial != null)
        {
            screenMaterial.mainTextureOffset = Vector2.zero;
        }
    }
}
