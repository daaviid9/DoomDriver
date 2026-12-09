using System.Collections;
using TMPro;
using UnityEngine;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Displays a brief pop-and-fade popup whenever the Doomscroll Streak increases.
    /// Adheres to SoC: handles only streak popup UI presentation driven by ReelsManager events.
    /// </summary>
    public class StreakPopupUI : MonoBehaviour
    {
        [Header("Source")]
        [SerializeField] private ReelsManager reelsManager;

        [Header("UI Target")]
        [SerializeField] private TMP_Text popupText;
        [SerializeField] private string textFormat = "x{0:0.##}!";
        [SerializeField] private bool showXpOnCompletion = true;

        [Header("Popup Animation")]
        [SerializeField, Min(0.02f)] private float popInDuration = 0.14f;
        [SerializeField, Min(0f)] private float holdDuration = 0.45f;
        [SerializeField, Min(0.02f)] private float fadeOutDuration = 0.25f;
        [SerializeField] private float startScale = 0.5f;
        [SerializeField] private float peakScale = 1.3f;
        [SerializeField] private float endScale = 0.85f;
        [SerializeField] private float floatDistance = 24f;

        private RectTransform targetRect;
        private Vector2 baseAnchoredPos;
        private Vector3 baseScale = Vector3.one;
        private Color baseColor = Color.white;
        private bool hasCachedDefaults;
        private bool subscribed;
        private Coroutine popupCoroutine;

        public float TotalDuration => Mathf.Max(0.02f, popInDuration) + Mathf.Max(0f, holdDuration) + Mathf.Max(0.02f, fadeOutDuration);
        public TMP_Text PopupText => popupText;

        private void Awake()
        {
            if (reelsManager == null)
                reelsManager = FindFirstObjectByType<ReelsManager>();

            if (popupText == null)
                popupText = GetComponent<TMP_Text>();

            CacheDefaults();
        }

        private void CacheDefaults()
        {
            if (popupText == null || hasCachedDefaults)
                return;

            targetRect = popupText.rectTransform;
            baseAnchoredPos = targetRect.anchoredPosition;
            baseScale = targetRect.localScale;
            baseColor = popupText.color;
            hasCachedDefaults = true;
        }

        private void OnEnable()
        {
            Subscribe();
            HideImmediate();
        }

        private void OnDisable()
        {
            Unsubscribe();
            HideImmediate();
        }

        private void Subscribe()
        {
            if (reelsManager == null || subscribed)
                return;

            reelsManager.OnStreakChanged += HandleStreakChanged;
            reelsManager.OnReelCompletedDetailed += HandleReelCompletedDetailed;
            reelsManager.OnSessionReset += HideImmediate;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (reelsManager == null || !subscribed)
                return;

            reelsManager.OnStreakChanged -= HandleStreakChanged;
            reelsManager.OnReelCompletedDetailed -= HandleReelCompletedDetailed;
            reelsManager.OnSessionReset -= HideImmediate;
            subscribed = false;
        }

        private void HandleStreakChanged(int streakCount, float multiplier)
        {
            if (popupText == null || showXpOnCompletion)
                return;

            if (streakCount <= 0)
            {
                HideImmediate();
                return;
            }

            PreviewPopup(multiplier);
        }

        private void HandleReelCompletedDetailed(ReelCompletionResult result)
        {
            if (popupText == null || !showXpOnCompletion)
                return;

            string msg = result.StreakMultiplier > 1.01f
                ? $"+{result.FinalXp:0} XP (x{result.StreakMultiplier:0.##}!)"
                : $"+{result.FinalXp:0} XP";

            ShowCustomPopup(msg);
        }

        private void ShowCustomPopup(string message)
        {
            if (popupText == null)
                return;

            CacheDefaults();
            popupText.text = message;

            if (popupCoroutine != null)
                StopCoroutine(popupCoroutine);

            popupCoroutine = StartCoroutine(PopupRoutine());
        }

        [ContextMenu("Preview Popup (x1.5!)")]
        public void PreviewPopupDefault() => PreviewPopup(1.5f);

        /// <summary>
        /// Triggers the pop-and-fade animation in Play Mode with the given multiplier.
        /// </summary>
        public void PreviewPopup(float multiplier)
        {
            if (popupText == null)
                return;

            CacheDefaults();
            popupText.text = string.Format(textFormat, multiplier);

            if (popupCoroutine != null)
                StopCoroutine(popupCoroutine);

            popupCoroutine = StartCoroutine(PopupRoutine());
        }

        /// <summary>
        /// Samples the popup animation at an explicit elapsed time (used by EditMode preview).
        /// </summary>
        public void SampleAnimationAt(float elapsed, float multiplier)
        {
            if (popupText == null)
                return;

            CacheDefaults();
            popupText.text = string.Format(textFormat, multiplier);
            SetVisible(true);

            EvaluateAnimation(elapsed, out float offsetY, out float scale, out float alpha);
            ApplyTransformAndAlpha(offsetY, scale, alpha);
        }

        /// <summary>
        /// Restores transform/color to cached defaults after an EditMode preview.
        /// </summary>
        public void RestorePreviewDefaults(bool visible)
        {
            if (hasCachedDefaults)
            {
                targetRect.anchoredPosition = baseAnchoredPos;
                targetRect.localScale = baseScale;
                popupText.color = baseColor;
            }

            if (!Application.isPlaying)
                hasCachedDefaults = false;

            SetVisible(visible);
        }

        private IEnumerator PopupRoutine()
        {
            SetVisible(true);
            float total = TotalDuration;
            float elapsed = 0f;

            while (elapsed < total)
            {
                EvaluateAnimation(elapsed, out float offsetY, out float scale, out float alpha);
                ApplyTransformAndAlpha(offsetY, scale, alpha);
                elapsed += Time.deltaTime;
                yield return null;
            }

            popupCoroutine = null;
            HideImmediate();
        }

        private void EvaluateAnimation(float elapsed, out float offsetY, out float scale, out float alpha)
        {
            float safePop = Mathf.Max(0.02f, popInDuration);
            float safeHold = Mathf.Max(0f, holdDuration);
            float safeFade = Mathf.Max(0.02f, fadeOutDuration);

            if (elapsed < safePop)
            {
                float t = Mathf.Clamp01(elapsed / safePop);
                float halfPop = safePop * 0.5f;
                scale = elapsed <= halfPop
                    ? Mathf.Lerp(startScale, peakScale, Mathf.Clamp01(elapsed / Mathf.Max(0.001f, halfPop)))
                    : Mathf.Lerp(peakScale, 1f, Mathf.Clamp01((elapsed - halfPop) / Mathf.Max(0.001f, halfPop)));
                offsetY = Mathf.Lerp(0f, floatDistance * 0.25f, t);
                alpha = 1f;
                return;
            }

            float afterPop = elapsed - safePop;
            if (afterPop < safeHold)
            {
                float t = safeHold > 0f ? Mathf.Clamp01(afterPop / safeHold) : 1f;
                offsetY = Mathf.Lerp(floatDistance * 0.25f, floatDistance * 0.65f, t);
                scale = 1f;
                alpha = 1f;
                return;
            }

            float fadeElapsed = afterPop - safeHold;
            float fadeT = Mathf.Clamp01(fadeElapsed / safeFade);
            offsetY = Mathf.Lerp(floatDistance * 0.65f, floatDistance, fadeT);
            scale = Mathf.Lerp(1f, endScale, fadeT);
            alpha = 1f - fadeT;
        }

        private void ApplyTransformAndAlpha(float offsetY, float scaleMultiplier, float alphaMultiplier)
        {
            if (!hasCachedDefaults)
                return;

            targetRect.anchoredPosition = baseAnchoredPos + Vector2.up * offsetY;
            targetRect.localScale = baseScale * scaleMultiplier;

            Color c = baseColor;
            c.a = baseColor.a * Mathf.Clamp01(alphaMultiplier);
            popupText.color = c;
        }

        private void HideImmediate()
        {
            if (popupCoroutine != null)
            {
                StopCoroutine(popupCoroutine);
                popupCoroutine = null;
            }

            if (hasCachedDefaults)
            {
                targetRect.anchoredPosition = baseAnchoredPos;
                targetRect.localScale = baseScale;
                popupText.color = baseColor;
            }

            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (popupText == null)
                return;

            // Never deactivate our own GameObject or we would unsubscribe events.
            if (popupText.gameObject == gameObject)
                popupText.enabled = visible;
            else if (popupText.gameObject.activeSelf != visible)
                popupText.gameObject.SetActive(visible);
        }
    }
}
