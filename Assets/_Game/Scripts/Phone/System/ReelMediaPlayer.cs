using System;
using System.Collections;
using System.Collections.Generic;
using DoomDriver.Economy;
using DoomDriver.UI;
using UnityEngine;
using UnityEngine.Video;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Handles dual VideoPlayer A/B playback, RenderTexture screen material swipe transitions,
    /// and synced reel audio. Listens to ReelsManager session events (SoC).
    /// </summary>
    public class ReelMediaPlayer : MonoBehaviour
    {
        [Header("Coordinator")]
        [SerializeField] private ReelsManager reelsManager;

        [Header("Video Players")]
        [SerializeField] private VideoPlayer playerA;
        [SerializeField] private VideoPlayer playerB;

        [Header("Render Textures")]
        [SerializeField] private RenderTexture textureA;
        [SerializeField] private RenderTexture textureB;

        [Header("Screen Material")]
        [SerializeField] private Material screenMaterial;

        [Header("Reel Catalog (Preferred)")]
        [Tooltip("Data-driven ReelCatalog asset. When populated, overrides legacy reelClips/reelAudioClips arrays.")]
        [SerializeField] private ReelCatalog reelCatalog;
        [SerializeField, Range(0f, 1f)] private float seriesContinuationChance = ReelCatalogSelector.DefaultSeriesContinuationChance;

        [Header("Legacy Video Clips (Fallback)")]
        [SerializeField] private VideoClip[] reelClips;
        [SerializeField] private bool randomOrder = true;

        [Header("Swipe Transition")]
        [SerializeField] private float swipeDuration = 0.4f;
        [SerializeField] private AnimationCurve swipeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Audio")]
        [SerializeField] private AudioSource reelsAudioSource;
        [SerializeField] private AudioClip[] reelAudioClips;
        [Tooltip("Master volume for both embedded video audio and fallback AudioSource clips.")]
        [SerializeField, Range(0f, 1f)] private float reelVolume = 0.25f;

        public bool HasCatalogReels => catalogEntries.Count > 0;
        public bool HasClips => HasCatalogReels || (reelClips != null && reelClips.Length > 0);
        public bool IsSwiping => isSwiping;
        public ReelDefinition CurrentReel => currentReel;
        public float CurrentClipDuration => currentReel != null ? currentReel.EffectiveDuration : (reelsManager != null ? reelsManager.DefaultReelDuration : 5f);

        public event Action OnSwipeCompleted;
        public event Action<ReelDefinition> OnClipSelected;

        private readonly ReelClipSelector clipSelector = new ReelClipSelector();
        private readonly ReelCatalogSelector catalogSelector = new ReelCatalogSelector();
        private readonly List<ReelCatalogEntry> catalogEntries = new List<ReelCatalogEntry>();
        private readonly List<ReelDefinition> validReels = new List<ReelDefinition>();
        private ReelDefinition currentReel;
        private AudioClip currentFallbackAudio;
        private float currentPlaybackSpeed = 1f;
        private bool useA = true;
        private bool isSwiping;
        private bool isActive;
        private bool isPaused;
        private bool subscribed;
        private Coroutine swipeCoroutine;
        private Coroutine startClipCoroutine;
        private VideoPlayer swipingTargetPlayer;

        private VideoPlayer CurrentPlayer => useA ? playerA : playerB;
        private RenderTexture CurrentTexture => useA ? textureA : textureB;

        private float EffectiveReelVolume => reelVolume * MenuAudioAndSaveService.ReelsVolume;

        private void Awake()
        {
            if (reelsManager == null)
                reelsManager = GetComponent<ReelsManager>();

            if (playerA != null) playerA.playOnAwake = false;
            if (playerB != null) playerB.playOnAwake = false;

            RebuildCatalogCache();
        }

        public void SetCatalog(ReelCatalog catalog)
        {
            reelCatalog = catalog;
            RebuildCatalogCache();
        }

        public void RebuildCatalogCache()
        {
            catalogEntries.Clear();
            validReels.Clear();

            if (reelCatalog == null || reelCatalog.Reels == null)
                return;

            for (int i = 0; i < reelCatalog.Reels.Count; i++)
            {
                ReelDefinition def = reelCatalog.Reels[i];
                if (def == null || def.VideoClip == null)
                    continue;

                int idx = validReels.Count;
                validReels.Add(def);
                catalogEntries.Add(new ReelCatalogEntry(idx, def.MinOrderDifficulty, def.SeriesId, def.PartIndex));
            }
        }

        public void SetPlaybackSpeedMultiplier(float speed)
        {
            currentPlaybackSpeed = Mathf.Clamp(speed, 0.5f, 3.0f);
            if (CurrentPlayer != null) CurrentPlayer.playbackSpeed = currentPlaybackSpeed;
            if (swipingTargetPlayer != null) swipingTargetPlayer.playbackSpeed = currentPlaybackSpeed;
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe();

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
                reelsAudioSource.volume = EffectiveReelVolume;
                reelsAudioSource.Pause();
            }

            if (screenMaterial != null)
            {
                screenMaterial.mainTexture = textureA;
                screenMaterial.mainTextureOffset = Vector2.zero;
            }

            if (!HasClips)
            {
                Debug.LogWarning("[ReelMediaPlayer] No reel clips assigned!");
            }

            if (reelsManager != null)
            {
                isActive = reelsManager.IsPlaybackActive;
                isPaused = reelsManager.IsPaused;
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (reelsManager == null || subscribed)
                return;

            reelsManager.OnClipStartRequested += HandleClipStartRequested;
            reelsManager.OnClipResumeRequested += HandleClipResumeRequested;
            reelsManager.OnPlaybackActiveChanged += HandlePlaybackActiveChanged;
            reelsManager.OnPauseStateChanged += HandlePauseStateChanged;
            reelsManager.OnReelCompleted += HandleReelCompleted;
            reelsManager.OnSessionReset += ResetMedia;
            subscribed = true;

            isActive = reelsManager.IsPlaybackActive;
            isPaused = reelsManager.IsPaused;
            if (isPaused)
                PauseActivePlayback();
        }

        private void Unsubscribe()
        {
            if (reelsManager == null || !subscribed)
                return;

            reelsManager.OnClipStartRequested -= HandleClipStartRequested;
            reelsManager.OnClipResumeRequested -= HandleClipResumeRequested;
            reelsManager.OnPlaybackActiveChanged -= HandlePlaybackActiveChanged;
            reelsManager.OnPauseStateChanged -= HandlePauseStateChanged;
            reelsManager.OnReelCompleted -= HandleReelCompleted;
            reelsManager.OnSessionReset -= ResetMedia;
            subscribed = false;
        }

        private void HandlePlaybackActiveChanged(bool active)
        {
            isActive = active;

            if (!active)
            {
                PauseActivePlayback();
            }
            else if (isSwiping && !isPaused)
            {
                ResumeSwipingPlayback();
            }
        }

        private void HandlePauseStateChanged(bool paused)
        {
            isPaused = paused;

            if (reelsAudioSource != null)
                reelsAudioSource.mute = isPaused;

            if (isPaused)
            {
                PauseActivePlayback();
                return;
            }

            if (!isActive || !HasClips)
                return;

            if (isSwiping)
            {
                ResumeSwipingPlayback();
            }
            else
            {
                ResumeCurrentClip(CurrentPlayer, CurrentTexture);
            }
        }

        private void HandleClipStartRequested()
        {
            if (!HasClips || isPaused)
                return;

            StartFreshClip(CurrentPlayer, CurrentTexture);
        }

        private void HandleClipResumeRequested()
        {
            if (!HasClips || isPaused)
                return;

            ResumeCurrentClip(CurrentPlayer, CurrentTexture);
        }

        private void HandleReelCompleted(bool _)
        {
            if (!HasClips)
                return;

            if (swipeCoroutine != null)
                StopCoroutine(swipeCoroutine);

            swipeCoroutine = StartCoroutine(SwipeToNextReel());
        }

        public void ResetMedia()
        {
            if (swipeCoroutine != null)
            {
                StopCoroutine(swipeCoroutine);
                swipeCoroutine = null;
            }

            if (startClipCoroutine != null)
            {
                StopCoroutine(startClipCoroutine);
                startClipCoroutine = null;
            }

            isSwiping = false;
            swipingTargetPlayer = null;
            isActive = false;
            isPaused = false;

            if (playerA != null) playerA.Stop();
            if (playerB != null) playerB.Stop();

            if (reelsAudioSource != null)
            {
                reelsAudioSource.mute = false;
                reelsAudioSource.Stop();
                reelsAudioSource.clip = null;
            }

            if (screenMaterial != null)
            {
                screenMaterial.mainTexture = CurrentTexture;
                screenMaterial.mainTextureOffset = Vector2.zero;
            }
        }

        private void StartFreshClip(VideoPlayer targetPlayer, RenderTexture targetTex)
        {
            VideoClip clip = PickNextClip();
            if (clip == null)
            {
                Debug.LogWarning("[ReelMediaPlayer] PickNextClip returned null! Run 'Tools -> DoomDriver -> Reels -> Build Reel Catalog From Folder' and assign MainReelCatalog.");
                return;
            }

            if (startClipCoroutine != null)
            {
                StopCoroutine(startClipCoroutine);
                startClipCoroutine = null;
            }

            if (screenMaterial != null && targetTex != null)
            {
                screenMaterial.mainTexture = targetTex;
                screenMaterial.mainTextureOffset = Vector2.zero;
            }

            if (targetPlayer != null)
            {
                startClipCoroutine = StartCoroutine(PrepareAndPlayRoutine(targetPlayer, targetTex, clip));
            }

            PlayAudioForCurrentClip(restartFromBeginning: true);
            if (isPaused && reelsAudioSource != null && reelsAudioSource.isPlaying)
            {
                reelsAudioSource.Pause();
            }
        }

        private IEnumerator PrepareAndPlayRoutine(VideoPlayer targetPlayer, RenderTexture targetTex, VideoClip clip)
        {
            ConfigurePlayerClip(targetPlayer, targetTex, clip, currentFallbackAudio == null);
            targetPlayer.Prepare();

            while (!targetPlayer.isPrepared)
            {
                yield return null;
            }

            if (isActive && !isPaused)
            {
                targetPlayer.Play();
            }
            else
            {
                targetPlayer.Pause();
            }

            startClipCoroutine = null;
        }

        private void ConfigurePlayerClip(VideoPlayer targetPlayer, RenderTexture targetTex, VideoClip clip, bool enableEmbeddedAudio)
        {
            targetPlayer.Stop();
            targetPlayer.playOnAwake = false;
            targetPlayer.clip = clip;
            targetPlayer.targetTexture = targetTex;
            targetPlayer.isLooping = true;
            targetPlayer.playbackSpeed = currentPlaybackSpeed;

            if (enableEmbeddedAudio && reelsAudioSource != null)
            {
                if (reelsAudioSource.clip != null)
                {
                    reelsAudioSource.Stop();
                    reelsAudioSource.clip = null;
                }
                reelsAudioSource.volume = EffectiveReelVolume;
                targetPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                targetPlayer.EnableAudioTrack(0, true);
                targetPlayer.SetTargetAudioSource(0, reelsAudioSource);
            }
            else if (enableEmbeddedAudio)
            {
                targetPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
                if (targetPlayer.audioTrackCount > 0)
                {
                    targetPlayer.EnableAudioTrack(0, true);
                    targetPlayer.SetDirectAudioMute(0, false);
                    targetPlayer.SetDirectAudioVolume(0, EffectiveReelVolume);
                }
            }
            else
            {
                targetPlayer.audioOutputMode = VideoAudioOutputMode.None;
                if (targetPlayer.audioTrackCount > 0)
                {
                    targetPlayer.EnableAudioTrack(0, false);
                }
            }
        }

        private void OnValidate()
        {
            if (reelsAudioSource != null) reelsAudioSource.volume = reelVolume;
            if (playerA != null && playerA.audioTrackCount > 0) playerA.SetDirectAudioVolume(0, reelVolume);
            if (playerB != null && playerB.audioTrackCount > 0) playerB.SetDirectAudioVolume(0, reelVolume);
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

        private void PauseActivePlayback()
        {
            if (playerA != null)
                playerA.Pause();

            if (playerB != null)
                playerB.Pause();

            if (reelsAudioSource != null && reelsAudioSource.clip != null && reelsAudioSource.isPlaying)
                reelsAudioSource.Pause();
        }

        private void PlayAudioForCurrentClip(bool restartFromBeginning)
        {
            if (reelsAudioSource == null)
                return;

            AudioClip targetAudio = currentFallbackAudio;
            if (targetAudio == null && !HasCatalogReels)
            {
                int clipIndex = clipSelector.LastClipIndex;
                if (reelAudioClips != null && clipIndex >= 0 && clipIndex < reelAudioClips.Length)
                {
                    targetAudio = reelAudioClips[clipIndex];
                }
            }

            if (targetAudio == null)
            {
                if (reelsAudioSource.clip != null)
                {
                    if (reelsAudioSource.isPlaying)
                        reelsAudioSource.Stop();
                    reelsAudioSource.clip = null;
                }
                return;
            }

            if (restartFromBeginning || reelsAudioSource.clip != targetAudio)
            {
                reelsAudioSource.clip = targetAudio;
                reelsAudioSource.volume = EffectiveReelVolume;
                reelsAudioSource.Play();
            }
            else if (!reelsAudioSource.isPlaying)
            {
                reelsAudioSource.UnPause();
            }
        }

        private VideoClip PickNextClip()
        {
            if (!HasClips)
                return null;

            if (HasCatalogReels)
            {
                DifficultyLevel difficulty = OrderManager.Instance != null && OrderManager.Instance.SelectedOrder != null
                    ? OrderManager.Instance.SelectedOrder.Difficulty
                    : DifficultyLevel.Easy;

                int idx = catalogSelector.PickNextIndex(
                    catalogEntries,
                    difficulty,
                    randomOrder,
                    seriesContinuationChance,
                    max => UnityEngine.Random.Range(0, max),
                    () => UnityEngine.Random.value);

                currentReel = idx >= 0 && idx < validReels.Count ? validReels[idx] : null;
                currentFallbackAudio = currentReel != null ? currentReel.FallbackAudioClip : null;
                OnClipSelected?.Invoke(currentReel);
                return currentReel != null ? currentReel.VideoClip : null;
            }

            currentReel = null;
            int legacyIdx = clipSelector.PickNextIndex(reelClips.Length, randomOrder, max => UnityEngine.Random.Range(0, max));
            currentFallbackAudio = (reelAudioClips != null && legacyIdx >= 0 && legacyIdx < reelAudioClips.Length)
                ? reelAudioClips[legacyIdx]
                : null;
            OnClipSelected?.Invoke(null);
            return legacyIdx >= 0 ? reelClips[legacyIdx] : null;
        }

        private IEnumerator SwipeToNextReel()
        {
            isSwiping = true;

            VideoPlayer currentPlayer = CurrentPlayer;
            VideoPlayer nextPlayer = useA ? playerB : playerA;
            RenderTexture nextTex = useA ? textureB : textureA;
            swipingTargetPlayer = nextPlayer;

            VideoClip nextClip = PickNextClip();

            if (nextPlayer != null)
            {
                ConfigurePlayerClip(nextPlayer, nextTex, nextClip, currentFallbackAudio == null);
                nextPlayer.Prepare();

                while (!nextPlayer.isPrepared || isPaused)
                    yield return null;

                if (isActive && !isPaused)
                    nextPlayer.Play();
                else
                    nextPlayer.Pause();
            }

            if (isActive && !isPaused)
            {
                PlayAudioForCurrentClip(restartFromBeginning: true);
            }
            else
            {
                if (reelsAudioSource != null)
                {
                    reelsAudioSource.Stop();
                    if (currentFallbackAudio != null)
                    {
                        reelsAudioSource.clip = currentFallbackAudio;
                        reelsAudioSource.Play();
                        reelsAudioSource.Pause();
                    }
                    else
                    {
                        reelsAudioSource.clip = null;
                    }
                }
            }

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
            if (startClipCoroutine != null)
            {
                StopCoroutine(startClipCoroutine);
                startClipCoroutine = null;
            }

            isSwiping = false;

            if (!isActive || isPaused)
            {
                PauseActivePlayback();
            }

            OnSwipeCompleted?.Invoke();
        }

        private void OnDestroy()
        {
            if (screenMaterial != null)
            {
                screenMaterial.mainTextureOffset = Vector2.zero;
            }
        }
    }
}
