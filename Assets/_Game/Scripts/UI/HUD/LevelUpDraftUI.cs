using System;
using System.Collections.Generic;
using DoomDriver.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoomDriver.UI
{
    [Serializable]
    public struct RarityCardPrefabEntry
    {
        public PerkRarityDefinition rarity;
        public LevelUpDraftCardView cardPrefab;
    }

    /// <summary>
    /// Pure UI presentation and selection input for the 1-of-3 Level-Up Draft popup.
    /// Does not manage Time.timeScale, pause state, cursor locking, or game-state lifecycle;
    /// delegates those to LevelUpDraftFlowController (SoC).
    /// </summary>
    public class LevelUpDraftUI : MonoBehaviour
    {
        [Header("Flow Controller")]
        [SerializeField] private LevelUpDraftFlowController draftFlow;

        [Header("Root UI")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text headerLevelText;

        [Header("Per-Rarity Card Prefabs & Slots (Order 1, 2, 3)")]
        [Tooltip("Parent transforms for slots 1, 2, 3 (can hold -2 / 0 / +2 deg tilt).")]
        [SerializeField] private Transform[] slotContainers = new Transform[3];
        [SerializeField] private List<RarityCardPrefabEntry> rarityCardPrefabs = new List<RarityCardPrefabEntry>();
        [SerializeField] private LevelUpDraftCardView fallbackCardPrefab;

        [Header("UI Input Guard")]
        [Tooltip("Brief unscaled delay before accepting Space/Enter so holding Space for reels never auto-picks a perk.")]
        [SerializeField, Min(0f)] private float keyboardConfirmGraceSeconds = 0.2f;

        [Header("Optional UI Audio (Ignored by AudioListener.pause)")]
        [SerializeField] private AudioSource uiAudioSource;
        [SerializeField] private AudioClip draftOpenClip;
        [SerializeField] private AudioClip perkPickedClip;

        private readonly List<RunDraftChoice> activeChoices = new List<RunDraftChoice>(3);
        private readonly List<LevelUpDraftCardView> allSpawnedViews = new List<LevelUpDraftCardView>();
        private Dictionary<LevelUpDraftCardView, LevelUpDraftCardView>[] pooledViewsBySlot;
        private LevelUpDraftCardView[] activeSlotViews;
        private bool isShowing;
        private int highlightedIndex;
        private float shownRealtime;
        private bool subscribed;

        public bool IsShowing => isShowing;

        private void Awake()
        {
            if (draftFlow == null)
                draftFlow = FindFirstObjectByType<LevelUpDraftFlowController>();

            if (uiAudioSource != null)
                uiAudioSource.ignoreListenerPause = true;

            InitializeSlotPools();
            SetOverlayVisible(false);
        }

        private void InitializeSlotPools()
        {
            int count = slotContainers != null ? slotContainers.Length : 0;
            pooledViewsBySlot = new Dictionary<LevelUpDraftCardView, LevelUpDraftCardView>[count];
            activeSlotViews = new LevelUpDraftCardView[count];

            for (int i = 0; i < count; i++)
            {
                pooledViewsBySlot[i] = new Dictionary<LevelUpDraftCardView, LevelUpDraftCardView>();
                if (slotContainers[i] == null) continue;

                // Hide any design-time preview cards placed directly inside slot containers.
                for (int c = 0; c < slotContainers[i].childCount; c++)
                {
                    var previewView = slotContainers[i].GetChild(c).GetComponent<LevelUpDraftCardView>();
                    if (previewView != null)
                    {
                        previewView.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe();

            if (draftFlow == null)
            {
                Debug.LogWarning("<color=#F59E0B>[LevelUpDraftUI]</color> Missing LevelUpDraftFlowController in scene; add it to RunProgressionManager under Managers.");
                return;
            }

            if (draftFlow.IsDraftOpen && draftFlow.CurrentChoices != null && draftFlow.CurrentChoices.Count > 0)
            {
                HandleDraftShowRequested(draftFlow.CurrentChoices);
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
            HideDraft();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < allSpawnedViews.Count; i++)
            {
                if (allSpawnedViews[i] == null) continue;
                allSpawnedViews[i].OnCardSelected -= HandleCardSelected;
                allSpawnedViews[i].OnCardHovered -= HandleCardHovered;
            }
        }

        private void Update()
        {
            if (!isShowing || activeChoices.Count == 0)
                return;

            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            // Direct hotkey 1 / 2 / 3
            if ((keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) && activeChoices.Count >= 1)
            {
                SubmitSelection(0);
                return;
            }

            if ((keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) && activeChoices.Count >= 2)
            {
                SubmitSelection(1);
                return;
            }

            if ((keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) && activeChoices.Count >= 3)
            {
                SubmitSelection(2);
                return;
            }

            // A/D or Left/Right cycling
            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            {
                MoveHighlight(-1);
            }
            else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                MoveHighlight(1);
            }

            // Confirm highlighted card with Enter / Space (after brief grace period)
            bool confirmPressed =
                keyboard.enterKey.wasPressedThisFrame ||
                keyboard.numpadEnterKey.wasPressedThisFrame ||
                keyboard.spaceKey.wasPressedThisFrame;

            if (confirmPressed && (Time.unscaledTime - shownRealtime) >= keyboardConfirmGraceSeconds)
            {
                SubmitSelection(highlightedIndex);
            }
        }

        private void Subscribe()
        {
            if (draftFlow == null)
                draftFlow = FindFirstObjectByType<LevelUpDraftFlowController>();

            if (draftFlow == null || subscribed)
                return;

            draftFlow.OnDraftShowRequested += HandleDraftShowRequested;
            draftFlow.OnDraftHideRequested += HideDraft;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (draftFlow == null || !subscribed)
                return;

            draftFlow.OnDraftShowRequested -= HandleDraftShowRequested;
            draftFlow.OnDraftHideRequested -= HideDraft;
            subscribed = false;
        }

        private void HandleDraftShowRequested(IReadOnlyList<RunDraftChoice> choices)
        {
            if (choices == null || choices.Count == 0 || slotContainers == null || slotContainers.Length == 0)
                return;

            bool wasAlreadyShowing = isShowing;

            activeChoices.Clear();
            int limit = Mathf.Min(choices.Count, slotContainers.Length);
            for (int i = 0; i < limit; i++)
            {
                activeChoices.Add(choices[i]);
            }

            isShowing = true;
            shownRealtime = Time.unscaledTime;

            if (!wasAlreadyShowing)
                PlayClip(draftOpenClip);

            UpdateHeaderText();
            BindCardSlots();
            SetOverlayVisible(true);
            SetHighlightedIndex(0);
        }

        private void HideDraft()
        {
            isShowing = false;
            activeChoices.Clear();
            SetOverlayVisible(false);
        }

        private void UpdateHeaderText()
        {
            if (headerLevelText == null)
                return;

            int level = RunProgressionManager.Instance != null ? RunProgressionManager.Instance.CurrentLevel : 2;
            headerLevelText.text = $"LEVEL {level} REACHED!";
        }

        private void BindCardSlots()
        {
            for (int i = 0; i < slotContainers.Length; i++)
            {
                HideAllViewsInSlot(i);
                activeSlotViews[i] = null;

                if (i >= activeChoices.Count || slotContainers[i] == null)
                    continue;

                PerkRarityDefinition rarity = activeChoices[i].Definition != null ? activeChoices[i].Definition.Rarity : null;
                LevelUpDraftCardView prefab = ResolvePrefabForRarity(rarity);
                if (prefab == null)
                    continue;

                LevelUpDraftCardView view = GetOrCreateSlotView(i, prefab);
                activeSlotViews[i] = view;
                view.Bind(i, activeChoices[i]);
            }
        }

        private LevelUpDraftCardView ResolvePrefabForRarity(PerkRarityDefinition rarity)
        {
            if (rarity != null && rarityCardPrefabs != null)
            {
                for (int i = 0; i < rarityCardPrefabs.Count; i++)
                {
                    if (rarityCardPrefabs[i].rarity == rarity && rarityCardPrefabs[i].cardPrefab != null)
                    {
                        return rarityCardPrefabs[i].cardPrefab;
                    }
                }
            }

            if (fallbackCardPrefab != null)
                return fallbackCardPrefab;

            if (rarityCardPrefabs != null && rarityCardPrefabs.Count > 0)
                return rarityCardPrefabs[0].cardPrefab;

            return null;
        }

        private LevelUpDraftCardView GetOrCreateSlotView(int slotIndex, LevelUpDraftCardView prefab)
        {
            var pool = pooledViewsBySlot[slotIndex];
            if (pool.TryGetValue(prefab, out LevelUpDraftCardView existing) && existing != null)
                return existing;

            LevelUpDraftCardView instance = Instantiate(prefab, slotContainers[slotIndex], false);
            instance.OnCardSelected += HandleCardSelected;
            instance.OnCardHovered += HandleCardHovered;
            pool[prefab] = instance;
            allSpawnedViews.Add(instance);
            return instance;
        }

        private void HideAllViewsInSlot(int slotIndex)
        {
            if (pooledViewsBySlot == null || slotIndex < 0 || slotIndex >= pooledViewsBySlot.Length)
                return;

            foreach (var kvp in pooledViewsBySlot[slotIndex])
            {
                if (kvp.Value != null)
                {
                    kvp.Value.Hide();
                }
            }
        }

        private void HandleCardHovered(int index)
        {
            if (!isShowing || index < 0 || index >= activeChoices.Count)
                return;

            SetHighlightedIndex(index);
        }

        private void HandleCardSelected(int index)
        {
            SubmitSelection(index);
        }

        private void MoveHighlight(int delta)
        {
            if (activeChoices.Count <= 0)
                return;

            int next = (highlightedIndex + delta + activeChoices.Count) % activeChoices.Count;
            SetHighlightedIndex(next);
        }

        private void SetHighlightedIndex(int index)
        {
            if (activeChoices.Count == 0)
            {
                highlightedIndex = 0;
                return;
            }

            highlightedIndex = Mathf.Clamp(index, 0, activeChoices.Count - 1);
            if (activeSlotViews == null)
                return;

            for (int i = 0; i < activeChoices.Count && i < activeSlotViews.Length; i++)
            {
                if (activeSlotViews[i] != null)
                {
                    activeSlotViews[i].SetHighlighted(i == highlightedIndex);
                }
            }
        }

        private void SubmitSelection(int index)
        {
            if (!isShowing || index < 0 || index >= activeChoices.Count || draftFlow == null)
                return;

            if (draftFlow.SelectChoice(activeChoices[index]))
            {
                PlayClip(perkPickedClip);
            }
        }

        private void SetOverlayVisible(bool visible)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(visible);
            }
        }

        private void PlayClip(AudioClip clip)
        {
            if (uiAudioSource != null && clip != null)
            {
                uiAudioSource.PlayOneShot(clip);
            }
        }
    }
}
