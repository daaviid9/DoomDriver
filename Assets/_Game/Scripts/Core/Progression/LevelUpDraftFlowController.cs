using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.Progression
{
    /// <summary>
    /// Coordinates the mid-drive Level-Up Draft lifecycle (gameplay pause, brief chime delay,
    /// cursor state, delivery-end cancellation, and smooth Time.timeScale resume via PauseController).
    /// Keeps LevelUpDraftUI strictly responsible for UI presentation and input.
    /// </summary>
    public class LevelUpDraftFlowController : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private RunProgressionManager progressionManager;

        [Header("Timing & Smooth Resume")]
        [Tooltip("Brief unscaled delay after gameplay pauses on level-up before showing cards, letting the XP chime ring cleanly.")]
        [SerializeField, Min(0f)] private float draftOpenDelaySeconds = 0.18f;
        [SerializeField, Range(0.05f, 1f)] private float resumeStartTimeScale = 0.2f;
        [SerializeField, Min(0.05f)] private float resumeRampDuration = 0.6f;

        private bool isDraftOpen;
        private CursorLockMode previousCursorLockState = CursorLockMode.None;
        private bool previousCursorVisible = true;
        private Coroutine openDelayCoroutine;
        private bool subscribedToProgression;
        private bool subscribedToGameManager;

        public bool IsDraftOpen => isDraftOpen;
        public IReadOnlyList<RunDraftChoice> CurrentChoices =>
            progressionManager != null ? progressionManager.ActiveDraftChoices : null;

        /// <summary>Fired when the draft UI should display (or refresh for a queued level-up).</summary>
        public event Action<IReadOnlyList<RunDraftChoice>> OnDraftShowRequested;

        /// <summary>Fired when the draft UI should close.</summary>
        public event Action OnDraftHideRequested;

        private void Awake()
        {
            if (progressionManager == null)
                progressionManager = GetComponent<RunProgressionManager>() ?? RunProgressionManager.Instance;
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe();

            if (progressionManager != null && progressionManager.HasActiveDraft && progressionManager.ActiveDraftChoices.Count > 0)
            {
                HandleLevelUpTriggered(progressionManager.ActiveDraftChoices);
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
            StopOpenDelay();

            if (isDraftOpen || (PauseController.Instance != null && PauseController.Instance.IsDraftPaused))
            {
                CloseWithoutSelecting();
            }
        }

        /// <summary>
        /// Submits the player's chosen perk from the UI and closes/resumes gameplay once no queued drafts remain.
        /// </summary>
        public bool SelectChoice(RunDraftChoice choice)
        {
            if (!isDraftOpen || progressionManager == null || choice.Definition == null)
                return false;

            bool accepted = progressionManager.SelectDraftPerk(choice.Definition);
            if (!accepted)
                return false;

            // If another queued level-up fired OnLevelUpTriggered synchronously inside SelectDraftPerk,
            // keep the draft open with the newly refreshed choices.
            if (progressionManager.HasActiveDraft)
                return true;

            CloseAndSmoothResume();
            return true;
        }

        private void Subscribe()
        {
            if (progressionManager == null)
                progressionManager = GetComponent<RunProgressionManager>() ?? RunProgressionManager.Instance;

            if (!subscribedToProgression && progressionManager != null)
            {
                progressionManager.OnLevelUpTriggered += HandleLevelUpTriggered;
                subscribedToProgression = true;
            }

            if (!subscribedToGameManager && GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryCompleted += HandleDeliveryInterruptedOrEnded;
                GameManager.Instance.OnDeliveryFailed += HandleDeliveryInterruptedOrEnded;
                GameManager.Instance.OnRunGameOver += HandleDeliveryInterruptedOrEnded;
                GameManager.Instance.OnNewRunStarted += HandleDeliveryInterruptedOrEnded;
                subscribedToGameManager = true;
            }
        }

        private void Unsubscribe()
        {
            if (subscribedToProgression && progressionManager != null)
            {
                progressionManager.OnLevelUpTriggered -= HandleLevelUpTriggered;
                subscribedToProgression = false;
            }

            if (subscribedToGameManager && GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryCompleted -= HandleDeliveryInterruptedOrEnded;
                GameManager.Instance.OnDeliveryFailed -= HandleDeliveryInterruptedOrEnded;
                GameManager.Instance.OnRunGameOver -= HandleDeliveryInterruptedOrEnded;
                GameManager.Instance.OnNewRunStarted -= HandleDeliveryInterruptedOrEnded;
                subscribedToGameManager = false;
            }
        }

        private void HandleLevelUpTriggered(IReadOnlyList<RunDraftChoice> choices)
        {
            if (choices == null || choices.Count == 0)
                return;

            StopOpenDelay();

            bool wasAlreadyOpen = isDraftOpen;
            if (!wasAlreadyOpen)
            {
                previousCursorLockState = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
                ApplyDraftPause();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (!wasAlreadyOpen && draftOpenDelaySeconds > 0f)
            {
                openDelayCoroutine = StartCoroutine(ShowAfterDelayRoutine());
            }
            else
            {
                isDraftOpen = true;
                OnDraftShowRequested?.Invoke(choices);
            }
        }

        private IEnumerator ShowAfterDelayRoutine()
        {
            yield return new WaitForSecondsRealtime(draftOpenDelaySeconds);
            openDelayCoroutine = null;

            IReadOnlyList<RunDraftChoice> choices = CurrentChoices;
            if (choices != null && choices.Count > 0)
            {
                isDraftOpen = true;
                OnDraftShowRequested?.Invoke(choices);
            }
        }

        private void CloseAndSmoothResume()
        {
            StopOpenDelay();
            isDraftOpen = false;
            OnDraftHideRequested?.Invoke();
            RestoreCursor();

            if (PauseController.Instance != null)
            {
                PauseController.Instance.ResumeDraftWithRamp(resumeStartTimeScale, resumeRampDuration);
            }
            else
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        private void HandleDeliveryInterruptedOrEnded()
        {
            StopOpenDelay();
            if (isDraftOpen || (PauseController.Instance != null && PauseController.Instance.IsDraftPaused))
            {
                CloseWithoutSelecting();
            }
        }

        private void CloseWithoutSelecting()
        {
            StopOpenDelay();
            isDraftOpen = false;
            OnDraftHideRequested?.Invoke();
            RestoreCursor();

            if (PauseController.Instance != null)
            {
                PauseController.Instance.SetDraftPaused(false, 1f);
            }
            else
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        private static void ApplyDraftPause()
        {
            if (PauseController.Instance != null)
            {
                PauseController.Instance.SetDraftPaused(true);
            }
            else
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
        }

        private void RestoreCursor()
        {
            Cursor.lockState = previousCursorLockState;
            Cursor.visible = previousCursorVisible;
        }

        private void StopOpenDelay()
        {
            if (openDelayCoroutine != null)
            {
                StopCoroutine(openDelayCoroutine);
                openDelayCoroutine = null;
            }
        }
    }
}

