using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Handles audio-visual juice on reel completion and Doomscroll Streak updates.
    /// Decoupled from ReelsManager math via C# events (SoC).
    /// </summary>
    public class ReelCompletionFeedback : MonoBehaviour
    {
        [Header("Source")]
        [SerializeField] private ReelsManager reelsManager;

        [Header("Dopamine Chime Audio")]
        [SerializeField] private AudioSource chimeAudioSource;
        [SerializeField] private AudioClip completionChimeClip;
        [SerializeField, Range(0f, 1f)] private float chimeVolume = 0.85f;
        [SerializeField] private float baseChimePitch = 1.0f;
        [SerializeField] private float pitchStepPerStreak = 0.12f;
        [SerializeField] private float maxChimePitch = 1.6f;

        [Header("Visual Pulse (Optional)")]
        [SerializeField] private Graphic pulseTargetGraphic;
        [SerializeField] private Color normalPulseColor = new Color(0.25f, 0.95f, 0.55f, 1f);
        [SerializeField] private Color streakPulseColor = new Color(1f, 0.78f, 0.15f, 1f);
        [SerializeField] private Transform punchTarget;
        [SerializeField] private float punchScaleMultiplier = 1.15f;
        [SerializeField] private float pulseDuration = 0.35f;

        [Header("Optional Streak Badge Text")]
        [SerializeField] private TMP_Text streakBadgeText;
        [SerializeField] private bool hideBadgeAtBaseMultiplier = true;

        [Header("Designer Hooks")]
        [SerializeField] private UnityEvent onReelCompletedEffect;

        private Color baseGraphicColor = Color.white;
        private bool hasCachedColor;
        private Vector3 basePunchScale = Vector3.one;
        private bool hasCachedScale;
        private Coroutine pulseCoroutine;
        private bool subscribed;

        private void Awake()
        {
            if (reelsManager == null)
                reelsManager = FindFirstObjectByType<ReelsManager>();

            CacheVisualDefaults();
        }

        private void CacheVisualDefaults()
        {
            if (pulseTargetGraphic != null && !hasCachedColor)
            {
                baseGraphicColor = pulseTargetGraphic.color;
                hasCachedColor = true;
            }

            if (punchTarget != null && !hasCachedScale)
            {
                basePunchScale = punchTarget.localScale;
                hasCachedScale = true;
            }
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshStreakBadge(
                reelsManager != null ? reelsManager.CurrentStreakCount : 0,
                reelsManager != null ? reelsManager.StreakXpMultiplier : 1.0f);
        }

        private void OnDisable()
        {
            Unsubscribe();
            RestoreVisualDefaults();
        }

        private void Subscribe()
        {
            if (reelsManager == null || subscribed)
                return;

            reelsManager.OnReelCompleted += HandleReelCompleted;
            reelsManager.OnStreakChanged += HandleStreakChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (reelsManager == null || !subscribed)
                return;

            reelsManager.OnReelCompleted -= HandleReelCompleted;
            reelsManager.OnStreakChanged -= HandleStreakChanged;
            subscribed = false;
        }

        private void HandleReelCompleted(bool withoutInterruption)
        {
            int streakCount = reelsManager != null ? reelsManager.CurrentStreakCount : 0;
            PlayCompletionChime(streakCount);
            TriggerVisualPulse(streakCount > 0);
            onReelCompletedEffect?.Invoke();
        }

        private void HandleStreakChanged(int streakCount, float multiplier)
        {
            RefreshStreakBadge(streakCount, multiplier);
        }

        private void PlayCompletionChime(int streakCount)
        {
            if (chimeAudioSource == null || completionChimeClip == null)
                return;

            float pitch = Mathf.Min(maxChimePitch, baseChimePitch + streakCount * pitchStepPerStreak);
            chimeAudioSource.pitch = pitch;
            chimeAudioSource.PlayOneShot(completionChimeClip, chimeVolume);
        }

        private void TriggerVisualPulse(bool isStreakActive)
        {
            if (pulseTargetGraphic == null && punchTarget == null)
                return;

            CacheVisualDefaults();

            if (pulseCoroutine != null)
                StopCoroutine(pulseCoroutine);

            pulseCoroutine = StartCoroutine(PulseRoutine(isStreakActive ? streakPulseColor : normalPulseColor));
        }

        private IEnumerator PulseRoutine(Color flashColor)
        {
            float duration = Mathf.Max(0.05f, pulseDuration);
            float elapsed = 0f;

            Vector3 peakScale = hasCachedScale ? basePunchScale * punchScaleMultiplier : Vector3.one;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (pulseTargetGraphic != null && hasCachedColor)
                {
                    pulseTargetGraphic.color = Color.Lerp(flashColor, baseGraphicColor, t);
                }

                if (punchTarget != null && hasCachedScale)
                {
                    punchTarget.localScale = Vector3.Lerp(peakScale, basePunchScale, t);
                }

                yield return null;
            }

            RestoreVisualDefaults();
            pulseCoroutine = null;
        }

        private void RestoreVisualDefaults()
        {
            if (pulseCoroutine != null)
            {
                StopCoroutine(pulseCoroutine);
                pulseCoroutine = null;
            }

            if (pulseTargetGraphic != null && hasCachedColor)
                pulseTargetGraphic.color = baseGraphicColor;

            if (punchTarget != null && hasCachedScale)
                punchTarget.localScale = basePunchScale;
        }

        private void RefreshStreakBadge(int streakCount, float multiplier)
        {
            if (streakBadgeText == null)
                return;

            if (hideBadgeAtBaseMultiplier && streakCount <= 0)
            {
                if (streakBadgeText.gameObject.activeSelf)
                    streakBadgeText.gameObject.SetActive(false);
                return;
            }

            if (!streakBadgeText.gameObject.activeSelf)
                streakBadgeText.gameObject.SetActive(true);

            streakBadgeText.text = $"x{multiplier:0.##}";
        }
    }
}
