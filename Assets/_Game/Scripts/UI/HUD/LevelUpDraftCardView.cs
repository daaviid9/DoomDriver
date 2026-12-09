using System;
using DoomDriver.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoomDriver.UI
{
    /// <summary>
    /// Presentation component for a single perk card inside the 1-of-3 Level-Up Draft UI.
    /// Designed for per-rarity card prefabs: preserves Editor-authored card colors/patterns
    /// while dynamically binding perk content, upgrade badge color, and selection highlight.
    /// </summary>
    public class LevelUpDraftCardView : MonoBehaviour, IPointerEnterHandler
    {
        [Header("Interactive Target")]
        [SerializeField] private Button selectButton;

        [Header("Perk Content")]
        [SerializeField] private Image iconImage;
        [SerializeField] private GameObject iconFallbackBadge;
        [SerializeField] private TMP_Text iconFallbackInitialText;
        [SerializeField] private TMP_Text rarityLabelText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text statSummaryText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text hotkeyText;

        [Header("Upgrade Badge (NEW vs LV 1 -> LV 2)")]
        [SerializeField] private Image upgradeBadgeImage;
        [SerializeField] private TMP_Text levelBadgeText;
        [SerializeField] private Color newBadgeColor = new Color(0.176f, 0.831f, 0.588f, 1f);
        [SerializeField] private Color upgradeBadgeColor = new Color(0.980f, 0.800f, 0.082f, 1f);

        [Header("Action Button & Selection Highlight")]
        [SerializeField] private float highlightedScale = 1.05f;
        [SerializeField] private float highlightedLiftY = 12f;
        [SerializeField] private Image actionButtonImage;
        [SerializeField] private Color defaultButtonColor = new Color(1f, 0.992f, 0.961f, 1f);
        [SerializeField] private Color highlightedButtonColor = new Color(0.176f, 0.831f, 0.588f, 1f);

        private int slotIndex = -1;
        private RectTransform rectTransform;
        private Vector3 baseScale = Vector3.one;
        private Vector2 baseAnchoredPos;
        private bool hasCachedDefaults;

        public event Action<int> OnCardSelected;
        public event Action<int> OnCardHovered;

        private void Awake()
        {
            CacheDefaults();

            if (selectButton == null)
                selectButton = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);

            if (selectButton != null)
            {
                selectButton.onClick.RemoveListener(HandleButtonClicked);
                selectButton.onClick.AddListener(HandleButtonClicked);
            }
        }

        private void OnDestroy()
        {
            if (selectButton != null)
            {
                selectButton.onClick.RemoveListener(HandleButtonClicked);
            }
        }

        private void CacheDefaults()
        {
            if (hasCachedDefaults)
                return;

            rectTransform = transform as RectTransform;
            baseScale = transform.localScale;
            if (rectTransform != null)
            {
                baseAnchoredPos = rectTransform.anchoredPosition;
            }
            hasCachedDefaults = true;
        }

        public void Bind(int index, RunDraftChoice choice)
        {
            slotIndex = index;
            CacheDefaults();

            RoguelikePerkDefinition perk = choice.Definition;
            if (perk == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            if (rarityLabelText != null)
            {
                rarityLabelText.text = perk.Rarity != null
                    ? perk.Rarity.DisplayName.ToUpperInvariant()
                    : "COMMON";
            }

            if (titleText != null)
                titleText.text = perk.Title;

            if (statSummaryText != null)
                statSummaryText.text = perk.FormatStatSummaryForLevel(choice.NextLevel);

            if (descriptionText != null)
                descriptionText.text = perk.FormatDescriptionForLevel(choice.NextLevel);

            if (hotkeyText != null)
                hotkeyText.text = (index + 1).ToString();

            bool hasIcon = perk.Icon != null;
            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(hasIcon);
                iconImage.sprite = perk.Icon;
            }

            if (iconFallbackBadge != null)
                iconFallbackBadge.SetActive(!hasIcon);

            if (iconFallbackInitialText != null && !hasIcon)
                iconFallbackInitialText.text = string.IsNullOrEmpty(perk.Title) ? "?" : perk.Title.Substring(0, 1).ToUpperInvariant();

            if (upgradeBadgeImage != null)
                upgradeBadgeImage.color = choice.IsUpgrade ? upgradeBadgeColor : newBadgeColor;

            if (levelBadgeText != null)
            {
                levelBadgeText.text = choice.IsUpgrade
                    ? $"LV {choice.CurrentLevel} -> LV {choice.NextLevel}"
                    : (perk.MaxLevel > 1 ? $"NEW  (LV 1/{perk.MaxLevel})" : "NEW");
            }
        }

        public void Hide()
        {
            slotIndex = -1;
            SetHighlighted(false);
            gameObject.SetActive(false);
        }

        public void SetHighlighted(bool highlighted)
        {
            CacheDefaults();

            transform.localScale = highlighted ? baseScale * highlightedScale : baseScale;

            if (rectTransform != null && !Mathf.Approximately(highlightedLiftY, 0f))
            {
                rectTransform.anchoredPosition = highlighted
                    ? baseAnchoredPos + new Vector2(0f, highlightedLiftY)
                    : baseAnchoredPos;
            }

            if (actionButtonImage != null)
            {
                actionButtonImage.color = highlighted ? highlightedButtonColor : defaultButtonColor;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (slotIndex >= 0)
                OnCardHovered?.Invoke(slotIndex);
        }

        private void HandleButtonClicked()
        {
            if (slotIndex >= 0)
                OnCardSelected?.Invoke(slotIndex);
        }
    }
}
