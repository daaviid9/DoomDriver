using System.Collections;
using System.Globalization;
using DoomDriver.NearMiss;
using TMPro;
using UnityEngine;

namespace DoomDriver.UI
{
    /// <summary>
    /// HUD feedback for near-misses: a punchy "+€0.50 CLOSE!" popup (tier-colored, with streak)
    /// and a short adrenaline camera shake. Presentation only; listens to NearMissTracker.OnNearMiss.
    /// </summary>
    public class NearMissPopupUI : MonoBehaviour
    {
        [Header("Source")]
        [SerializeField] private NearMissTracker tracker;

        [Header("UI Target")]
        [SerializeField] private TMP_Text popupText;

        [Header("Copy")]
        [SerializeField] private string closeLabel = "CLOSE CALL!";
        [SerializeField] private string razorLabel = "RAZOR!";
        [SerializeField] private string cappedSuffix = "MAX BONUS";
        [SerializeField] private Color closeColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private Color razorColor = new Color(1f, 0.3f, 0.45f);

        [Header("Animation")]
        [SerializeField, Min(0.02f)] private float popInDuration = 0.12f;
        [SerializeField, Min(0f)] private float holdDuration = 0.6f;
        [SerializeField, Min(0.02f)] private float fadeOutDuration = 0.3f;
        [SerializeField] private float peakScale = 1.35f;
        [SerializeField] private float floatDistance = 30f;

        [Header("Camera Shake")]
        [SerializeField] private float closeShakeMagnitude = 0.05f;
        [SerializeField] private float razorShakeMagnitude = 0.1f;
        [SerializeField, Min(0f)] private float shakeDuration = 0.12f;

        private RectTransform popupRect;
        private Vector2 baseAnchoredPosition;
        private Vector3 baseScale = Vector3.one;
        private Coroutine popupRoutine;

        private void Awake()
        {
            if (tracker == null) tracker = FindFirstObjectByType<NearMissTracker>();
            if (popupText == null) popupText = GetComponent<TMP_Text>();

            if (popupText != null)
            {
                popupRect = popupText.rectTransform;
                baseAnchoredPosition = popupRect.anchoredPosition;
                baseScale = popupRect.localScale;
            }

            SetVisible(false);
        }

        private void OnEnable()
        {
            if (tracker != null) tracker.OnNearMiss += HandleNearMiss;
            if (GameManager.Instance != null) GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            if (tracker != null) tracker.OnNearMiss -= HandleNearMiss;
            if (GameManager.Instance != null) GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            HideImmediate();
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.DeliveryActive) HideImmediate();
        }

        private void HandleNearMiss(NearMissAward award, ObstacleType type)
        {
            bool isRazor = award.Tier == NearMissTier.Razor;

            if (CameraShake.Instance != null)
            {
                CameraShake.Instance.Shake(shakeDuration, isRazor ? razorShakeMagnitude : closeShakeMagnitude);
            }

            if (popupText == null) return;

            popupText.text = BuildMessage(award, isRazor);
            popupText.color = isRazor ? razorColor : closeColor;

            if (popupRoutine != null) StopCoroutine(popupRoutine);
            popupRoutine = StartCoroutine(PopupRoutine());
        }

        private string BuildMessage(NearMissAward award, bool isRazor)
        {
            string label = isRazor ? razorLabel : closeLabel;
            string streak = award.Streak > 1 ? $" x{award.Streak}" : string.Empty;

            if (award.Bonus <= 0m) return $"{label}{streak}\n<size=60%>{cappedSuffix}</size>";

            string amount = award.Bonus.ToString("F2", CultureInfo.InvariantCulture);
            return $"+€{amount} {label}{streak}";
        }

        private IEnumerator PopupRoutine()
        {
            SetVisible(true);
            float total = popInDuration + holdDuration + fadeOutDuration;
            float elapsed = 0f;
            Color color = popupText.color;

            while (elapsed < total)
            {
                float scale = elapsed < popInDuration
                    ? Mathf.Lerp(peakScale, 1f, elapsed / popInDuration)
                    : 1f;
                float fadeT = Mathf.Clamp01((elapsed - popInDuration - holdDuration) / fadeOutDuration);

                popupRect.localScale = baseScale * scale;
                popupRect.anchoredPosition = baseAnchoredPosition + Vector2.up * (floatDistance * (elapsed / total));
                color.a = 1f - fadeT;
                popupText.color = color;

                elapsed += Time.deltaTime;
                yield return null;
            }

            popupRoutine = null;
            HideImmediate();
        }

        private void HideImmediate()
        {
            if (popupRoutine != null)
            {
                StopCoroutine(popupRoutine);
                popupRoutine = null;
            }

            if (popupRect != null)
            {
                popupRect.anchoredPosition = baseAnchoredPosition;
                popupRect.localScale = baseScale;
            }

            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (popupText != null && popupText.enabled != visible) popupText.enabled = visible;
        }
    }
}
