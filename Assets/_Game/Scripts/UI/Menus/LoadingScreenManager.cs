using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DoomDriver.UI;

/// <summary>
/// Handles the Main Menu intro reveal, rotating background slideshow cross-fades,
/// menu fade-in, and asynchronous scene loading (progress bar, runner icon, percentage and tips).
/// Presentation/navigation lives in MainMenuUIController.
/// </summary>
public class LoadingScreenManager : MonoBehaviour
{
    [Header("Intro & Menu")]
    [Tooltip("Full-screen overlay that fades out when the menu opens.")]
    [SerializeField] private Image fadeOverlay;
    [SerializeField] private CanvasGroup menuPanel;
    [SerializeField] private float introFadeDuration = 0.6f;
    [SerializeField] private float menuFadeDuration = 0.5f;

    [Header("Background Slideshow (Optional)")]
    [Tooltip("Primary background image layer for rotating menu art.")]
    public Image displayImage;
    [Tooltip("Secondary background image layer for smooth cross-fades without black dips.")]
    public Image secondaryDisplayImage;
    public List<Sprite> loadingSprites = new List<Sprite>();
    public float displayDuration = 5f;
    public float fadeDuration = 1.5f;
    public float zoomSpeed = 0.015f;
    public float maxZoom = 1.12f;

    [Header("Async Loading UI (Optional)")]
    [SerializeField] private GameObject loadingPanel;
    [SerializeField] private Image loadingBarFill;
    [Tooltip("Optional icon that rides along the progress bar (anchored by X = progress).")]
    [SerializeField] private RectTransform loadingRunner;
    [SerializeField] private TMP_Text loadingPercentText;
    [SerializeField] private TMP_Text loadingTipText;
    [SerializeField] private float minLoadingSeconds = 1.2f;
    [SerializeField] private string[] loadingTips =
    {
        "Warming up the clunker...",
        "Downloading questionable DoomTok reels...",
        "Hiding orange traffic cones behind corners...",
        "Checking tonight's studio apartment rent...",
        "Charging smartphone to 100%...",
        "Reminding the customer that the food is 'almost there'..."
    };

    [Header("Scene Management")]
    public string gameSceneName = "EnviromentScene";

    public bool IsLoadingScene { get; private set; }
    public event Action OnSceneLoadStarted;

    private int lastPercentShown = -1;
    private int currentSpriteIndex = 0;
    private bool isZoomingIn = true;
    private bool primaryIsFront = true;

    private void Awake()
    {
        if (fadeOverlay != null)
        {
            Color c = fadeOverlay.color;
            fadeOverlay.color = new Color(c.r, c.g, c.b, 1f);
            fadeOverlay.raycastTarget = false;
        }

        if (menuPanel != null)
        {
            menuPanel.alpha = 0f;
            menuPanel.blocksRaycasts = true;
            menuPanel.interactable = true;
        }

        if (loadingPanel != null)
            loadingPanel.SetActive(false);
    }

    private void Start()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.ApplySavedVolumes();
            AudioManager.Instance.PlayMenuMusic(true);
        }

        SetupSlideshow();
        StartCoroutine(IntroRoutine());
    }

    private void SetupSlideshow()
    {
        if (loadingSprites != null)
            loadingSprites.RemoveAll(s => s == null);

        bool hasSprites = loadingSprites != null && loadingSprites.Count > 0;
        if (!hasSprites)
        {
            if (displayImage != null) displayImage.gameObject.SetActive(false);
            if (secondaryDisplayImage != null) secondaryDisplayImage.gameObject.SetActive(false);
            return;
        }

        if (displayImage != null)
        {
            displayImage.gameObject.SetActive(true);
            displayImage.sprite = loadingSprites[0];
            displayImage.color = Color.white;
            displayImage.transform.localScale = Vector3.one;
        }

        if (secondaryDisplayImage != null)
        {
            secondaryDisplayImage.gameObject.SetActive(true);
            secondaryDisplayImage.sprite = loadingSprites[0];
            secondaryDisplayImage.color = new Color(1f, 1f, 1f, 0f);
            secondaryDisplayImage.transform.localScale = Vector3.one;
        }

        if (loadingSprites.Count > 1)
            StartCoroutine(SlideshowRoutine());
    }

    private IEnumerator SlideshowRoutine()
    {
        float fadeDur = Mathf.Max(0.15f, fadeDuration);
        while (true)
        {
            yield return new WaitForSecondsRealtime(displayDuration);

            if (displayImage == null || secondaryDisplayImage == null)
                continue;

            currentSpriteIndex = (currentSpriteIndex + 1) % loadingSprites.Count;
            Image incoming = primaryIsFront ? secondaryDisplayImage : displayImage;
            Image outgoing = primaryIsFront ? displayImage : secondaryDisplayImage;

            incoming.sprite = loadingSprites[currentSpriteIndex];
            isZoomingIn = !isZoomingIn;
            incoming.transform.localScale = isZoomingIn ? Vector3.one : Vector3.one * maxZoom;

            // Keep layer swapping strictly within the Backdrop container (never above UI).
            int topIndex = Mathf.Max(displayImage.transform.GetSiblingIndex(), secondaryDisplayImage.transform.GetSiblingIndex());
            incoming.transform.SetSiblingIndex(topIndex);

            float elapsed = 0f;
            while (elapsed < fadeDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDur));
                incoming.color = new Color(1f, 1f, 1f, t);
                outgoing.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }

            incoming.color = Color.white;
            outgoing.color = new Color(1f, 1f, 1f, 0f);
            primaryIsFront = !primaryIsFront;
        }
    }

    private void Update()
    {
        if (loadingSprites == null || loadingSprites.Count == 0)
            return;

        Image activeImg = (secondaryDisplayImage != null && !primaryIsFront) ? secondaryDisplayImage : displayImage;
        if (activeImg != null && activeImg.gameObject.activeInHierarchy)
        {
            float delta = zoomSpeed * Time.unscaledDeltaTime;
            float current = activeImg.transform.localScale.x;
            float next = Mathf.Clamp(current + (isZoomingIn ? delta : -delta), 1f, maxZoom);
            activeImg.transform.localScale = new Vector3(next, next, 1f);
        }
    }

    private IEnumerator IntroRoutine()
    {
        if (fadeOverlay != null)
        {
            Color c = fadeOverlay.color;
            float dur = Mathf.Max(0.05f, introFadeDuration);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                fadeOverlay.color = new Color(c.r, c.g, c.b, 1f - Mathf.SmoothStep(0f, 1f, t / dur));
                yield return null;
            }
            fadeOverlay.color = new Color(c.r, c.g, c.b, 0f);
            fadeOverlay.gameObject.SetActive(false);
        }

        if (menuPanel == null) yield break;

        float menuDur = Mathf.Max(0.05f, menuFadeDuration);
        for (float t = 0f; t < menuDur; t += Time.unscaledDeltaTime)
        {
            menuPanel.alpha = Mathf.SmoothStep(0f, 1f, t / menuDur);
            yield return null;
        }
        menuPanel.alpha = 1f;
    }

    public void StartGame()
    {
        if (IsLoadingScene) return;
        IsLoadingScene = true;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayUiClick();
            AudioManager.Instance.PlayMenuMusic(false);
        }

        OnSceneLoadStarted?.Invoke();
        StartCoroutine(LoadSceneAsyncRoutine());
    }

    /// <summary>
    /// Clears saved career/gameplay PlayerPrefs while preserving audio settings,
    /// then loads the game scene asynchronously from Day 1.
    /// </summary>
    public void StartNewGame()
    {
        if (IsLoadingScene) return;
        ResetSaveData();
        StartGame();
    }

    public void ResetSaveData()
    {
        MenuAudioAndSaveService.ResetCareerSavePreservingSettings();
        Debug.Log("<color=#38BDF8>[LoadingScreenManager]</color> Career save data cleared (audio settings preserved).");
    }

    public void QuitGame()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private IEnumerator LoadSceneAsyncRoutine()
    {
        if (menuPanel != null)
        {
            menuPanel.interactable = false;
            menuPanel.blocksRaycasts = false;
        }

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
            loadingPanel.transform.SetAsLastSibling();
        }

        if (loadingTipText != null && loadingTips != null && loadingTips.Length > 0)
            loadingTipText.text = loadingTips[UnityEngine.Random.Range(0, loadingTips.Length)];

        UpdateLoadingVisuals(0f);

        AsyncOperation op = SceneManager.LoadSceneAsync(gameSceneName);
        if (op == null)
        {
            Debug.LogError($"[LoadingScreenManager] Failed to load scene '{gameSceneName}'.");
            yield break;
        }

        op.allowSceneActivation = false;
        float displayedProgress = 0f;
        float timer = 0f;
        float minSeconds = Mathf.Max(0.1f, minLoadingSeconds);

        while (!op.isDone)
        {
            timer += Time.unscaledDeltaTime;
            float targetProgress = Mathf.Clamp01(op.progress / 0.9f);
            float timeProgress = Mathf.Clamp01(timer / minSeconds);
            float target = Mathf.Min(targetProgress, timeProgress);

            displayedProgress = Mathf.MoveTowards(displayedProgress, target, Time.unscaledDeltaTime * 1.6f);
            UpdateLoadingVisuals(displayedProgress);

            if (op.progress >= 0.9f && timer >= minSeconds && displayedProgress >= 0.99f)
            {
                UpdateLoadingVisuals(1f);
                op.allowSceneActivation = true;
            }

            yield return null;
        }
    }

    private void UpdateLoadingVisuals(float progress01)
    {
        if (loadingBarFill != null)
            loadingBarFill.fillAmount = progress01;

        if (loadingRunner != null)
        {
            Vector2 min = loadingRunner.anchorMin;
            Vector2 max = loadingRunner.anchorMax;
            loadingRunner.anchorMin = new Vector2(progress01, min.y);
            loadingRunner.anchorMax = new Vector2(progress01, max.y);
        }

        int percent = Mathf.RoundToInt(progress01 * 100f);
        if (loadingPercentText != null && percent != lastPercentShown)
        {
            lastPercentShown = percent;
            loadingPercentText.text = $"{percent}%";
        }
    }
}
