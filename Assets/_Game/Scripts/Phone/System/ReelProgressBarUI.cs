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
            UpdateVisibility();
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
