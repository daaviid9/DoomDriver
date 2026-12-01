using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using DoomDriver.Economy;

namespace DoomDriver.Phone
{
    public enum PhoneScreen
    {
        Home,
        CourierApp,
        ShopApp,
        BillsApp,
        DoomTok
    }

    /// <summary>
    /// Central manager for the in-game smartphone operating system ("DoomOS").
    /// Controls screen transitions between Home Screen and installed Apps (Courier, Shop, Bills),
    /// updates the status bar clock, and injects active navigation contexts into PhoneInputNavigator.
    /// </summary>
    public class PhoneOSController : MonoBehaviour
    {
        public static PhoneOSController Instance { get; private set; }

        [Header("Screens & Panels")]
        [Tooltip("Root panel of the Home Screen (contains app icons)")]
        [SerializeField] private GameObject homeScreenPanel;

        [Tooltip("Root panel of the Courier app (order cards)")]
        [SerializeField] private GameObject courierAppPanel;

        [Tooltip("Root panel of the Courier Upgrade Shop")]
        [SerializeField] private GameObject shopAppPanel;

        [Tooltip("Root panel of the Bills & Living Expenses app")]
        [SerializeField] private GameObject billsAppPanel;

        [Header("Status Bar")]
        [Tooltip("Text component displaying the current digital time")]
        [SerializeField] private TMP_Text clockText;

        [Header("Core Dependencies")]
        [Tooltip("Reference to the PhoneInputNavigator. If null, resolved automatically.")]
        [SerializeField] private PhoneInputNavigator navigator;

        [Tooltip("Reference to CourierAppUI on the Courier panel.")]
        [SerializeField] private CourierAppUI courierAppUI;

        [Tooltip("The root World Space Canvas for the phone OS")]
        [SerializeField] private Canvas osCanvas;

        [Tooltip("Persistent bottom back button (←) shown when inside an app")]
        [SerializeField] private UnityEngine.UI.Button bottomBackButton;

        [Header("Audio & Effects (Optional)")]
        [Tooltip("Audio source for phone click / tap sounds")]
        [SerializeField] private AudioSource phoneAudioSource;

        [Tooltip("Sound played when opening an app")]
        [SerializeField] private AudioClip openAppClip;

        [Tooltip("Sound played when pressing back to home")]
        [SerializeField] private AudioClip backHomeClip;

        /// <summary>
        /// Event fired whenever the active phone screen changes.
        /// </summary>
        public event System.Action<PhoneScreen> OnScreenChanged;

        public PhoneScreen CurrentScreen { get; private set; } = PhoneScreen.Home;

        private int lastSelectedHomeIndex = 0;
        private Coroutine hideOSCoroutine;

        // Cached canvas state for fullscreen toggle (e.g., BillsApp)
        private bool hasCachedCanvasState = false;
        private RenderMode originalRenderMode;
        private Camera originalWorldCamera;
        private float originalPlaneDistance;
        private int originalSortingOrder;
        private Vector3 originalLocalPos;
        private Quaternion originalLocalRot;
        private Vector3 originalLocalScale;
        private Vector2 originalSizeDelta;
        private Vector2 originalAnchorMin;
        private Vector2 originalAnchorMax;
        private Vector2 originalPivot;
        private bool isFullscreen = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(this);
                return;
            }

            AutoResolveDependencies();
            CacheOriginalCanvasState();

            if (bottomBackButton != null)
            {
                bottomBackButton.onClick.RemoveListener(ReturnToHomeScreen);
                bottomBackButton.onClick.AddListener(ReturnToHomeScreen);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            SubscribeToEvents();
        }

        private void OnDisable()
        {
            UnsubscribeFromEvents();
        }

        private void Start()
        {
            SubscribeToEvents();

            // Set initial state: hide OS during active delivery, otherwise always show Home Screen
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryActive)
            {
                SetOSVisible(false);
            }
            else
            {
                SetOSVisible(true);
                OpenScreen(PhoneScreen.Home);
            }
        }

        private void Update()
        {
            UpdateClock();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            AutoResolveDependencies();
            CacheOriginalCanvasState();

            if (bottomBackButton != null)
            {
                bottomBackButton.onClick.RemoveListener(ReturnToHomeScreen);
                bottomBackButton.onClick.AddListener(ReturnToHomeScreen);
            }
        }
#endif

        private void AutoResolveDependencies()
        {
            if (osCanvas == null)
            {
                osCanvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>();
            }

            if (navigator == null)
            {
                navigator = GetComponent<PhoneInputNavigator>() ?? GetComponentInChildren<PhoneInputNavigator>(true);
            }

            if (courierAppUI == null)
            {
                courierAppUI = GetComponentInChildren<CourierAppUI>(true);
            }

            if (homeScreenPanel == null)
            {
                var t = transform.Find("HomeScreenPanel") ?? transform.Find("HomeScreen");
                if (t != null) homeScreenPanel = t.gameObject;
            }

            if (courierAppPanel == null)
            {
                var t = transform.Find("CourierAppPanel") ?? transform.Find("CourierApp") ?? transform.Find("CardsContainer");
                if (t != null) courierAppPanel = t.gameObject;
                else if (courierAppUI != null && courierAppUI.gameObject != this.gameObject)
                {
                    courierAppPanel = courierAppUI.gameObject;
                }
            }

            if (shopAppPanel == null)
            {
                var t = transform.Find("ShopAppPanel") ?? transform.Find("ShopApp");
                if (t != null) shopAppPanel = t.gameObject;
            }

            if (billsAppPanel == null)
            {
                var t = transform.Find("BillsAppPanel") ?? transform.Find("BillsApp") ?? transform.Find("BillsScreenPanel");
                if (t != null) billsAppPanel = t.gameObject;
            }

            if (clockText == null)
            {
                var t = transform.Find("StatusBar/TimeText") ?? transform.Find("StatusBar/ClockText") ?? transform.Find("StatusBar/Clock") ?? transform.Find("TimeText") ?? transform.Find("ClockText");
                if (t != null) clockText = t.GetComponent<TMP_Text>();
                else
                {
                    var statusBar = transform.Find("StatusBar");
                    if (statusBar != null) clockText = statusBar.GetComponentInChildren<TMP_Text>();
                }
            }
        }

        private void SubscribeToEvents()
        {
            if (navigator != null)
            {
                navigator.OnBackRequested -= HandleBackRequested;
                navigator.OnBackRequested += HandleBackRequested;
            }

            if (courierAppUI != null)
            {
                courierAppUI.OnCardsPopulated -= HandleCourierCardsPopulated;
                courierAppUI.OnCardsPopulated += HandleCourierCardsPopulated;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDayBriefingStarted -= HandleDayBriefingStarted;
                GameManager.Instance.OnDayBriefingStarted += HandleDayBriefingStarted;

                GameManager.Instance.OnOrderSelectionStarted -= HandleOrderSelectionStarted;
                GameManager.Instance.OnOrderSelectionStarted += HandleOrderSelectionStarted;

                GameManager.Instance.OnDaySummaryStarted -= HandleDaySummaryStarted;
                GameManager.Instance.OnDaySummaryStarted += HandleDaySummaryStarted;

                GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
                GameManager.Instance.OnDeliveryStarted += HandleDeliveryStarted;
            }
        }

        private void UnsubscribeFromEvents()
        {
            if (navigator != null)
            {
                navigator.OnBackRequested -= HandleBackRequested;
            }

            if (courierAppUI != null)
            {
                courierAppUI.OnCardsPopulated -= HandleCourierCardsPopulated;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDayBriefingStarted -= HandleDayBriefingStarted;
                GameManager.Instance.OnOrderSelectionStarted -= HandleOrderSelectionStarted;
                GameManager.Instance.OnDaySummaryStarted -= HandleDaySummaryStarted;
                GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
            }
        }

        /// <summary>
        /// Switches to the specified application or screen.
        /// </summary>
        public void OpenScreen(PhoneScreen targetScreen)
        {
            if (CurrentScreen == PhoneScreen.Home && navigator != null && navigator.SelectedIndex >= 0)
            {
                lastSelectedHomeIndex = navigator.SelectedIndex;
            }

            // Automatically start shift when opening CourierApp during DayBriefing
            if (targetScreen == PhoneScreen.CourierApp && GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DayBriefing)
            {
                Debug.Log("<color=green>[PhoneOSController]</color> Opening Courier App during DayBriefing -> Starting Shift!");
                if (ShiftManager.Instance != null)
                {
                    ShiftManager.Instance.StartShift();
                }
                else
                {
                    GameManager.Instance.TransitionFromBriefingToShift();
                }
            }

            CurrentScreen = targetScreen;
            Debug.Log($"<color=cyan>[PhoneOSController]</color> Switching screen to: {targetScreen}");

            // Toggle panels
            if (homeScreenPanel != null) homeScreenPanel.SetActive(targetScreen == PhoneScreen.Home);
            if (courierAppPanel != null) courierAppPanel.SetActive(targetScreen == PhoneScreen.CourierApp);
            if (shopAppPanel != null) shopAppPanel.SetActive(targetScreen == PhoneScreen.ShopApp);
            if (billsAppPanel != null) billsAppPanel.SetActive(targetScreen == PhoneScreen.BillsApp);

            if (bottomBackButton != null)
            {
                bottomBackButton.gameObject.SetActive(targetScreen != PhoneScreen.Home);
            }

            // Fullscreen phone view when paying bills so it is large and easy to read
            SetFullscreenMode(targetScreen == PhoneScreen.BillsApp);

            // Configure navigation context based on the active screen
            switch (targetScreen)
            {
                case PhoneScreen.Home:
                    SetupHomeNavigation();
                    break;

                case PhoneScreen.CourierApp:
                    SetupCourierNavigation();
                    break;

                case PhoneScreen.ShopApp:
                    SetupShopNavigation();
                    break;

                case PhoneScreen.BillsApp:
                    SetupBillsNavigation();
                    break;
            }

            PlayAudio(openAppClip);
            OnScreenChanged?.Invoke(targetScreen);
        }

        /// <summary>
        /// Returns back to the Home Screen.
        /// </summary>
        public void ReturnToHomeScreen()
        {
            if (CurrentScreen == PhoneScreen.Home) return;

            Debug.Log("<color=#94A3B8>[PhoneOSController]</color> 🔙 Returning to Home Screen");
            PlayAudio(backHomeClip);
            OpenScreen(PhoneScreen.Home);
        }

        private void SetupHomeNavigation()
        {
            if (navigator == null || homeScreenPanel == null) return;

            var icons = homeScreenPanel.GetComponentsInChildren<AppIconView>(false);
            if (icons != null && icons.Length > 0)
            {
                // Pass columns: 2 for the 2x2 home screen apps grid
                navigator.SetNavigableItems(icons, lastSelectedHomeIndex, columns: 2);
            }
            else
            {
                navigator.ClearNavigableItems();
            }
        }

        private void SetupCourierNavigation()
        {
            if (navigator == null || courierAppUI == null) return;

            // Ensure offers are generated if OrderManager is empty
            if (OrderManager.Instance != null && (OrderManager.Instance.CurrentOffers == null || OrderManager.Instance.CurrentOffers.Count == 0))
            {
                OrderManager.Instance.GenerateOffers();
            }

            if (courierAppUI.CardViews != null && courierAppUI.CardViews.Count > 0)
            {
                navigator.SetNavigableItems(courierAppUI.CardViews, 0);
            }
            else
            {
                navigator.ClearNavigableItems();
            }
        }

        private void SetupShopNavigation()
        {
            if (navigator == null || shopAppPanel == null) return;

            var shopItems = shopAppPanel.GetComponentsInChildren<IPhoneNavigable>(false);
            if (shopItems != null && shopItems.Length > 0)
            {
                navigator.SetNavigableItems(shopItems, 0);
            }
            else
            {
                navigator.ClearNavigableItems();
            }
        }

        private void SetupBillsNavigation()
        {
            if (navigator == null || billsAppPanel == null) return;

            var billsUI = billsAppPanel.GetComponent<BillsAppUI>() ?? billsAppPanel.GetComponentInChildren<BillsAppUI>(true);
            if (billsUI != null)
            {
                billsUI.RefreshBillsUI();
            }

            var billItems = billsAppPanel.GetComponentsInChildren<IPhoneNavigable>(false);
            if (billItems != null && billItems.Length > 0)
            {
                navigator.SetNavigableItems(billItems, 0);
            }
            else
            {
                navigator.ClearNavigableItems();
            }
        }

        private void HandleBackRequested()
        {
            // If inside an app, back navigates to Home
            if (CurrentScreen != PhoneScreen.Home)
            {
                ReturnToHomeScreen();
            }
        }

        private void HandleCourierCardsPopulated(IReadOnlyList<OrderCardView> cards)
        {
            // If player is currently looking at CourierApp, refresh items
            if (CurrentScreen == PhoneScreen.CourierApp && navigator != null)
            {
                navigator.SetNavigableItems(cards, 0);
            }
        }

        private void HandleDayBriefingStarted()
        {
            CancelHideOSCoroutine();
            Debug.Log("<color=#38BDF8>[PhoneOSController]</color> 🌅 DayBriefing started -> Showing Phone Home Screen");
            SetOSVisible(true);
            OpenScreen(PhoneScreen.Home);
        }

        private void HandleOrderSelectionStarted()
        {
            CancelHideOSCoroutine();
            Debug.Log("<color=#34D399>[PhoneOSController]</color> 📋 OrderSelection started -> Showing Phone Home Screen");
            SetOSVisible(true);
            OpenScreen(PhoneScreen.Home);
        }

        private void HandleDaySummaryStarted()
        {
            CancelHideOSCoroutine();
            Debug.Log("<color=#A78BFA>[PhoneOSController]</color> 🌙 DaySummary started -> Showing Phone Home Screen");
            SetOSVisible(true);
            OpenScreen(PhoneScreen.Home);
        }

        private void HandleDeliveryStarted()
        {
            if (navigator != null)
            {
                navigator.ClearNavigableItems();
            }

            CancelHideOSCoroutine();
            hideOSCoroutine = StartCoroutine(HideOSAfterHandLowers(0.35f));
        }

        private System.Collections.IEnumerator HideOSAfterHandLowers(float delay)
        {
            yield return new WaitForSeconds(delay);
            SetOSVisible(false);
            hideOSCoroutine = null;
        }

        private void CancelHideOSCoroutine()
        {
            if (hideOSCoroutine != null)
            {
                StopCoroutine(hideOSCoroutine);
                hideOSCoroutine = null;
            }
        }

        public void SetOSVisible(bool visible)
        {
            if (osCanvas != null)
            {
                osCanvas.enabled = visible;
            }
        }

        private void CacheOriginalCanvasState()
        {
            if (bottomBackButton == null)
            {
                var t = transform.Find("BottomNavBar/BackButton") ?? transform.Find("BottomBackButton");
                if (t != null) bottomBackButton = t.GetComponent<UnityEngine.UI.Button>();
            }

            if (osCanvas != null && !hasCachedCanvasState)
            {
                originalRenderMode = osCanvas.renderMode;
                originalWorldCamera = osCanvas.worldCamera;
                originalPlaneDistance = osCanvas.planeDistance;
                originalSortingOrder = osCanvas.sortingOrder;
                var rt = osCanvas.GetComponent<RectTransform>();
                if (rt != null)
                {
                    originalLocalPos = rt.localPosition;
                    originalLocalRot = rt.localRotation;
                    originalLocalScale = rt.localScale;
                    originalSizeDelta = rt.sizeDelta;
                    originalAnchorMin = rt.anchorMin;
                    originalAnchorMax = rt.anchorMax;
                    originalPivot = rt.pivot;
                }
                hasCachedCanvasState = true;
            }
        }

        public void SetFullscreenMode(bool fullscreen)
        {
            if (osCanvas == null || isFullscreen == fullscreen) return;

            CacheOriginalCanvasState();
            isFullscreen = fullscreen;

            if (fullscreen)
            {
                osCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                osCanvas.sortingOrder = 100;
            }
            else if (hasCachedCanvasState)
            {
                osCanvas.renderMode = originalRenderMode;
                osCanvas.worldCamera = originalWorldCamera;
                osCanvas.planeDistance = originalPlaneDistance;
                osCanvas.sortingOrder = originalSortingOrder;
                var rt = osCanvas.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = originalAnchorMin;
                    rt.anchorMax = originalAnchorMax;
                    rt.pivot = originalPivot;
                    rt.sizeDelta = originalSizeDelta;
                    rt.localPosition = originalLocalPos;
                    rt.localRotation = originalLocalRot;
                    rt.localScale = originalLocalScale;
                }
            }
        }

        private void UpdateClock()
        {
            if (clockText != null)
            {
                var now = System.DateTime.Now;
                clockText.text = $"{now.Hour:D2}:{now.Minute:D2}";
            }
        }

        private void PlayAudio(AudioClip clip)
        {
            if (phoneAudioSource != null && clip != null)
            {
                phoneAudioSource.PlayOneShot(clip);
            }
        }
    }
}
