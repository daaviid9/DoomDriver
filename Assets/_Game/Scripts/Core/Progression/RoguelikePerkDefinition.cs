using System;
using System.Globalization;
using UnityEngine;

namespace DoomDriver.Progression
{
    /// <summary>
    /// Data-driven definition of a run-scoped roguelike Algorithm Perk.
    /// Supports configurable maxLevel and explicit per-level primary/secondary values.
    /// </summary>
    [CreateAssetMenu(fileName = "Perk_New", menuName = "DoomDriver/Progression/Roguelike Perk")]
    public class RoguelikePerkDefinition : ScriptableObject, IRoguelikePerkData
    {
        [Header("Identity")]
        [SerializeField] private string id;
        [SerializeField] private RoguelikePerkType perkType = RoguelikePerkType.None;
        [SerializeField] private string title = "New Perk";
        [Tooltip("Supports optional {0} (primary level value) and {1} (secondary level value) format placeholders.")]
        [SerializeField, TextArea(2, 4)] private string description = string.Empty;
        [Tooltip("Short stat highlight shown on the card pill (supports {0} and {1}, e.g. '+{0:0}% SPEED').")]
        [SerializeField] private string statSummary = string.Empty;
        [SerializeField] private Sprite icon;

        [Header("Rarity & Level Scaling")]
        [SerializeField] private PerkRarityDefinition rarity;
        [SerializeField, Min(1)] private int maxLevel = 1;
        [Tooltip("Primary value per level (index 0 = Lv 1, index 1 = Lv 2, etc.).")]
        [SerializeField] private float[] levelValues = { 1f };
        [Tooltip("Optional secondary value per level for dual-stat perks (e.g. Reinforced Frame heal/maxHP or Thermal Hot-Bag tip/fine).")]
        [SerializeField] private float[] secondaryLevelValues = Array.Empty<float>();

        public string Id => string.IsNullOrWhiteSpace(id)
            ? (perkType != RoguelikePerkType.None ? perkType.ToString() : name)
            : id;
        public RoguelikePerkType PerkType => perkType;
        public string Title => string.IsNullOrWhiteSpace(title) ? name : title;
        public string Description => description;
        public string StatSummary => statSummary;
        public Sprite Icon => icon;
        public PerkRarityDefinition Rarity => rarity;
        public int MaxLevel => Mathf.Max(1, maxLevel);
        public float[] LevelValues => levelValues;
        public float[] SecondaryLevelValues => secondaryLevelValues;

        IPerkRarityData IRoguelikePerkData.Rarity => rarity;

        /// <summary>
        /// Returns the configured primary value for a given perk rank (1-based).
        /// Returns 0 when level <= 0 or no values are configured.
        /// </summary>
        public float GetValueForLevel(int level)
        {
            return GetIndexedValue(levelValues, level);
        }

        /// <summary>
        /// Returns the configured secondary value for a given perk rank (1-based).
        /// Returns 0 when level <= 0 or no secondary values are configured.
        /// </summary>
        public float GetSecondaryValueForLevel(int level)
        {
            return GetIndexedValue(secondaryLevelValues, level);
        }

        /// <summary>
        /// Formats description for UI cards, substituting {0}/{1} if placeholders exist.
        /// </summary>
        public string FormatDescriptionForLevel(int level)
        {
            return FormatTemplateForLevel(description, level);
        }

        /// <summary>
        /// Formats the short stat summary pill for UI cards, substituting {0}/{1} if placeholders exist.
        /// </summary>
        public string FormatStatSummaryForLevel(int level)
        {
            return FormatTemplateForLevel(statSummary, level);
        }

        private string FormatTemplateForLevel(string template, int level)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;

            if (!template.Contains("{0", StringComparison.Ordinal) &&
                !template.Contains("{1", StringComparison.Ordinal))
            {
                return template;
            }

            float primary = GetValueForLevel(level);
            float secondary = GetSecondaryValueForLevel(level);
            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, primary, secondary);
            }
            catch (FormatException)
            {
                return template;
            }
        }

        private static float GetIndexedValue(float[] values, int level)
        {
            if (level <= 0 || values == null || values.Length == 0)
                return 0f;

            int index = Mathf.Clamp(level - 1, 0, values.Length - 1);
            return values[index];
        }

        private void OnValidate()
        {
            maxLevel = Mathf.Max(1, maxLevel);

            if (levelValues == null || levelValues.Length == 0)
            {
                levelValues = new[] { 1f };
            }

            if (string.IsNullOrWhiteSpace(id) && perkType != RoguelikePerkType.None)
            {
                id = perkType.ToString();
            }
            else if (!string.IsNullOrWhiteSpace(id))
            {
                id = id.Trim();
            }
        }
    }
}

