using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoomDriver.UI
{
    /// <summary>
    /// Presentation & navigation controller for the Main Menu.
    /// Adheres to SoC: delegates scene loading/save reset to LoadingScreenManager
    /// and volume persistence to AudioManager / MenuAudioAndSaveService.
    /// </summary>
    public class MainMenuUIController : MonoBehaviour
    {
        [Header("Core")]
        [SerializeField] private LoadingScreenManager loadingManager;

        [Header("Primary Menu Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text careerBadgeText;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Shift Card (all optional)")]
        [SerializeField] private TMP_Text careerStatsText;
        [SerializeField] private TMP_Text continueLabelText;
        [SerializeField] private TMP_Text heroStatusText;
        [SerializeField] private TMP_Text heroTitleText;
        [SerializeField] private TMP_Text dayChipText;
        [SerializeField] private TMP_Text walletValueText;
        [SerializeField] private TMP_Text bestDayValueText;
        [SerializeField] private TMP_Text deliveriesValueText;

        [Header("New Game Confirmation Modal")]
        [SerializeField] private GameObject confirmNewGameModal;
        [SerializeField] private Button confirmResetButton;
        [SerializeField] private Button cancelResetButton;

        [Header("Settings Modal")]
        [SerializeField] private GameObject settingsModal;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeValueText;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private TMP_Text musicVolumeValueText;
        [SerializeField] private Slider reelsVolumeSlider;
        [SerializeField] private TMP_Text reelsVolumeValueText;
        [SerializeField] private Button closeSettingsButton;

        private readonly List<Button> navigableButtons = new List<Button>();
        private int selectedIndex = 0;
        private MenuSaveSnapshot saveSnapshot;

        private void Awake()
        {
            if (loadingManager == null)
                loadingManager = FindFirstObjectByType<LoadingScreenManager>();

            BindButtons();
            BindSliders();
        }

        private void OnEnable()
        {
            RefreshSaveState();
            CloseAllModals();
        }

        private void Start()
        {
            RefreshSaveState();
            SyncSlidersToSavedVolumes();
            RebuildNavigableList();
            SelectButtonAt(0, playHoverSfx: false);
        }

        private void Update()
        {
            if (loadingManager != null && loadingManager.IsLoadingScene)
                return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool isConfirmOpen = confirmNewGameModal != null && confirmNewGameModal.activeSelf;
            bool isSettingsOpen = settingsModal != null && settingsModal.activeSelf;

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (isConfirmOpen || isSettingsOpen)
                {
                    AudioManager.Instance?.PlayUiClick();
                    CloseAllModals();
                    SelectButtonAt(selectedIndex, playHoverSfx: false);
                }
                return;
            }

            if (isConfirmOpen || isSettingsOpen)
            {
                if (isConfirmOpen && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    HandleConfirmResetClicked();
                }
                return;
            }

            if (navigableButtons.Count == 0) return;

            bool down = keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame;
            bool up = keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame;
            bool confirm = keyboard.enterKey.wasPressedThisFrame ||
                           keyboard.numpadEnterKey.wasPressedThisFrame ||
                           keyboard.spaceKey.wasPressedThisFrame;

            if (down)
            {
                SelectButtonAt((selectedIndex + 1) % navigableButtons.Count, playHoverSfx: true);
            }
            else if (up)
            {
                SelectButtonAt((selectedIndex - 1 + navigableButtons.Count) % navigableButtons.Count, playHoverSfx: true);
            }
            else if (confirm && selectedIndex >= 0 && selectedIndex < navigableButtons.Count)
            {
                navigableButtons[selectedIndex].onClick.Invoke();
            }
        }

        private void BindButtons()
        {
            if (continueButton != null)
            {
                continueButton.onClick.RemoveListener(HandleContinueClicked);
                continueButton.onClick.AddListener(HandleContinueClicked);
                RegisterHoverSound(continueButton.gameObject);
            }

            if (newGameButton != null)
            {
                newGameButton.onClick.RemoveListener(HandleNewGameClicked);
                newGameButton.onClick.AddListener(HandleNewGameClicked);
                RegisterHoverSound(newGameButton.gameObject);
            }

            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveListener(HandleSettingsClicked);
                settingsButton.onClick.AddListener(HandleSettingsClicked);
                RegisterHoverSound(settingsButton.gameObject);
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(HandleQuitClicked);
                quitButton.onClick.AddListener(HandleQuitClicked);
                RegisterHoverSound(quitButton.gameObject);
            }

            if (confirmResetButton != null)
            {
                confirmResetButton.onClick.RemoveListener(HandleConfirmResetClicked);
                confirmResetButton.onClick.AddListener(HandleConfirmResetClicked);
                RegisterHoverSound(confirmResetButton.gameObject);
            }

            if (cancelResetButton != null)
            {
                cancelResetButton.onClick.RemoveListener(HandleCancelResetClicked);
                cancelResetButton.onClick.AddListener(HandleCancelResetClicked);
                RegisterHoverSound(cancelResetButton.gameObject);
            }

            if (closeSettingsButton != null)
            {
                closeSettingsButton.onClick.RemoveListener(HandleCloseSettingsClicked);
                closeSettingsButton.onClick.AddListener(HandleCloseSettingsClicked);
                RegisterHoverSound(closeSettingsButton.gameObject);
            }
        }

        private void BindSliders()
        {
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);
                masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            }

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.onValueChanged.RemoveListener(OnMusicVolumeChanged);
                musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            }

            if (reelsVolumeSlider != null)
            {
                reelsVolumeSlider.onValueChanged.RemoveListener(OnReelsVolumeChanged);
                reelsVolumeSlider.onValueChanged.AddListener(OnReelsVolumeChanged);
            }
        }

        private void RefreshSaveState()
        {
            saveSnapshot = MenuAudioAndSaveService.LoadSaveSnapshot();

            // The primary button stays visible: it continues an existing career
            // or starts the very first shift when no save exists.
            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.interactable = true;
            }

            bool hasSave = saveSnapshot.HasSave;
            if (continueLabelText != null)
                continueLabelText.text = hasSave ? "CONTINUE SHIFT  →" : "START FIRST SHIFT  →";
            if (heroStatusText != null)
                heroStatusText.text = hasSave ? "SAVE FOUND • READY" : "NEW COURIER";
            if (heroTitleText != null)
                heroTitleText.text = hasSave ? "Back on the road?" : "Your first night shift";
            if (dayChipText != null)
                dayChipText.text = $"DAY {saveSnapshot.CurrentDay}";
            if (walletValueText != null)
                walletValueText.text = saveSnapshot.FormatWallet();
            if (bestDayValueText != null)
                bestDayValueText.text = $"Day {saveSnapshot.BestDayReached}";
            if (deliveriesValueText != null)
                deliveriesValueText.text = saveSnapshot.CareerDeliveries.ToString();

            if (careerBadgeText != null)
            {
                careerBadgeText.text = saveSnapshot.FormatCareerBadge();
            }

            if (careerStatsText != null)
            {
                careerStatsText.text = saveSnapshot.HasSave
                    ? $"Best Day Reached: Day {saveSnapshot.BestDayReached}\nTotal Orders Delivered: {saveSnapshot.CareerDeliveries}"
                    : "Best Day Reached: Day 1\nTotal Orders Delivered: 0";
            }

            RebuildNavigableList();
        }

        private void RebuildNavigableList()
        {
            navigableButtons.Clear();
            if (continueButton != null && continueButton.gameObject.activeSelf && continueButton.interactable)
                navigableButtons.Add(continueButton);
            if (newGameButton != null && newGameButton.gameObject.activeSelf)
                navigableButtons.Add(newGameButton);
            if (settingsButton != null && settingsButton.gameObject.activeSelf)
                navigableButtons.Add(settingsButton);
            if (quitButton != null && quitButton.gameObject.activeSelf)
                navigableButtons.Add(quitButton);
        }

        private void SelectButtonAt(int index, bool playHoverSfx)
        {
            if (navigableButtons.Count == 0) return;
            selectedIndex = Mathf.Clamp(index, 0, navigableButtons.Count - 1);
            navigableButtons[selectedIndex].Select();
            if (playHoverSfx) AudioManager.Instance?.PlayUiHover();
        }

        private void SyncSlidersToSavedVolumes()
        {
            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(MenuAudioAndSaveService.MasterVolume);
            if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(MenuAudioAndSaveService.MusicVolume);
            if (reelsVolumeSlider != null) reelsVolumeSlider.SetValueWithoutNotify(MenuAudioAndSaveService.ReelsVolume);
            UpdateVolumeLabels();
        }

        private void UpdateVolumeLabels()
        {
            if (masterVolumeValueText != null) masterVolumeValueText.text = $"{Mathf.RoundToInt(MenuAudioAndSaveService.MasterVolume * 100f)}%";
            if (musicVolumeValueText != null) musicVolumeValueText.text = $"{Mathf.RoundToInt(MenuAudioAndSaveService.MusicVolume * 100f)}%";
            if (reelsVolumeValueText != null) reelsVolumeValueText.text = $"{Mathf.RoundToInt(MenuAudioAndSaveService.ReelsVolume * 100f)}%";
        }

        private void OnMasterVolumeChanged(float val)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SetMasterVolume(val);
            else MenuAudioAndSaveService.MasterVolume = val;
            UpdateVolumeLabels();
        }

        private void OnMusicVolumeChanged(float val)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(val);
            else MenuAudioAndSaveService.MusicVolume = val;
            UpdateVolumeLabels();
        }

        private void OnReelsVolumeChanged(float val)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SetReelsVolume(val);
            else MenuAudioAndSaveService.ReelsVolume = val;
            UpdateVolumeLabels();
        }

        private void HandleContinueClicked()
        {
            if (loadingManager == null) return;
            if (saveSnapshot.HasSave) loadingManager.StartGame();
            else loadingManager.StartNewGame();
        }

        private void HandleNewGameClicked()
        {
            AudioManager.Instance?.PlayUiClick();

            if (saveSnapshot.HasSave && confirmNewGameModal != null)
            {
                CloseAllModals();
                confirmNewGameModal.SetActive(true);
                if (cancelResetButton != null) cancelResetButton.Select();
                return;
            }

            if (loadingManager != null) loadingManager.StartNewGame();
        }

        private void HandleConfirmResetClicked()
        {
            CloseAllModals();
            if (loadingManager != null) loadingManager.StartNewGame();
        }

        private void HandleCancelResetClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            CloseAllModals();
            SelectButtonAt(selectedIndex, playHoverSfx: false);
        }

        private void HandleSettingsClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            CloseAllModals();
            SyncSlidersToSavedVolumes();
            if (settingsModal != null) settingsModal.SetActive(true);
            if (closeSettingsButton != null) closeSettingsButton.Select();
        }

        private void HandleCloseSettingsClicked()
        {
            AudioManager.Instance?.PlayUiClick();
            CloseAllModals();
            SelectButtonAt(selectedIndex, playHoverSfx: false);
        }

        private void HandleQuitClicked()
        {
            if (loadingManager != null) loadingManager.QuitGame();
        }

        private void CloseAllModals()
        {
            if (confirmNewGameModal != null) confirmNewGameModal.SetActive(false);
            if (settingsModal != null) settingsModal.SetActive(false);
        }

        private static void RegisterHoverSound(GameObject target)
        {
            if (!target.TryGetComponent(out EventTrigger trigger))
                trigger = target.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => AudioManager.Instance?.PlayUiHover());
            trigger.triggers.Add(entry);
        }
    }
}
