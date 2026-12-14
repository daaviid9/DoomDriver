using DoomDriver.Phone;
using DoomDriver.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DoomDriver.UI
{
    /// <summary>
    /// Compact corner GPS HUD unlocked by the Peripheral GPS roguelike perk.
    /// Appears only during active deliveries while the player is holding up the phone.
    /// Zero per-frame string allocations: updates distance TMP_Text only when integer meters change.
    /// </summary>
    public sealed class PeripheralGpsHUD : MonoBehaviour
    {
        [Header("Scene Sources (Optional - Auto-Resolved)")]
        [SerializeField] private DashboardNavigationSource navigationSource;
        [SerializeField] private PhoneSystem phoneSystem;
        [SerializeField] private ReelsManager reelsManager;

        [Header("UI Elements (Optional - Auto-Built on Canvas if Empty)")]
        [SerializeField] private GameObject container;
        [SerializeField] private RectTransform arrowRect;
        [SerializeField] private Image arrowImage;
        [SerializeField] private TMP_Text distanceText;
        [SerializeField] private TMP_Text statusText;

        [Header("Colors")]
        [SerializeField] private Color normalColor = new Color(0.87f, 0.94f, 0.86f, 1f);
        [SerializeField] private Color recalculatingColor = new Color(1f, 0.55f, 0.12f, 1f);
        [SerializeField] private Color panelColor = new Color(0.06f, 0.08f, 0.12f, 0.84f);

        private Texture2D runtimeArrowTex;
        private Sprite runtimeArrowSprite;
        private bool subscribed;
        private bool isPhoneRaised;
        private int lastDisplayedMeters = int.MinValue;
        private DashboardNavigationSource.NavigationState lastNavState = (DashboardNavigationSource.NavigationState)(-1);
        private DashboardNavigationSource.Maneuver lastDirection = (DashboardNavigationSource.Maneuver)(-1);

        private void Awake()
        {
            ResolveSources();
            EnsureHudElementsExist();
            SetVisible(false);
        }

        private void OnEnable()
        {
            ResolveSources();
            Subscribe();
            Refresh();
        }

        private void Start()
        {
            ResolveSources();
            Subscribe();
            SyncInitialPhoneState();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (runtimeArrowSprite != null) Destroy(runtimeArrowSprite);
            if (runtimeArrowTex != null) Destroy(runtimeArrowTex);
        }

        private void ResolveSources()
        {
            if (navigationSource == null) navigationSource = FindFirstObjectByType<DashboardNavigationSource>();
            if (phoneSystem == null) phoneSystem = FindFirstObjectByType<PhoneSystem>();
            if (reelsManager == null) reelsManager = FindFirstObjectByType<ReelsManager>();
        }

        private void Subscribe()
        {
            if (subscribed) return;

            if (navigationSource != null)
            {
                navigationSource.Changed += Refresh;
            }

            if (phoneSystem != null)
            {
                phoneSystem.OnScrollingStateChanged += HandlePhoneScrollingChanged;
            }
            else if (reelsManager != null)
            {
                reelsManager.OnPlaybackActiveChanged += HandlePhoneScrollingChanged;
            }

            if (RunProgressionManager.Instance != null)
            {
                RunProgressionManager.Instance.OnPerksChanged += Refresh;
                RunProgressionManager.Instance.OnProgressionReset += Refresh;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            }

            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;

            if (navigationSource != null)
            {
                navigationSource.Changed -= Refresh;
            }

            if (phoneSystem != null)
            {
                phoneSystem.OnScrollingStateChanged -= HandlePhoneScrollingChanged;
            }

            if (reelsManager != null)
            {
                reelsManager.OnPlaybackActiveChanged -= HandlePhoneScrollingChanged;
            }

            if (RunProgressionManager.Instance != null)
            {
                RunProgressionManager.Instance.OnPerksChanged -= Refresh;
                RunProgressionManager.Instance.OnProgressionReset -= Refresh;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            }

            subscribed = false;
        }

        private void SyncInitialPhoneState()
        {
            if (phoneSystem != null)
            {
                isPhoneRaised = phoneSystem.IsScrolling;
            }
            else if (reelsManager != null)
            {
                isPhoneRaised = reelsManager.IsPlaybackActive;
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.DeliveryActive)
            {
                isPhoneRaised = false;
            }
            Refresh();
        }

        private void HandlePhoneScrollingChanged(bool scrolling)
        {
            isPhoneRaised = scrolling;
            Refresh();
        }

        public void Refresh()
        {
            bool isDriving = GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryActive;
            bool hasPerk = RunProgressionManager.Instance != null && RunProgressionManager.Instance.HasPerk(RoguelikePerkType.PeripheralGps);
            bool shouldShow = isDriving && isPhoneRaised && hasPerk;

            SetVisible(shouldShow);
            if (!shouldShow || navigationSource == null) return;

            var navState = navigationSource.State;
            var direction = navigationSource.Direction;
            bool navigating = navState == DashboardNavigationSource.NavigationState.Navigating;
            bool recalculating = navState == DashboardNavigationSource.NavigationState.Recalculating;

            if (arrowRect != null)
            {
                bool showArrow = navigating;
                if (arrowRect.gameObject.activeSelf != showArrow)
                {
                    arrowRect.gameObject.SetActive(showArrow);
                }

                if (navigating && direction != lastDirection)
                {
                    float angle = direction switch
                    {
                        DashboardNavigationSource.Maneuver.Left => 90f,
                        DashboardNavigationSource.Maneuver.Right => -90f,
                        DashboardNavigationSource.Maneuver.ForkLeft => 45f,
                        DashboardNavigationSource.Maneuver.ForkRight => -45f,
                        _ => 0f
                    };
                    arrowRect.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }

            if (arrowImage != null && navState != lastNavState)
            {
                arrowImage.color = recalculating ? recalculatingColor : normalColor;
            }

            int meters = navigating ? Mathf.CeilToInt(navigationSource.RemainingMeters) : -1;
            if (distanceText != null && meters != lastDisplayedMeters)
            {
                if (navigating)
                {
                    distanceText.SetText("{0} m", meters);
                }
                else
                {
                    distanceText.text = "--";
                }
                lastDisplayedMeters = meters;
            }

            if (statusText != null && (navState != lastNavState || direction != lastDirection))
            {
                string label = recalculating
                    ? "RECALCULATING"
                    : !navigating
                        ? "GPS READY"
                        : direction switch
                        {
                            DashboardNavigationSource.Maneuver.Left => "LEFT",
                            DashboardNavigationSource.Maneuver.Right => "RIGHT",
                            DashboardNavigationSource.Maneuver.ForkLeft => "FORK L",
                            DashboardNavigationSource.Maneuver.ForkRight => "FORK R",
                            DashboardNavigationSource.Maneuver.Destination => "DEST",
                            _ => "STRAIGHT"
                        };
                statusText.text = label;
                statusText.color = recalculating ? recalculatingColor : normalColor;
            }

            lastNavState = navState;
            lastDirection = direction;
        }

        private void SetVisible(bool visible)
        {
            if (container != null && container.activeSelf != visible)
            {
                container.SetActive(visible);
            }
        }

        private void EnsureHudElementsExist()
        {
            if (container != null && arrowRect != null && distanceText != null && statusText != null)
                return;

            TMP_FontAsset hudFont = ResolveHudFont();

            GameObject rootObj = new GameObject("PeripheralGpsHUD_Root", typeof(RectTransform), typeof(Image));
            rootObj.transform.SetParent(transform, false);
            RectTransform rootRt = rootObj.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(0f, 0f);
            rootRt.pivot = new Vector2(0f, 0f);
            rootRt.anchoredPosition = new Vector2(24f, 24f);
            rootRt.sizeDelta = new Vector2(184f, 76f);

            Image bg = rootObj.GetComponent<Image>();
            bg.color = panelColor;
            bg.raycastTarget = false;
            container = rootObj;

            // Arrow container on the left
            GameObject arrowObj = new GameObject("DirectionArrow", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(rootObj.transform, false);
            arrowRect = arrowObj.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0f, 0.5f);
            arrowRect.anchorMax = new Vector2(0f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(36f, 0f);
            arrowRect.sizeDelta = new Vector2(40f, 40f);

            arrowImage = arrowObj.GetComponent<Image>();
            arrowImage.sprite = CreateArrowSprite();
            arrowImage.color = normalColor;
            arrowImage.raycastTarget = false;

            // Distance meters (top-right inside card)
            distanceText = CreateText("DistanceText", rootObj.transform, hudFont, 24f, TextAlignmentOptions.Left, Color.white);
            RectTransform distRt = distanceText.rectTransform;
            distRt.anchorMin = new Vector2(0f, 0.45f);
            distRt.anchorMax = new Vector2(1f, 1f);
            distRt.offsetMin = new Vector2(68f, 0f);
            distRt.offsetMax = new Vector2(-10f, -6f);
            distanceText.text = "--";

            // Maneuver label (bottom-right inside card)
            statusText = CreateText("StatusText", rootObj.transform, hudFont, 14f, TextAlignmentOptions.Left, normalColor);
            RectTransform statusRt = statusText.rectTransform;
            statusRt.anchorMin = new Vector2(0f, 0f);
            statusRt.anchorMax = new Vector2(1f, 0.45f);
            statusRt.offsetMin = new Vector2(68f, 6f);
            statusRt.offsetMax = new Vector2(-10f, 0f);
            statusText.text = "GPS READY";
        }

        private TMP_FontAsset ResolveHudFont()
        {
            TMP_Text existing = GetComponentInChildren<TMP_Text>(true);
            return existing != null ? existing.font : TMP_Settings.defaultFontAsset;
        }

        private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, float size, TextAlignmentOptions alignment, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Sprite CreateArrowSprite()
        {
            const int size = 32;
            runtimeArrowTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PeripheralGpsArrowTex",
                filterMode = FilterMode.Bilinear
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 white = new Color32(255, 255, 255, 255);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool insideStem = y >= 4 && y <= 18 && x >= 12 && x <= 19;
                    bool insideHead = y >= 16 && y <= 28 && Mathf.Abs(x - 15.5f) <= (28 - y) * 0.9f;
                    pixels[y * size + x] = (insideStem || insideHead) ? white : clear;
                }
            }

            runtimeArrowTex.SetPixels32(pixels);
            runtimeArrowTex.Apply();
            runtimeArrowSprite = Sprite.Create(runtimeArrowTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return runtimeArrowSprite;
        }
    }
}

