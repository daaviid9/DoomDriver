using System;
using System.Collections.Generic;

namespace DoomDriver.Progression
{
    public readonly struct PerkDraftOffer
    {
        public IRoguelikePerkData Perk { get; }
        public int CurrentLevel { get; }
        public int NextLevel { get; }
        public bool IsUpgrade => CurrentLevel > 0;

        public PerkDraftOffer(IRoguelikePerkData perk, int currentLevel, int nextLevel)
        {
            Perk = perk;
            CurrentLevel = currentLevel;
            NextLevel = nextLevel;
        }
    }

    /// <summary>
    /// Pure C# run-scoped progression state:
    /// - Current level, XP, and overflow level-up queue
    /// - Owned perk levels and stat lookups
    /// - Weighted 1-of-N rarity drafting without duplicates and with clean pool exhaustion fallback
    /// </summary>
    public sealed class RunProgressionState
    {
        private readonly ExperienceCalculator experienceCalculator;
        private readonly List<IRoguelikePerkData> catalog = new List<IRoguelikePerkData>();
        private readonly Dictionary<RoguelikePerkType, IRoguelikePerkData> catalogByType = new Dictionary<RoguelikePerkType, IRoguelikePerkData>();
        private readonly Dictionary<RoguelikePerkType, int> ownedPerks = new Dictionary<RoguelikePerkType, int>();
        private readonly List<PerkDraftOffer> activeDraft = new List<PerkDraftOffer>();
        private readonly Func<double> nextRandom01;

        public int CurrentLevel { get; private set; } = 1;
        public float CurrentXp { get; private set; }
        public float XpToNextLevel => experienceCalculator.GetXpRequiredForNextLevel(CurrentLevel);
        public float NormalizedXpProgress
        {
            get
            {
                float required = XpToNextLevel;
                return required > 0f ? Math.Clamp(CurrentXp / required, 0f, 1f) : 0f;
            }
        }

        public int PendingLevelUps { get; private set; }
        public bool HasActiveDraft => activeDraft.Count > 0;
        public IReadOnlyList<PerkDraftOffer> ActiveDraft => activeDraft;
        public IReadOnlyDictionary<RoguelikePerkType, int> OwnedPerks => ownedPerks;
        public int UniquePerkCount => ownedPerks.Count;

        public int TotalPerkRanks
        {
            get
            {
                int total = 0;
                foreach (var kvp in ownedPerks)
                    total += kvp.Value;
                return total;
            }
        }

        public RunProgressionState(
            IEnumerable<IRoguelikePerkData> perks = null,
            ExperienceCalculator experienceCalculator = null,
            Func<double> random01Provider = null)
        {
            this.experienceCalculator = experienceCalculator ?? new ExperienceCalculator();
            if (random01Provider != null)
            {
                nextRandom01 = random01Provider;
            }
            else
            {
                var rng = new Random();
                nextRandom01 = () => rng.NextDouble();
            }

            SetCatalog(perks);
        }

        public void SetCatalog(IEnumerable<IRoguelikePerkData> perks)
        {
            catalog.Clear();
            catalogByType.Clear();

            if (perks == null)
                return;

            foreach (var perk in perks)
            {
                if (perk == null || perk.PerkType == RoguelikePerkType.None)
                    continue;

                if (catalogByType.ContainsKey(perk.PerkType))
                    continue;

                catalog.Add(perk);
                catalogByType[perk.PerkType] = perk;
            }
        }

        public void SetExperienceCurve(ExperienceCurveConfig config)
        {
            experienceCalculator.SetConfig(config);
        }

        /// <summary>
        /// Grants XP to the current run, advancing levels and queueing level-up drafts.
        /// </summary>
        public XpGrantResult AddXp(float xpAmount)
        {
            var result = experienceCalculator.AddXp(CurrentLevel, CurrentXp, xpAmount);
            CurrentLevel = result.NewLevel;
            CurrentXp = result.NewCurrentXp;
            PendingLevelUps += result.LevelsGained;
            return result;
        }

        /// <summary>
        /// Opens the next pending 1-of-N draft if none is open yet and at least one eligible perk exists.
        /// Rolling happens lazily when the draft opens so queued multi-level drafts reflect earlier picks.
        /// </summary>
        public bool TryBeginNextDraft(int maxChoices = 3)
        {
            if (activeDraft.Count > 0)
                return true;

            if (PendingLevelUps <= 0)
                return false;

            int safeChoices = Math.Max(1, maxChoices);
            List<PerkDraftOffer> rolled = RollDraftChoices(safeChoices);
            if (rolled.Count == 0)
            {
                // No eligible perks remain in the catalog; clear queued drafts cleanly.
                PendingLevelUps = 0;
                return false;
            }

            activeDraft.AddRange(rolled);
            return true;
        }

        /// <summary>
        /// Applies the player's choice from the active draft, updates owned perk rank, and closes the draft.
        /// Returns the new perk rank, or 0 if the selection was invalid.
        /// </summary>
        public int SelectPerkFromActiveDraft(RoguelikePerkType perkType)
        {
            if (activeDraft.Count == 0)
                return 0;

            bool offered = false;
            for (int i = 0; i < activeDraft.Count; i++)
            {
                if (activeDraft[i].Perk.PerkType == perkType)
                {
                    offered = true;
                    break;
                }
            }

            if (!offered)
                return 0;

            int newLevel = AcquirePerkInternal(perkType);
            if (newLevel <= 0)
                return 0;

            activeDraft.Clear();
            if (PendingLevelUps > 0)
                PendingLevelUps--;

            return newLevel;
        }

        /// <summary>
        /// Directly acquires or upgrades a perk (useful for tests or non-draft sources).
        /// </summary>
        public int AcquirePerk(RoguelikePerkType perkType)
        {
            return AcquirePerkInternal(perkType);
        }

        public bool HasPerk(RoguelikePerkType perkType)
        {
            return GetPerkLevel(perkType) > 0;
        }

        public int GetPerkLevel(RoguelikePerkType perkType)
        {
            return ownedPerks.TryGetValue(perkType, out int level) ? level : 0;
        }

        public float GetPerkValue(RoguelikePerkType perkType)
        {
            int level = GetPerkLevel(perkType);
            if (level <= 0 || !catalogByType.TryGetValue(perkType, out var perk))
                return 0f;

            return perk.GetValueForLevel(level);
        }

        public float GetPerkSecondaryValue(RoguelikePerkType perkType)
        {
            int level = GetPerkLevel(perkType);
            if (level <= 0 || !catalogByType.TryGetValue(perkType, out var perk))
                return 0f;

            return perk.GetSecondaryValueForLevel(level);
        }

        public void Reset()
        {
            CurrentLevel = 1;
            CurrentXp = 0f;
            PendingLevelUps = 0;
            ownedPerks.Clear();
            activeDraft.Clear();
        }

        private int AcquirePerkInternal(RoguelikePerkType perkType)
        {
            if (perkType == RoguelikePerkType.None || !catalogByType.TryGetValue(perkType, out var perk))
                return 0;

            int currentLevel = GetPerkLevel(perkType);
            int maxLevel = Math.Max(1, perk.MaxLevel);
            if (currentLevel >= maxLevel)
                return currentLevel;

            int nextLevel = currentLevel + 1;
            ownedPerks[perkType] = nextLevel;
            return nextLevel;
        }

        private List<PerkDraftOffer> RollDraftChoices(int maxChoices)
        {
            var eligible = new List<IRoguelikePerkData>(catalog.Count);
            for (int i = 0; i < catalog.Count; i++)
            {
                var perk = catalog[i];
                if (GetPerkLevel(perk.PerkType) < Math.Max(1, perk.MaxLevel))
                {
                    eligible.Add(perk);
                }
            }

            int pickCount = Math.Min(maxChoices, eligible.Count);
            var offers = new List<PerkDraftOffer>(pickCount);

            for (int slot = 0; slot < pickCount; slot++)
            {
                IRoguelikePerkData picked = PickWeightedPerk(eligible);
                if (picked == null)
                    break;

                eligible.Remove(picked);
                int currentLevel = GetPerkLevel(picked.PerkType);
                offers.Add(new PerkDraftOffer(picked, currentLevel, currentLevel + 1));
            }

            return offers;
        }

        private IRoguelikePerkData PickWeightedPerk(List<IRoguelikePerkData> eligible)
        {
            if (eligible.Count == 0)
                return null;

            // Gather distinct rarities currently present in the remaining eligible pool.
            var rarities = new List<IPerkRarityData>();
            var rarityKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < eligible.Count; i++)
            {
                var rarity = eligible[i].Rarity;
                string key = GetRarityKey(rarity);
                if (rarityKeys.Add(key))
                {
                    rarities.Add(rarity);
                }
            }

            string chosenRarityKey = PickWeightedRarityKey(rarities);

            // Collect eligible perks matching the chosen rarity.
            var matching = new List<IRoguelikePerkData>();
            for (int i = 0; i < eligible.Count; i++)
            {
                if (string.Equals(GetRarityKey(eligible[i].Rarity), chosenRarityKey, StringComparison.OrdinalIgnoreCase))
                {
                    matching.Add(eligible[i]);
                }
            }

            // Fallback safety: if matching is empty for any reason, pick from all remaining eligible perks.
            List<IRoguelikePerkData> pool = matching.Count > 0 ? matching : eligible;
            int chosenIndex = NextRandomIndex(pool.Count);
            return pool[chosenIndex];
        }

        private string PickWeightedRarityKey(List<IPerkRarityData> rarities)
        {
            float totalWeight = 0f;
            for (int i = 0; i < rarities.Count; i++)
            {
                float w = rarities[i] != null ? MathF.Max(0f, rarities[i].DropWeight) : 0f;
                totalWeight += w;
            }

            // If all remaining rarities have 0 weight (or null rarity), fall back to uniform selection across remaining tiers.
            if (totalWeight <= 0f)
            {
                int fallbackIndex = NextRandomIndex(rarities.Count);
                return GetRarityKey(rarities[fallbackIndex]);
            }

            double roll = Sample01() * totalWeight;
            float cumulative = 0f;

            for (int i = 0; i < rarities.Count; i++)
            {
                float w = rarities[i] != null ? MathF.Max(0f, rarities[i].DropWeight) : 0f;
                if (w <= 0f)
                    continue;

                cumulative += w;
                if (roll < cumulative)
                    return GetRarityKey(rarities[i]);
            }

            return GetRarityKey(rarities[rarities.Count - 1]);
        }

        private static string GetRarityKey(IPerkRarityData rarity)
        {
            return rarity != null && !string.IsNullOrWhiteSpace(rarity.RarityId)
                ? rarity.RarityId
                : "__default__";
        }

        private int NextRandomIndex(int count)
        {
            if (count <= 1)
                return 0;

            int index = (int)(Sample01() * count);
            return Math.Clamp(index, 0, count - 1);
        }

        private double Sample01()
        {
            double value = nextRandom01();
            if (double.IsNaN(value) || double.IsInfinity(value))
                return 0.0;

            if (value < 0.0) return 0.0;
            if (value >= 1.0) return 0.999999999;
            return value;
        }
    }
}

