using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DoomDriver.Progression;

namespace DoomDriver.UI
{
    /// <summary>
    /// Zero-allocation driving HUD displaying current Run Level, animated XP progress bar,
    /// and active Doomscroll Streak multiplier badge (e.g. "STREAK x1.5!").
    /// Subscribes to RunProgressionManager.OnXpChanged and ReelsManager.OnStreakChanged.
    /// Only allocates/updates TMP_Text when integer display values actually change.
    /// Auto-builds clean HUD elements matching the existing Canvas font if Inspector references are empty.
    /// </summary>
    public class RunProgressionHUD : MonoBehaviour
    {
        [Header("Container")]
        [Tooltip("Root GameObject toggled active during DeliveryActive.")]
        [SerializeField] private GameObject hudContainer;

        [Header("Level & XP Bar")]
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text xpValueText;
        [SerializeField] private Image xpBarFill;
        [SerializeField] private RectTransform levelContainerRect;

        [Header("Doomscroll Streak Badge")]
        [SerializeField] private GameObject streakBadgeObject;
        [SerializeField] private TMP_Text streakText;
        [SerializeField] private Image streakBackground;
        [SerializeField] private RectTransform streakBadgeRect;

        [Header("Juice & Animation Settings")]
        [Tooltip("Speed at which the XP bar fill tweens smoothly toward target progress.")]
        [SerializeField] private float fillTweenSpeed = 7f;
        [Tooltip("Scale overshoot on the Level badge when leveling up.")]
        [SerializeField] private float levelUpPopScale = 1.32f;
        [Tooltip("Scale overshoot on the Streak badge when the multiplier increases.")]
        [SerializeField] private float streakPopScale = 1.38f;
        [Tooltip("Speed at which pop scale animations ease back to 1.0.")]
        [SerializeField] private float popRecoverSpeed = 8f;

        [Header("Colors")]
        [SerializeField] private Color xpBarNormalColor = new Color(0.20f, 0.80f, 0.58f, 1f);
        [SerializeField] private Color xpBarFlashColor = new Color(0.98f, 0.86f, 0.30f, 1f);
        [SerializeField] private Color streakLowColor = new Color(0.98f, 0.54f, 0.42f, 0.95f);
        [SerializeField] private Color streakHighColor = new Color(0.96f, 0.25f, 0.37f, 0.98f);

        private ReelsManager reelsManager;
        private bool subscribedToProgression;
        private bool subscribedToReels;
        private bool subscribedToGameManager;

        // Cached integer states (strictly prevents per-frame string allocations)
        private int lastDisplayedLevel = -1;
        private int lastDisplayedXp = -1;
        private int lastDisplayedXpToNext = -1;
        private int lastDisplayedStreakCount = -1;
        private int lastDisplayedMultHundredths = -1;

        // Smooth animation state (pure floats, zero allocations)
        private float targetFillAmount;
        private float currentFillAmount;
        private float xpFlashTimer;
        private float levelPopCurrent = 1f;
        private float streakPopCurrent = 1f;
        private bool hasInitializedXp;

        private void Awake()
        {
            EnsureHudElementsExist();
            SetVisible(false);
        }

        private void Start()
        {
            SubscribeToSources();
            SyncInitialState();
        }

        private void OnEnable()
        {
            SubscribeToSources();
            SyncInitialState();
        }

        private void OnDestroy()
        {
            UnsubscribeFromSources();
        }

        private void Update()
        {
            if (hudContainer == null || !hudContainer.activeInHierarchy) return;

            float dt = Time.unscaledDeltaTime;

            // 1. Smooth XP bar fill tween
            if (xpBarFill != null)
            {
                if (!Mathf.Approximately(currentFillAmount, targetFillAmount))
                {
                    currentFillAmount = Mathf.Lerp(currentFillAmount, targetFillAmount, 1f - Mathf.Exp(-fillTweenSpeed * dt));
                    if (Mathf.Abs(currentFillAmount - targetFillAmount) < 0.002f)
                    {
                        currentFillAmount = targetFillAmount;
                    }
                    ApplyBarFill(currentFillAmount);
                }

                if (xpFlashTimer > 0f)
                {
                    xpFlashTimer = Mathf.Max(0f, xpFlashTimer - dt * 2.5f);
                    xpBarFill.color = Color.Lerp(xpBarNormalColor, xpBarFlashColor, xpFlashTimer);
                }
            }

            // 2. Level-up scale pop recovery
            if (levelContainerRect != null && levelPopCurrent > 1.001f)
            {
                levelPopCurrent = Mathf.Lerp(levelPopCurrent, 1f, 1f - Mathf.Exp(-popRecoverSpeed * dt));
                if (levelPopCurrent < 1.002f) levelPopCurrent = 1f;
                levelContainerRect.localScale = new Vector3(levelPopCurrent, levelPopCurrent, 1f);
            }

            // 3. Streak badge scale pop recovery
            if (streakBadgeRect != null && streakPopCurrent > 1.001f)
            {
                streakPopCurrent = Mathf.Lerp(streakPopCurrent, 1f, 1f - Mathf.Exp(-popRecoverSpeed * dt));
                if (streakPopCurrent < 1.002f) streakPopCurrent = 1f;
                streakBadgeRect.localScale = new Vector3(streakPopCurrent, streakPopCurrent, 1f);
            }
        }

        /// <summary>
        /// Toggles visibility of the Run Progression HUD container.
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (hudContainer != null && hudContainer.activeSelf != visible)
            {
                hudContainer.SetActive(visible);
            }
        }

        private void SubscribeToSources()
        {
            if (!subscribedToProgression && RunProgressionManager.Instance != null)
            {
                RunProgressionManager.Instance.OnXpChanged += HandleXpChanged;
                RunProgressionManager.Instance.OnProgressionReset += HandleProgressionReset;
                subscribedToProgression = true;
            }

            if (reelsManager == null)
            {
                reelsManager = FindFirstObjectByType<ReelsManager>();
            }

            if (!subscribedToReels && reelsManager != null)
            {
                reelsManager.OnStreakChanged += HandleStreakChanged;
                subscribedToReels = true;
            }

            if (!subscribedToGameManager && GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
                subscribedToGameManager = true;
            }
        }

        private void UnsubscribeFromSources()
        {
            if (subscribedToProgression && RunProgressionManager.Instance != null)
            {
                RunProgressionManager.Instance.OnXpChanged -= HandleXpChanged;
                RunProgressionManager.Instance.OnProgressionReset -= HandleProgressionReset;
            }
            subscribedToProgression = false;

            if (subscribedToReels && reelsManager != null)
            {
                reelsManager.OnStreakChanged -= HandleStreakChanged;
            }
            subscribedToReels = false;

            if (subscribedToGameManager && GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            }
            subscribedToGameManager = false;
        }

        private void SyncInitialState()
        {
            if (RunProgressionManager.Instance != null)
            {
                HandleXpChanged(
                    RunProgressionManager.Instance.CurrentLevel,
                    RunProgressionManager.Instance.CurrentXp,
                    RunProgressionManager.Instance.XpToNextLevel);
            }
            else
            {
                HandleXpChanged(1, 0f, 50f);
            }

            if (reelsManager != null)
            {
                HandleStreakChanged(reelsManager.CurrentStreakCount, reelsManager.StreakXpMultiplier);
            }
            else
            {
                HandleStreakChanged(0, 1f);
            }

            if (GameManager.Instance != null)
            {
                HandleGameStateChanged(GameManager.Instance.CurrentState);
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            bool shouldShow = state == GameState.DeliveryActive;
            SetVisible(shouldShow);
        }

        private void HandleProgressionReset()
        {
            hasInitializedXp = false;
            currentFillAmount = 0f;
            targetFillAmount = 0f;
            ApplyBarFill(0f);
            SyncInitialState();
        }

        private void HandleXpChanged(int level, float currentXp, float xpToNextLevel)
        {
            int safeLevel = Mathf.Max(1, level);
            int xpInt = Mathf.Max(0, Mathf.FloorToInt(currentXp));
            int xpMaxInt = Mathf.Max(1, Mathf.CeilToInt(xpToNextLevel));

            bool leveledUp = hasInitializedXp && safeLevel > lastDisplayedLevel;
            bool gainedXp = hasInitializedXp && (leveledUp || xpInt > lastDisplayedXp);

            if (safeLevel != lastDisplayedLevel)
            {
                lastDisplayedLevel = safeLevel;
                if (levelText != null)
                {
                    levelText.text = $"LVL {safeLevel}";
                }
            }

            if (xpInt != lastDisplayedXp || xpMaxInt != lastDisplayedXpToNext)
            {
                lastDisplayedXp = xpInt;
                lastDisplayedXpToNext = xpMaxInt;
                if (xpValueText != null)
                {
                    xpValueText.text = $"{xpInt} / {xpMaxInt} XP";
                }
            }

            targetFillAmount = Mathf.Clamp01(currentXp / Mathf.Max(1f, xpToNextLevel));

            if (!hasInitializedXp)
            {
                currentFillAmount = targetFillAmount;
                ApplyBarFill(currentFillAmount);
                hasInitializedXp = true;
            }
            else if (leveledUp)
            {
                // Snap bar to 0 so it fills cleanly into the new level + punchy pop
                currentFillAmount = 0f;
                ApplyBarFill(0f);
                levelPopCurrent = levelUpPopScale;
                xpFlashTimer = 1f;
            }
            else if (gainedXp)
            {
                xpFlashTimer = 0.65f;
            }
        }

        private void HandleStreakChanged(int streakCount, float multiplier)
        {
            int safeCount = Mathf.Max(0, streakCount);
            int multHundredths = Mathf.RoundToInt(multiplier * 100f);

            bool streakIncreased = lastDisplayedStreakCount >= 0 &&
                                   (safeCount > lastDisplayedStreakCount || multHundredths > lastDisplayedMultHundredths);

            bool showBadge = safeCount > 0 && multiplier > 1.001f;

            if (streakBadgeObject != null && streakBadgeObject.activeSelf != showBadge)
            {
                streakBadgeObject.SetActive(showBadge);
            }

            if (safeCount != lastDisplayedStreakCount || multHundredths != lastDisplayedMultHundredths)
            {
                lastDisplayedStreakCount = safeCount;
                lastDisplayedMultHundredths = multHundredths;

                if (streakText != null && showBadge)
                {
                    // Clean multiplier format: e.g. "x1.5!" or "x1.25!" or "x2!"
                    string multStr = FormatMultiplier(multiplier);
                    streakText.text = $"STREAK {multStr}!";
                }

                if (streakBackground != null && showBadge)
                {
                    streakBackground.color = multiplier >= 1.5f ? streakHighColor : streakLowColor;
                }
            }

            if (streakIncreased && showBadge)
            {
                streakPopCurrent = streakPopScale;
            }
        }

        /// <summary>
        /// Pure helper formatting streak multipliers cleanly (e.g. 1.25 -> "x1.25", 1.5 -> "x1.5", 2.0 -> "x2").
        /// </summary>
        public static string FormatMultiplier(float multiplier)
        {
            float rounded = Mathf.Round(multiplier * 100f) / 100f;
            return "x" + rounded.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Builds a clean, screen-HUD styled XP bar and Streak badge if Inspector fields are not pre-wired.
        /// Borrows the active Canvas TMP font (e.g. Bruno SDF) so it matches the existing HUD automatically.
        /// </summary>
        private void EnsureHudElementsExist()
        {
            if (hudContainer != null && levelText != null && xpBarFill != null && streakText != null)
            {
                return;
            }

            Transform parent = transform;
            TMP_FontAsset hudFont = ResolveHudFont();

            // Root container anchored top-center (sits cleanly between top-left Timer and top-right Distance)
            if (hudContainer == null)
            {
                GameObject rootObj = new GameObject("RunProgressionHUD_Root", typeof(RectTransform));
                rootObj.transform.SetParent(parent, false);
                RectTransform rootRt = rootObj.GetComponent<RectTransform>();
                rootRt.anchorMin = new Vector2(0.5f, 1f);
                rootRt.anchorMax = new Vector2(0.5f, 1f);
                rootRt.pivot = new Vector2(0.5f, 1f);
                rootRt.anchoredPosition = new Vector2(0f, -18f);
                rootRt.sizeDelta = new Vector2(360f, 86f);
                hudContainer = rootObj;
            }

            // XP Bar Panel
            if (levelContainerRect == null)
            {
                GameObject xpPanel = new GameObject("XPBarPanel", typeof(RectTransform), typeof(Image));
                xpPanel.transform.SetParent(hudContainer.transform, false);
                levelContainerRect = xpPanel.GetComponent<RectTransform>();
                levelContainerRect.anchorMin = new Vector2(0.5f, 1f);
                levelContainerRect.anchorMax = new Vector2(0.5f, 1f);
                levelContainerRect.pivot = new Vector2(0.5f, 1f);
                levelContainerRect.anchoredPosition = Vector2.zero;
                levelContainerRect.sizeDelta = new Vector2(340f, 46f);

                Image panelBg = xpPanel.GetComponent<Image>();
                panelBg.color = new Color(0.08f, 0.09f, 0.13f, 0.78f);
                panelBg.raycastTarget = false;

                // Level label (left)
                levelText = CreateHudText("LevelText", xpPanel.transform, hudFont, 18f, TextAlignmentOptions.Left, Color.white);
                RectTransform lvlRt = levelText.rectTransform;
                lvlRt.anchorMin = new Vector2(0f, 0.5f);
                lvlRt.anchorMax = new Vector2(0.45f, 1f);
                lvlRt.offsetMin = new Vector2(12f, 0f);
                lvlRt.offsetMax = new Vector2(0f, -2f);
                levelText.text = "LVL 1";

                // XP numeric label (right)
                xpValueText = CreateHudText("XpValueText", xpPanel.transform, hudFont, 14f, TextAlignmentOptions.Right, new Color(0.85f, 0.90f, 0.96f, 0.95f));
                RectTransform xpValRt = xpValueText.rectTransform;
                xpValRt.anchorMin = new Vector2(0.45f, 0.5f);
                xpValRt.anchorMax = new Vector2(1f, 1f);
                xpValRt.offsetMin = new Vector2(0f, 0f);
                xpValRt.offsetMax = new Vector2(-12f, -2f);
                xpValueText.text = "0 / 50 XP";

                // Bar track background
                GameObject trackObj = new GameObject("XpTrack", typeof(RectTransform), typeof(Image));
                trackObj.transform.SetParent(xpPanel.transform, false);
                RectTransform trackRt = trackObj.GetComponent<RectTransform>();
                trackRt.anchorMin = new Vector2(0f, 0f);
                trackRt.anchorMax = new Vector2(1f, 0f);
                trackRt.pivot = new Vector2(0.5f, 0f);
                trackRt.anchoredPosition = new Vector2(0f, 8f);
                trackRt.sizeDelta = new Vector2(-24f, 10f);
                Image trackImg = trackObj.GetComponent<Image>();
                trackImg.color = new Color(1f, 1f, 1f, 0.16f);
                trackImg.raycastTarget = false;

                // Bar fill image (driven via RectTransform anchorMax.x so it works cleanly even without a Sprite)
                GameObject fillObj = new GameObject("XpFill", typeof(RectTransform), typeof(Image));
                fillObj.transform.SetParent(trackObj.transform, false);
                RectTransform fillRt = fillObj.GetComponent<RectTransform>();
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = new Vector2(0f, 1f);
                fillRt.offsetMin = Vector2.zero;
                fillRt.offsetMax = Vector2.zero;

                xpBarFill = fillObj.GetComponent<Image>();
                xpBarFill.color = xpBarNormalColor;
                xpBarFill.raycastTarget = false;
            }

            // Doomscroll Streak Badge (tilted sticker badge to the upper-right of the XP bar so it never overlaps Level-Up banner)
            if (streakBadgeObject == null)
            {
                streakBadgeObject = new GameObject("DoomscrollStreakBadge", typeof(RectTransform), typeof(Image));
                streakBadgeObject.transform.SetParent(hudContainer.transform, false);
                streakBadgeRect = streakBadgeObject.GetComponent<RectTransform>();
                streakBadgeRect.anchorMin = new Vector2(0.5f, 1f);
                streakBadgeRect.anchorMax = new Vector2(0.5f, 1f);
                streakBadgeRect.pivot = new Vector2(0.5f, 0.5f);
                streakBadgeRect.anchoredPosition = new Vector2(215f, -18f);
                streakBadgeRect.sizeDelta = new Vector2(165f, 30f);
                streakBadgeRect.localRotation = Quaternion.Euler(0f, 0f, -14f);

                streakBackground = streakBadgeObject.GetComponent<Image>();
                streakBackground.color = streakLowColor;
                streakBackground.raycastTarget = false;

                streakText = CreateHudText("StreakText", streakBadgeObject.transform, hudFont, 15f, TextAlignmentOptions.Center, Color.white);
                RectTransform stRt = streakText.rectTransform;
                stRt.anchorMin = Vector2.zero;
                stRt.anchorMax = Vector2.one;
                stRt.offsetMin = Vector2.zero;
                stRt.offsetMax = Vector2.zero;
                streakText.text = "STREAK x1.25!";

                streakBadgeObject.SetActive(false);
            }
        }

        private void ApplyBarFill(float normalized)
        {
            if (xpBarFill == null) return;
            float clamped = Mathf.Clamp01(normalized);

            if (xpBarFill.sprite != null && xpBarFill.type == Image.Type.Filled)
            {
                xpBarFill.fillAmount = clamped;
            }
            else
            {
                RectTransform rt = xpBarFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(clamped, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        private TMP_FontAsset ResolveHudFont()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                TMP_Text[] existingTexts = canvas.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < existingTexts.Length; i++)
                {
                    if (existingTexts[i] != null && existingTexts[i].font != null)
                    {
                        return existingTexts[i].font;
                    }
                }
            }

            return TMP_Settings.defaultFontAsset;
        }

        private static TMP_Text CreateHudText(string name, Transform parent, TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var tmp = obj.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
