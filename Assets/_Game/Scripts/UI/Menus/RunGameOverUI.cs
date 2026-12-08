using System.Globalization;
using DoomDriver.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoomDriver.UI
{
    /// <summary>
    /// Presentation (View) for the end-of-day bankruptcy screen (GameState.RunGameOver).
    /// Adheres to Separation of Concerns (SoC):
    /// - Does NOT modify wallet funds or shift state directly (delegates to GameManager.StartNewRun()).
    /// - Displays bankruptcy cause, run summary stats, and handles mouse + keyboard (Enter) restart.
    /// </summary>
    public class RunGameOverUI : MonoBehaviour
    {
        [Header("Root Canvas Group")]
        [SerializeField] private CanvasGroup panelGroup;

        [Header("Text Displays")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text causeText;
        [SerializeField] private TMP_Text daysSurvivedText;
        [SerializeField] private TMP_Text deliveriesText;
        [SerializeField] private TMP_Text progressionText;
        [SerializeField] private TMP_Text shortfallText;

        [Header("Action Button")]
        [SerializeField] private Button startNewRunButton;

        private bool isShowing;
        private int cachedLevel = 1;
        private int cachedPerkCount = 0;
        private bool hasCustomProgressionSummary;

        private void Awake()
        {
            EnsurePanelGroup();
            SetVisible(false);

            if (startNewRunButton != null)
            {
                startNewRunButton.onClick.RemoveListener(HandleStartNewRunClicked);
                startNewRunButton.onClick.AddListener(HandleStartNewRunClicked);
            }
        }

        private void OnEnable()
        {
            EnsurePanelGroup();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnRunGameOver -= HandleRunGameOver;
                GameManager.Instance.OnRunGameOver += HandleRunGameOver;

                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;

                if (GameManager.Instance.CurrentState == GameState.RunGameOver)
                {
                    HandleRunGameOver();
                }
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnRunGameOver -= HandleRunGameOver;
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            }

            SetVisible(false);
        }

        private void Update()
        {
            if (!isShowing) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                HandleStartNewRunClicked();
            }
        }

        /// <summary>
        /// Optional hook for RunProgressionManager (Dev 3) to supply level and perk counts before/during RunGameOver.
        /// </summary>
        public void SetProgressionSummary(int levelReached, int perksCollected)
        {
            cachedLevel = Mathf.Max(1, levelReached);
            cachedPerkCount = Mathf.Max(0, perksCollected);
            hasCustomProgressionSummary = true;

            if (isShowing && progressionText != null)
            {
                progressionText.text = $"Lv {cachedLevel}\n<size=18><color=#64748B>{cachedPerkCount} Perks</color></size>";
            }
        }

        private void EnsurePanelGroup()
        {
            if (panelGroup == null)
            {
                panelGroup = GetComponent<CanvasGroup>() ?? GetComponentInChildren<CanvasGroup>(true);
            }

            if (panelGroup == null)
            {
                panelGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.RunGameOver)
            {
                SetVisible(false);
            }
        }

        private void HandleRunGameOver()
        {
            if (isShowing) return;
            isShowing = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            PopulateStats();
            SetVisible(true);

            if (startNewRunButton != null)
            {
                startNewRunButton.interactable = true;
                startNewRunButton.Select();
            }
        }

        private void PopulateStats()
        {
            var shift = ShiftManager.Instance;
            int day = shift != null ? shift.CurrentDay : 1;
            int bestDay = shift != null ? shift.BestDayReached : day;
            int runDeliveries = shift != null ? shift.RunTotalDeliveries : 0;
            int careerDeliveries = shift != null ? shift.CareerTotalDeliveries : runDeliveries;
            float bills = shift != null ? shift.DailyBills : 25f;
            float balance = shift != null ? shift.LastBalanceBeforeBills : (WalletManager.Instance != null ? WalletManager.Instance.Balance : 0f);
            float shortfall = shift != null ? shift.LastBankruptcyShortfall : Mathf.Max(0f, bills - balance);

            if (titleText != null)
            {
                titleText.text = "BANKRUPT!";
            }

            if (causeText != null)
            {
                string balStr = balance < 0f
                    ? $"-€{Mathf.Abs(balance).ToString("F2", CultureInfo.InvariantCulture)}"
                    : $"€{balance.ToString("F2", CultureInfo.InvariantCulture)}";
                string billsStr = $"€{bills.ToString("F2", CultureInfo.InvariantCulture)}";

                causeText.text = balance < 0f
                    ? $"Ended shift in debt ({balStr}) with {billsStr} in daily bills overdue."
                    : $"Wallet ({balStr}) could not cover tonight's {billsStr} daily bills.";
            }

            if (daysSurvivedText != null)
            {
                daysSurvivedText.text = $"Day {day}\n<size=18><color=#64748B>Best: Day {bestDay}</color></size>";
            }

            if (deliveriesText != null)
            {
                deliveriesText.text = $"{runDeliveries}\n<size=18><color=#64748B>Career: {careerDeliveries}</color></size>";
            }

            if (!hasCustomProgressionSummary && RunProgressionManager.Instance != null)
            {
                cachedLevel = Mathf.Max(1, RunProgressionManager.Instance.CurrentLevel);
                cachedPerkCount = Mathf.Max(0, RunProgressionManager.Instance.TotalPerkRanks);
            }

            if (progressionText != null)
            {
                progressionText.text = $"Lv {cachedLevel}\n<size=18><color=#64748B>{cachedPerkCount} Perks</color></size>";
            }

            if (shortfallText != null)
            {
                shortfallText.text = $"- € {shortfall.ToString("F2", CultureInfo.InvariantCulture)}";
            }
        }

        private void HandleStartNewRunClicked()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.RunGameOver) return;

            Debug.Log("<color=cyan>[RunGameOverUI]</color> Starting New Run...");
            cachedLevel = 1;
            cachedPerkCount = 0;
            hasCustomProgressionSummary = false;
            SetVisible(false);
            GameManager.Instance.StartNewRun();
        }

        private void SetVisible(bool visible)
        {
            if (panelGroup != null)
            {
                panelGroup.alpha = visible ? 1f : 0f;
                panelGroup.interactable = visible;
                panelGroup.blocksRaycasts = visible;
            }

            if (!visible)
            {
                isShowing = false;
            }
        }
    }
}
