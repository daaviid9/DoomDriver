using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DoomDriver.Phone;

namespace DoomDriver.Core
{
    /// <summary>
    /// Coordinates the first-time player onboarding tutorial inside the main scene.
    /// Adheres to SRP: tracks step completion via HashSet and reacts to game/shift/phone events,
    /// while delegating prompt data to TutorialStepsConfig (with built-in defaults) and rendering to TutorialUI.
    /// </summary>
    public class TutorialManager : MonoBehaviour
    {
        public static TutorialManager Instance { get; private set; }

        private const string KEY_TUTORIAL_COMPLETED = "DoomDriver_TutorialCompleted";

        [Header("Developer & Playtest Controls")]
        [Tooltip("Uncheck this in Unity Inspector to disable the tutorial while testing other features.")]
        [SerializeField] private bool enableTutorial = true;

        [Tooltip("If checked, ignores saved PlayerPrefs in Unity Editor so the tutorial plays every time.")]
        [SerializeField] private bool alwaysShowInEditor = false;

        [Header("Tutorial Content (Required ScriptableObject)")]
        [SerializeField] private TutorialStepsConfig stepsConfig;

        [Header("Trigger Settings")]
        [Tooltip("Delay after starting delivery before pausing to show driving controls (lets phone hand lower).")]
        [SerializeField] private float drivingControlsDelay = 0.55f;

        [Tooltip("FOMO value threshold (0-100) that triggers the phone/reels tutorial popup.")]
        [SerializeField] private float fomoTriggerThreshold = 55f;

        [Header("Scene References (Optional - Auto-resolved if empty)")]
        [SerializeField] private PhoneSystem phoneSystem;

        public event Action<TutorialPrompt> OnPromptShown;
        public event Action OnPromptHidden;

        public bool IsTutorialActive => enableTutorial && !isCompleted;
        public TutorialStep CurrentStep { get; private set; } = TutorialStep.None;
        public TutorialPrompt CurrentPrompt { get; private set; }

        private bool isCompleted;
        private readonly HashSet<TutorialStep> shownSteps = new HashSet<TutorialStep>();
        private Coroutine delayedStepRoutine;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            if (phoneSystem == null)
            {
                phoneSystem = FindFirstObjectByType<PhoneSystem>();
            }

            LoadCompletionState();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe();
            EvaluateInitialState();
        }

        private void OnDisable()
        {
            Unsubscribe();
            StopDelayedStep();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsTutorialActive) return;

            if (GameManager.Instance != null &&
                GameManager.Instance.CurrentState == GameState.DeliveryActive &&
                HasShown(TutorialStep.DrivingControls) &&
                !HasShown(TutorialStep.DrivingFomo) &&
                CurrentStep == TutorialStep.None &&
                phoneSystem != null &&
                phoneSystem.FomoValue <= fomoTriggerThreshold)
            {
                ShowStep(TutorialStep.DrivingFomo);
            }
        }

        [ContextMenu("Reset Tutorial Progress")]
        public void ResetTutorialProgress()
        {
            PlayerPrefs.DeleteKey(KEY_TUTORIAL_COMPLETED);
            PlayerPrefs.Save();

            isCompleted = false;
            shownSteps.Clear();
            CurrentStep = TutorialStep.None;

            Debug.Log("<color=#38BDF8>[TutorialManager]</color> Tutorial progress reset.");
        }

        public void CompleteCurrentPrompt()
        {
            if (CurrentStep == TutorialStep.None) return;

            if (PauseController.Instance != null && PauseController.Instance.IsTutorialPaused)
            {
                PauseController.Instance.SetTutorialPaused(false);
            }

            HideCurrentPrompt();
        }

        private bool HasShown(TutorialStep step) => shownSteps.Contains(step);

        private void LoadCompletionState()
        {
            if (!enableTutorial)
            {
                isCompleted = true;
                return;
            }

#if UNITY_EDITOR
            if (alwaysShowInEditor)
            {
                isCompleted = false;
                return;
            }
#endif
            isCompleted = PlayerPrefs.GetInt(KEY_TUTORIAL_COMPLETED, 0) == 1;
        }

        private void MarkTutorialCompleted()
        {
            isCompleted = true;
            PlayerPrefs.SetInt(KEY_TUTORIAL_COMPLETED, 1);
            PlayerPrefs.Save();
        }

        private void Subscribe()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            }

            if (PhoneOSController.Instance != null)
            {
                PhoneOSController.Instance.OnScreenChanged -= HandlePhoneScreenChanged;
                PhoneOSController.Instance.OnScreenChanged += HandlePhoneScreenChanged;
            }

            ShiftManager.OnShiftStarted -= HandleShiftStarted;
            ShiftManager.OnShiftStarted += HandleShiftStarted;

            ShiftManager.OnDayAdvanced -= HandleDayAdvanced;
            ShiftManager.OnDayAdvanced += HandleDayAdvanced;
        }

        private void Unsubscribe()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            }

            if (PhoneOSController.Instance != null)
            {
                PhoneOSController.Instance.OnScreenChanged -= HandlePhoneScreenChanged;
            }

            ShiftManager.OnShiftStarted -= HandleShiftStarted;
            ShiftManager.OnDayAdvanced -= HandleDayAdvanced;
        }

        private void EvaluateInitialState()
        {
            if (GameManager.Instance == null) return;

            bool shiftActive = ShiftManager.Instance != null && ShiftManager.Instance.IsShiftActive;
            Debug.Log($"<color=#38BDF8>[TutorialManager]</color> Init -> Active: {IsTutorialActive}, GameState: {GameManager.Instance.CurrentState}, ShiftActive: {shiftActive}");

            if (!IsTutorialActive) return;
            HandleGameStateChanged(GameManager.Instance.CurrentState);
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (!IsTutorialActive) return;

            StopDelayedStep();

            switch (state)
            {
                case GameState.DayBriefing:
                    if (!HasShown(TutorialStep.StartShiftBriefing))
                    {
                        ShowStep(TutorialStep.StartShiftBriefing);
                    }
                    break;

                case GameState.OrderSelection:
                    EvaluateHomeOrCourierStep();
                    break;

                case GameState.DeliveryActive:
                    HideCurrentPrompt();
                    if (!HasShown(TutorialStep.DrivingControls))
                    {
                        delayedStepRoutine = StartCoroutine(ShowDrivingControlsDelayed(drivingControlsDelay));
                    }
                    break;

                case GameState.DeliveryCompleted:
                case GameState.DeliveryFailed:
                    HideCurrentPrompt();
                    break;

                case GameState.DaySummary:
                    if (!HasShown(TutorialStep.EndShiftSummary))
                    {
                        ShowStep(TutorialStep.EndShiftSummary);
                    }
                    break;
            }
        }

        private void HandlePhoneScreenChanged(PhoneScreen screen)
        {
            if (!IsTutorialActive) return;

            if (screen == PhoneScreen.CourierApp)
            {
                if (!HasShown(TutorialStep.CourierAppOrders))
                {
                    ShowStep(TutorialStep.CourierAppOrders);
                }
                else if (CurrentStep == TutorialStep.OngoingShiftProgress || CurrentStep == TutorialStep.BonusOvertime)
                {
                    HideCurrentPrompt();
                }
            }
            else if (screen == PhoneScreen.Home)
            {
                if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.OrderSelection)
                {
                    EvaluateHomeOrCourierStep();
                }
            }
            else
            {
                HideCurrentPrompt();
            }
        }

        private void HandleShiftStarted()
        {
            if (!IsTutorialActive) return;

            if (CurrentStep == TutorialStep.StartShiftBriefing)
            {
                HideCurrentPrompt();
            }
        }

        private void HandleDayAdvanced(int newDay)
        {
            if (!IsTutorialActive) return;

            if (CurrentStep == TutorialStep.EndShiftSummary)
            {
                HideCurrentPrompt();
            }

            if (HasShown(TutorialStep.EndShiftSummary))
            {
                MarkTutorialCompleted();
            }
        }

        private void EvaluateHomeOrCourierStep()
        {
            var phone = PhoneOSController.Instance;
            var shift = ShiftManager.Instance;

            if (phone != null && phone.CurrentScreen == PhoneScreen.CourierApp)
            {
                if (!HasShown(TutorialStep.CourierAppOrders))
                {
                    ShowStep(TutorialStep.CourierAppOrders);
                }
                return;
            }

            if (shift != null && shift.IsShiftActive)
            {
                if (shift.IsQuotaMet && !HasShown(TutorialStep.BonusOvertime))
                {
                    ShowStep(TutorialStep.BonusOvertime);
                }
                else if (shift.DeliveriesCompletedToday > 0 && !shift.IsQuotaMet && !HasShown(TutorialStep.OngoingShiftProgress))
                {
                    ShowStep(TutorialStep.OngoingShiftProgress);
                }
            }
        }

        private IEnumerator ShowDrivingControlsDelayed(float delay)
        {
            yield return new WaitForSeconds(delay);
            delayedStepRoutine = null;

            if (IsTutorialActive &&
                GameManager.Instance != null &&
                GameManager.Instance.CurrentState == GameState.DeliveryActive &&
                !HasShown(TutorialStep.DrivingControls))
            {
                ShowStep(TutorialStep.DrivingControls);
            }
        }

        private void StopDelayedStep()
        {
            if (delayedStepRoutine != null)
            {
                StopCoroutine(delayedStepRoutine);
                delayedStepRoutine = null;
            }
        }

        private void ShowStep(TutorialStep step)
        {
            if (stepsConfig == null || !stepsConfig.TryGetPrompt(step, out TutorialPrompt prompt))
            {
                Debug.LogWarning($"<color=#38BDF8>[TutorialManager]</color> Missing TutorialStepsConfig or step entry for '{step}'.");
                return;
            }

            CurrentStep = step;
            CurrentPrompt = prompt;
            shownSteps.Add(step);

            if (prompt.IsDrivingStep && PauseController.Instance != null)
            {
                PauseController.Instance.SetTutorialPaused(true);
            }

            OnPromptShown?.Invoke(prompt);
        }

        private void HideCurrentPrompt()
        {
            if (CurrentStep == TutorialStep.None) return;
            CurrentStep = TutorialStep.None;
            OnPromptHidden?.Invoke();
        }
    }
}
