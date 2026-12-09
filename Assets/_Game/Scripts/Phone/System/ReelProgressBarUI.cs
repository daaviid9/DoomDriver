using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Displays normalized reel completion progress [0..1] by listening to ReelsManager events.
    /// Supports either a Filled Image, a Slider, or both, with zero per-frame allocations.
    /// </summary>
    public class ReelProgressBarUI : MonoBehaviour
    {
        [Header("Sources")]
        [SerializeField] private ReelsManager reelsManager;

        [Header("UI Targets (assign at least one)")]
        [SerializeField] private Image fillImage;
        [SerializeField] private Slider progressSlider;

        [Header("Risk/Reward Visuals (Optional)")]
        [Tooltip("Optional badge text showing clip length & XP tier (e.g. '8s • x1.25 XP').")]
        [SerializeField] private TMP_Text tierBadgeText;
        [SerializeField] private Color standardFillColor = new Color(0.20f, 0.83f, 0.60f, 1f);
        [SerializeField] private Color boostedFillColor = new Color(0.98f, 0.75f, 0.14f, 1f);

        [Header("Visibility (Optional)")]
        [Tooltip("Optional root object to toggle visibility. Leave null to keep always active.")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private bool showOnlyDuringDelivery = true;
        [SerializeField] private bool showOnlyWhileScrolling = false;

        private bool subscribed;

        private void Awake()
        {
            if (reelsManager == null)
                reelsManager = FindFirstObjectByType<ReelsManager>();

            if (fillImage == null)
                fillImage = GetComponent<Image>();

            if (progressSlider == null)
                progressSlider = GetComponent<Slider>();

            if (visualRoot == gameObject)
            {
                Debug.LogWarning("[ReelProgressBarUI] 'visualRoot' cannot be the same GameObject as ReelProgressBarUI (it would unsubscribe events when hidden). Assign a child object instead.");
                visualRoot = null;
            }
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshAll();
        }

        private void Start()
        {
            // Retry subscription in case GameManager initialized after OnEnable.
            Subscribe();
            RefreshAll();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (reelsManager != null && !subscribed)
            {
                reelsManager.OnReelProgressChanged += HandleProgressChanged;
                reelsManager.OnPlaybackActiveChanged += HandlePlaybackActiveChanged;
                reelsManager.OnClipChanged += HandleClipChanged;
                subscribed = true;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            }
        }

        private void Unsubscribe()
        {
            if (reelsManager != null && subscribed)
            {
                reelsManager.OnReelProgressChanged -= HandleProgressChanged;
                reelsManager.OnPlaybackActiveChanged -= HandlePlaybackActiveChanged;
                reelsManager.OnClipChanged -= HandleClipChanged;
                subscribed = false;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            }
        }

        private void RefreshAll()
        {
            HandleProgressChanged(reelsManager != null ? reelsManager.NormalizedReelProgress : 0f);
            RefreshTierVisuals();
            UpdateVisibility();
        }

        private void HandleClipChanged(ReelDefinition _)
        {
            RefreshTierVisuals();
        }

        private void RefreshTierVisuals()
        {
            if (reelsManager == null)
                return;

            float duration = reelsManager.ReelDuration;
            float tierMult = reelsManager.CurrentLengthTierMultiplier;
            bool isBoosted = tierMult > 1.01f;

            if (fillImage != null)
            {
                fillImage.color = isBoosted ? boostedFillColor : standardFillColor;
            }

            if (tierBadgeText != null)
            {
                int secs = Mathf.RoundToInt(duration);
                tierBadgeText.text = isBoosted
                    ? $"{secs}s • x{tierMult:0.##} XP"
                    : $"{secs}s";
            }
        }

        private void HandleProgressChanged(float normalizedProgress)
        {
            float clamped = Mathf.Clamp01(normalizedProgress);

            if (fillImage != null)
                fillImage.fillAmount = clamped;

            if (progressSlider != null)
                progressSlider.normalizedValue = clamped;
        }

        private void HandlePlaybackActiveChanged(bool _)
        {
            UpdateVisibility();
        }

        private void HandleGameStateChanged(GameState _)
        {
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            if (visualRoot == null)
                return;

            bool visible = true;

            if (showOnlyDuringDelivery && GameManager.Instance != null)
            {
                visible &= GameManager.Instance.CurrentState == GameState.DeliveryActive;
            }

            if (showOnlyWhileScrolling && reelsManager != null)
            {
                visible &= reelsManager.IsPlaybackActive;
            }

            if (visualRoot.activeSelf != visible)
                visualRoot.SetActive(visible);
        }
    }
}
