using System;
using System.Collections;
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

        [Header("Video Clips")]
        [SerializeField] private VideoClip[] reelClips;
        [SerializeField] private bool randomOrder = true;

        [Header("Swipe Transition")]
        [SerializeField] private float swipeDuration = 0.4f;
        [SerializeField] private AnimationCurve swipeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Audio")]
        [SerializeField] private AudioSource reelsAudioSource;
        [SerializeField] private AudioClip[] reelAudioClips;

        public bool HasClips => reelClips != null && reelClips.Length > 0;
        public bool IsSwiping => isSwiping;

        public event Action OnSwipeCompleted;

        private readonly ReelClipSelector clipSelector = new ReelClipSelector();
        private bool useA = true;
        private bool isSwiping;
        private bool isActive;
        private bool isPaused;
        private bool subscribed;
        private Coroutine swipeCoroutine;
        private VideoPlayer swipingTargetPlayer;

        private VideoPlayer CurrentPlayer => useA ? playerA : playerB;
        private RenderTexture CurrentTexture => useA ? textureA : textureB;

        private void Awake()
        {
            if (reelsManager == null)
                reelsManager = GetComponent<ReelsManager>();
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
            if (!HasClips)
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
                screenMaterial.mainTexture = CurrentTexture;
                screenMaterial.mainTextureOffset = Vector2.zero;
            }
        }

        private void StartFreshClip(VideoPlayer targetPlayer, RenderTexture targetTex)
        {
            VideoClip clip = PickNextClip();

            if (targetPlayer != null)
            {
                targetPlayer.clip = clip;
                targetPlayer.targetTexture = targetTex;
                targetPlayer.isLooping = true;
                if (!isPaused)
                    targetPlayer.Play();
                else
                    targetPlayer.Pause();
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
            VideoPlayer current = CurrentPlayer;
            if (current != null && current.isPlaying)
                current.Pause();

            if (swipingTargetPlayer != null && swipingTargetPlayer.isPlaying)
                swipingTargetPlayer.Pause();

            if (reelsAudioSource != null && reelsAudioSource.isPlaying)
                reelsAudioSource.Pause();
        }

        private void PlayAudioForCurrentClip(bool restartFromBeginning)
        {
            int clipIndex = clipSelector.LastClipIndex;
            if (reelsAudioSource == null || reelAudioClips == null || clipIndex < 0 || clipIndex >= reelAudioClips.Length)
                return;

            AudioClip targetAudio = reelAudioClips[clipIndex];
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

        private VideoClip PickNextClip()
        {
            if (!HasClips)
                return null;

            int index = clipSelector.PickNextIndex(reelClips.Length, randomOrder, max => UnityEngine.Random.Range(0, max));
            return index >= 0 ? reelClips[index] : null;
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
                nextPlayer.clip = nextClip;
                nextPlayer.targetTexture = nextTex;
                nextPlayer.isLooping = true;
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
                int clipIndex = clipSelector.LastClipIndex;
                if (reelsAudioSource != null && reelAudioClips != null && clipIndex >= 0 && clipIndex < reelAudioClips.Length)
                {
                    reelsAudioSource.Stop();
                    reelsAudioSource.clip = reelAudioClips[clipIndex];
                    reelsAudioSource.Play();
                    reelsAudioSource.Pause();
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
