using System;
using System.Collections.Generic;
using DoomDriver.Phone;
using UnityEngine;

namespace DoomDriver.Progression
{
    public readonly struct RunDraftChoice
    {
        public RoguelikePerkDefinition Definition { get; }
        public int CurrentLevel { get; }
        public int NextLevel { get; }
        public bool IsUpgrade => CurrentLevel > 0;

        public RunDraftChoice(RoguelikePerkDefinition definition, int currentLevel, int nextLevel)
        {
            Definition = definition;
            CurrentLevel = currentLevel;
            NextLevel = nextLevel;
        }
    }

    /// <summary>
    /// Thin scene bridge for run-scoped XP, level-ups, and active roguelike Algorithm Perks.
    /// Delegates all XP curve math and rarity-weighted perk drafting to pure C# classes
    /// (ExperienceCalculator & RunProgressionState).
    /// </summary>
    public class RunProgressionManager : MonoBehaviour
    {
        public static RunProgressionManager Instance { get; private set; }

        [Header("Sources")]
        [SerializeField] private ReelsManager reelsManager;

        [Header("XP & Curve")]
        [Tooltip("XP of one 'average' reel for bursts such as VIP Express. Regular reel XP comes from ReelsManager (ReelXpCalculator).")]
        [SerializeField, Min(1f)] private float baseReelXp = 25f;
        [SerializeField] private ExperienceCurveConfig xpCurve = ExperienceCurveConfig.Default;

        [Header("Perk Catalog & Drafting")]
        [SerializeField, Min(1)] private int draftChoiceCount = 3;
        [SerializeField] private List<RoguelikePerkDefinition> perkCatalog = new List<RoguelikePerkDefinition>();

        [Header("Live Runtime Debug (Read-Only)")]
        [SerializeField] private bool logProgressionEvents = true;
        [SerializeField] private int currentLevelPreview = 1;
        [SerializeField] private float currentXpPreview;
        [SerializeField] private float xpToNextLevelPreview = 50f;
        [SerializeField] private int pendingLevelUpsPreview;
        [SerializeField] private bool hasActiveDraftPreview;
        [SerializeField] private List<string> ownedPerksPreview = new List<string>();

        private RunProgressionState state;
        private readonly List<RunDraftChoice> activeDraftChoices = new List<RunDraftChoice>();
        private bool subscribedToReels;
        private bool subscribedToGameManager;

        public int CurrentLevel => state != null ? state.CurrentLevel : 1;
        public float CurrentXp => state != null ? state.CurrentXp : 0f;
        public float XpToNextLevel => state != null ? state.XpToNextLevel : xpCurve.Sanitized().baseXpToLevelUp;
        public float NormalizedXpProgress => state != null ? state.NormalizedXpProgress : 0f;
        public float BaseReelXp => Mathf.Max(1f, baseReelXp);
        public int PendingLevelUps => state != null ? state.PendingLevelUps : 0;
        public bool HasActiveDraft => state != null && state.HasActiveDraft;
        public int UniquePerkCount => state != null ? state.UniquePerkCount : 0;
        public int TotalPerkRanks => state != null ? state.TotalPerkRanks : 0;
        public IReadOnlyList<RunDraftChoice> ActiveDraftChoices => activeDraftChoices;
        public IReadOnlyDictionary<RoguelikePerkType, int> OwnedPerks => state != null ? state.OwnedPerks : null;

        /// <summary>Fired whenever XP or level changes: (currentLevel, currentXp, xpToNextLevel).</summary>
        public event Action<int, float, float> OnXpChanged;

        /// <summary>Fired when a level-up draft opens with 1..N distinct perk choices.</summary>
        public event Action<IReadOnlyList<RunDraftChoice>> OnLevelUpTriggered;

        /// <summary>Fired when a perk is acquired or upgraded: (perkType, newLevel).</summary>
        public event Action<RoguelikePerkType, int> OnPerkAcquired;

        /// <summary>Fired whenever the active perk set changes or resets.</summary>
        public event Action OnPerksChanged;

        /// <summary>Fired when run progression resets for a new run.</summary>
        public event Action OnProgressionReset;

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

            if (reelsManager == null)
                reelsManager = FindFirstObjectByType<ReelsManager>();

            EnsureStateInitialized();
        }

        private void OnEnable()
        {
            EnsureStateInitialized();
            Subscribe();
        }

        private void Start()
        {
            Subscribe();
            if (reelsManager == null)
            {
                Debug.LogWarning("<color=#F59E0B>[RunProgressionManager]</color> ReelsManager reference is missing; reel XP will not be granted until assigned.");
            }

            RefreshInspectorDebug(refreshOwnedPerks: true);
            OnXpChanged?.Invoke(CurrentLevel, CurrentXp, XpToNextLevel);
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnValidate()
        {
            baseReelXp = Mathf.Max(1f, baseReelXp);
            draftChoiceCount = Mathf.Max(1, draftChoiceCount);
            xpCurve = xpCurve.Sanitized();

            if (state != null)
            {
                state.SetExperienceCurve(xpCurve);
                state.SetCatalog(perkCatalog);
                RefreshInspectorDebug(refreshOwnedPerks: false);
            }
            else
            {
                xpToNextLevelPreview = xpCurve.baseXpToLevelUp;
            }
        }

        private void EnsureStateInitialized()
        {
            if (state != null)
                return;

            var calculator = new ExperienceCalculator(xpCurve);
            state = new RunProgressionState(perkCatalog, calculator);
            RefreshInspectorDebug(refreshOwnedPerks: true);
        }

        private void Subscribe()
        {
            if (reelsManager == null)
                reelsManager = FindFirstObjectByType<ReelsManager>();

            if (reelsManager != null && !subscribedToReels)
            {
                reelsManager.OnReelCompletedDetailed += HandleReelCompleted;
                subscribedToReels = true;
            }

            if (GameManager.Instance != null && !subscribedToGameManager)
            {
                GameManager.Instance.OnNewRunStarted += HandleNewRunStarted;
                subscribedToGameManager = true;
            }
        }

        private void Unsubscribe()
        {
            if (reelsManager != null && subscribedToReels)
            {
                reelsManager.OnReelCompletedDetailed -= HandleReelCompleted;
                subscribedToReels = false;
            }

            if (GameManager.Instance != null && subscribedToGameManager)
            {
                GameManager.Instance.OnNewRunStarted -= HandleNewRunStarted;
                subscribedToGameManager = false;
            }
        }

        private void HandleReelCompleted(ReelCompletionResult result)
        {
            // Grant exactly what the completion popup shows (duration, length tier, clip, streak, series bonus).
            GrantXp(result.FinalXp);
        }

        private void HandleNewRunStarted()
        {
            ResetRunProgression();
        }

        /// <summary>
        /// Grants raw XP to the current run, notifies listeners, and triggers a level-up draft if a threshold was crossed.
        /// </summary>
        public XpGrantResult GrantXp(float xpAmount)
        {
            EnsureStateInitialized();

            XpGrantResult result = state.AddXp(xpAmount);
            if (result.XpAdded > 0f || result.LevelsGained > 0)
            {
                RefreshInspectorDebug(refreshOwnedPerks: false);
                if (logProgressionEvents)
                {
                    Debug.Log($"<color=#38BDF8>[RunProgression]</color> +{result.XpAdded:0.##} XP | Lv {state.CurrentLevel} ({state.CurrentXp:0.##}/{state.XpToNextLevel:0.##} XP)");
                }
                OnXpChanged?.Invoke(state.CurrentLevel, state.CurrentXp, state.XpToNextLevel);
            }

            if (result.LevelsGained > 0 && !state.HasActiveDraft)
            {
                TriggerNextPendingDraft();
            }

            return result;
        }

        /// <summary>
        /// Grants XP equal to one base reel scaled by <paramref name="multiplier"/> (used by perks such as VIP Express).
        /// </summary>
        public XpGrantResult GrantReelXpBurst(float multiplier = 1f)
        {
            float xp = ExperienceCalculator.CalculateReelXp(baseReelXp, multiplier);
            return GrantXp(xp);
        }

        /// <summary>
        /// Applies the player's chosen perk from the currently open draft and triggers any queued level-up draft.
        /// </summary>
        public bool SelectDraftPerk(RoguelikePerkDefinition perk)
        {
            return perk != null && SelectDraftPerk(perk.PerkType);
        }

        /// <summary>
        /// Applies the player's chosen perk type from the currently open draft and triggers any queued level-up draft.
        /// </summary>
        public bool SelectDraftPerk(RoguelikePerkType perkType)
        {
            EnsureStateInitialized();

            int newLevel = state.SelectPerkFromActiveDraft(perkType);
            if (newLevel <= 0)
                return false;

            activeDraftChoices.Clear();
            RefreshInspectorDebug(refreshOwnedPerks: true);

            if (logProgressionEvents)
            {
                Debug.Log($"<color=#34D399>[RunProgression]</color> Acquired perk <b>{perkType}</b> (Lv {newLevel}). Remaining pending drafts: {state.PendingLevelUps}");
            }

            OnPerkAcquired?.Invoke(perkType, newLevel);
            OnPerksChanged?.Invoke();

            if (state.PendingLevelUps > 0)
            {
                TriggerNextPendingDraft();
            }

            return true;
        }

        public bool HasPerk(RoguelikePerkType perkType) => state != null && state.HasPerk(perkType);

        public int GetPerkLevel(RoguelikePerkType perkType) => state != null ? state.GetPerkLevel(perkType) : 0;

        public float GetPerkValue(RoguelikePerkType perkType) => state != null ? state.GetPerkValue(perkType) : 0f;

        public float GetPerkSecondaryValue(RoguelikePerkType perkType) => state != null ? state.GetPerkSecondaryValue(perkType) : 0f;

        /// <summary>
        /// Resets run-scoped XP, level, pending drafts, and owned perks back to Level 1.
        /// </summary>
        public void ResetRunProgression()
        {
            EnsureStateInitialized();

            state.Reset();
            activeDraftChoices.Clear();
            RefreshInspectorDebug(refreshOwnedPerks: true);

            if (logProgressionEvents)
            {
                Debug.Log("<color=#94A3B8>[RunProgression]</color> Run progression reset to Level 1.");
            }

            OnXpChanged?.Invoke(state.CurrentLevel, state.CurrentXp, state.XpToNextLevel);
            OnPerksChanged?.Invoke();
            OnProgressionReset?.Invoke();
        }

        [ContextMenu("Debug/Grant +25 XP")]
        private void DebugGrantBaseXp()
        {
            GrantXp(baseReelXp);
        }

        [ContextMenu("Debug/Select First Draft Offer")]
        private void DebugSelectFirstDraftOffer()
        {
            if (activeDraftChoices.Count > 0 && activeDraftChoices[0].Definition != null)
            {
                SelectDraftPerk(activeDraftChoices[0].Definition);
            }
        }

        [ContextMenu("Debug/Reset Run Progression")]
        private void DebugResetRunProgression()
        {
            ResetRunProgression();
        }

#if UNITY_EDITOR
        [ContextMenu("Editor/Load All Perks From Data Folder")]
        private void EditorLoadAllPerks()
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:RoguelikePerkDefinition", new[] { "Assets/_Game/Data/Perks" });
            perkCatalog.Clear();
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var perk = UnityEditor.AssetDatabase.LoadAssetAtPath<RoguelikePerkDefinition>(path);
                if (perk != null)
                {
                    perkCatalog.Add(perk);
                }
            }

            perkCatalog.Sort((a, b) => ((int)a.PerkType).CompareTo((int)b.PerkType));
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"<color=#38BDF8>[RunProgressionManager]</color> Loaded {perkCatalog.Count} perk definitions into Perk Catalog.");
        }
#endif

        private void TriggerNextPendingDraft()
        {
            if (!state.TryBeginNextDraft(draftChoiceCount))
            {
                RefreshInspectorDebug(refreshOwnedPerks: false);
                if (logProgressionEvents && perkCatalog.Count == 0)
                {
                    Debug.Log("<color=#F59E0B>[RunProgression]</color> Level up reached, but Perk Catalog is empty (no draft choices available).");
                }
                return;
            }

            activeDraftChoices.Clear();
            IReadOnlyList<PerkDraftOffer> offers = state.ActiveDraft;
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i].Perk is RoguelikePerkDefinition definition)
                {
                    activeDraftChoices.Add(new RunDraftChoice(definition, offers[i].CurrentLevel, offers[i].NextLevel));
                }
            }

            RefreshInspectorDebug(refreshOwnedPerks: false);

            if (activeDraftChoices.Count > 0)
            {
                if (logProgressionEvents)
                {
                    Debug.Log($"<color=#FBBF24>[RunProgression]</color> LEVEL UP! Lv {state.CurrentLevel} — Draft opened with {activeDraftChoices.Count} choices.");
                }
                OnLevelUpTriggered?.Invoke(activeDraftChoices);
            }
        }

        private void RefreshInspectorDebug(bool refreshOwnedPerks)
        {
            if (state == null)
                return;

            currentLevelPreview = state.CurrentLevel;
            currentXpPreview = state.CurrentXp;
            xpToNextLevelPreview = state.XpToNextLevel;
            pendingLevelUpsPreview = state.PendingLevelUps;
            hasActiveDraftPreview = state.HasActiveDraft;

            if (!refreshOwnedPerks)
                return;

            ownedPerksPreview.Clear();
            foreach (var kvp in state.OwnedPerks)
            {
                ownedPerksPreview.Add($"{kvp.Key} (Lv {kvp.Value})");
            }
        }
    }
}

