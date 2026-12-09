using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Manages pause state, game timescale, and global audio pausing.
/// Decoupled from GameManager to adhere to Separation of Concerns.
/// </summary>
public class PauseController : MonoBehaviour
{
    public static PauseController Instance { get; private set; }

    public bool IsPaused { get; private set; } = false;
    public bool IsTutorialPaused { get; private set; } = false;
    public bool IsDraftPaused { get; private set; } = false;

    /// <summary>
    /// Event fired when the user pause menu (ESC) toggles.
    /// Pause UI subscribes to this to show/hide the pause panel.
    /// </summary>
    public event System.Action<bool> OnPauseToggled;

    /// <summary>
    /// Event fired whenever ANY pause mode (ESC pause, tutorial pause, or level-up draft pause)
    /// changes gameplay pause state. Gameplay/media systems subscribe to this instead of OnPauseToggled.
    /// </summary>
    public event System.Action<bool> OnGameplayPauseChanged;

    private bool lastNotifiedGameplayPause;
    private Coroutine timeScaleRampCoroutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (IsTutorialPaused || IsDraftPaused) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            // Only let Escape act as "Back to Home" when the phone OS is actually visible and inside a sub-app
            var phoneOS = DoomDriver.Phone.PhoneOSController.Instance;
            if (!IsPaused &&
                phoneOS != null &&
                phoneOS.IsOSVisible &&
                phoneOS.CurrentScreen != DoomDriver.Phone.PhoneScreen.Home)
            {
                return;
            }

            TogglePause();
        }
    }

    /// <summary>
    /// Toggles the pause state on/off unless the game has ended in failure.
    /// </summary>
    public void TogglePause()
    {
        if (IsTutorialPaused || IsDraftPaused) return;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryFailed) return;

        SetPaused(!IsPaused);
    }

    /// <summary>
    /// Sets the pause state explicitly.
    /// </summary>
    public void SetPaused(bool paused)
    {
        StopTimeScaleRamp();
        IsTutorialPaused = false;
        IsDraftPaused = false;
        IsPaused = paused;

        Time.timeScale = IsPaused ? 0f : 1f;
        AudioListener.pause = IsPaused;

        OnPauseToggled?.Invoke(IsPaused);
        NotifyGameplayPauseChanged();
    }

    /// <summary>
    /// Silently pauses or resumes the game for tutorial popups without opening the Pause menu UI.
    /// </summary>
    public void SetTutorialPaused(bool paused)
    {
        StopTimeScaleRamp();
        IsTutorialPaused = paused;
        IsPaused = paused || IsDraftPaused;

        Time.timeScale = IsPaused ? 0f : 1f;
        AudioListener.pause = IsPaused;
        NotifyGameplayPauseChanged();
    }

    /// <summary>
    /// Silently pauses or resumes the game for the mid-drive Level-Up Draft without opening the Pause menu UI.
    /// </summary>
    public void SetDraftPaused(bool paused, float resumeTimeScale = 1f)
    {
        StopTimeScaleRamp();
        IsDraftPaused = paused;
        IsPaused = paused || IsTutorialPaused;

        Time.timeScale = IsPaused ? 0f : Mathf.Clamp01(resumeTimeScale);
        AudioListener.pause = IsPaused;
        NotifyGameplayPauseChanged();
    }

    /// <summary>
    /// Resumes from Level-Up Draft pause and smoothly ramps Time.timeScale back to 1.0 over unscaled duration.
    /// </summary>
    public void ResumeDraftWithRamp(float startTimeScale = 0.2f, float rampDuration = 0.6f)
    {
        StopTimeScaleRamp();
        IsDraftPaused = false;
        IsPaused = IsTutorialPaused;
        AudioListener.pause = IsPaused;
        NotifyGameplayPauseChanged();

        if (IsPaused)
        {
            Time.timeScale = 0f;
            return;
        }

        timeScaleRampCoroutine = StartCoroutine(RampTimeScaleRoutine(startTimeScale, rampDuration));
    }

    private System.Collections.IEnumerator RampTimeScaleRoutine(float startTimeScale, float rampDuration)
    {
        float clampedStart = Mathf.Clamp(startTimeScale, 0.05f, 1f);
        float duration = Mathf.Max(0.05f, rampDuration);
        float elapsed = 0f;

        Time.timeScale = clampedStart;

        while (elapsed < duration)
        {
            if (IsPaused)
            {
                timeScaleRampCoroutine = null;
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            Time.timeScale = Mathf.Lerp(clampedStart, 1f, eased);
            yield return null;
        }

        if (!IsPaused)
        {
            Time.timeScale = 1f;
        }

        timeScaleRampCoroutine = null;
    }

    private void StopTimeScaleRamp()
    {
        if (timeScaleRampCoroutine != null)
        {
            StopCoroutine(timeScaleRampCoroutine);
            timeScaleRampCoroutine = null;
        }
    }

    private void NotifyGameplayPauseChanged()
    {
        if (lastNotifiedGameplayPause == IsPaused)
            return;

        lastNotifiedGameplayPause = IsPaused;
        OnGameplayPauseChanged?.Invoke(IsPaused);
    }

    /// <summary>
    /// Resumes the game (unpauses).
    /// </summary>
    public void Resume()
    {
        SetPaused(false);
    }
}

