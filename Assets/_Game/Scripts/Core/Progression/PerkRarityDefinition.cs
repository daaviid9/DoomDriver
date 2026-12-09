using UnityEngine;

namespace DoomDriver.Progression
{
    /// <summary>
    /// Data-driven rarity tier for roguelike Algorithm Perks.
    /// Allows designers to tune drop weights, colors, and add new rarity tiers without code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "Rarity_New", menuName = "DoomDriver/Progression/Perk Rarity")]
    public class PerkRarityDefinition : ScriptableObject, IPerkRarityData
    {
        [Header("Identity")]
        [SerializeField] private string rarityId = "common";
        [SerializeField] private string displayName = "Common";

        [Header("Drop Weight")]
        [Tooltip("Relative probability weight used when rolling rarity tiers (e.g., Common 60, Rare 30, Epic 10).")]
        [SerializeField, Min(0f)] private float dropWeight = 60f;

        [Header("Visual Style")]
        [SerializeField] private Color cardColor = new Color(0.58f, 0.64f, 0.72f, 1f);
        [SerializeField] private Sprite frameSprite;
        [SerializeField] private string frameStyle = "Standard";

        public string RarityId => string.IsNullOrWhiteSpace(rarityId) ? name.ToLowerInvariant() : rarityId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public float DropWeight => Mathf.Max(0f, dropWeight);
        public Color CardColor => cardColor;
        public Sprite FrameSprite => frameSprite;
        public string FrameStyle => frameStyle;

        private void OnValidate()
        {
            dropWeight = Mathf.Max(0f, dropWeight);

            if (!string.IsNullOrWhiteSpace(rarityId))
            {
                rarityId = rarityId.Trim().ToLowerInvariant();
            }
        }
    }
}

