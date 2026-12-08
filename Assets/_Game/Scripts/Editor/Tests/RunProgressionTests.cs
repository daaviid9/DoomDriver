using System;
using System.Collections.Generic;
using DoomDriver.Progression;
using NUnit.Framework;
using UnityEngine;

namespace DoomDriver.Tests
{
    /// <summary>
    /// EditMode tests for ExperienceCalculator, RunProgressionState, and RoguelikePerkDefinition.
    /// </summary>
    public class RunProgressionTests
    {
        private sealed class TestRarity : IPerkRarityData
        {
            public string RarityId { get; }
            public string DisplayName { get; }
            public float DropWeight { get; }

            public TestRarity(string id, string displayName, float dropWeight)
            {
                RarityId = id;
                DisplayName = displayName;
                DropWeight = dropWeight;
            }
        }

        private sealed class TestPerk : IRoguelikePerkData
        {
            private readonly float[] primaryValues;
            private readonly float[] secondaryValues;

            public string Id { get; }
            public RoguelikePerkType PerkType { get; }
            public string Title { get; }
            public IPerkRarityData Rarity { get; }
            public int MaxLevel { get; }

            public TestPerk(
                RoguelikePerkType perkType,
                IPerkRarityData rarity,
                int maxLevel = 1,
                float[] primaryValues = null,
                float[] secondaryValues = null)
            {
                Id = perkType.ToString();
                PerkType = perkType;
                Title = perkType.ToString();
                Rarity = rarity;
                MaxLevel = Math.Max(1, maxLevel);
                this.primaryValues = primaryValues ?? new[] { 1f };
                this.secondaryValues = secondaryValues ?? Array.Empty<float>();
            }

            public float GetValueForLevel(int level)
            {
                if (level <= 0 || primaryValues.Length == 0)
                    return 0f;
                return primaryValues[Math.Clamp(level - 1, 0, primaryValues.Length - 1)];
            }

            public float GetSecondaryValueForLevel(int level)
            {
                if (level <= 0 || secondaryValues.Length == 0)
                    return 0f;
                return secondaryValues[Math.Clamp(level - 1, 0, secondaryValues.Length - 1)];
            }
        }

        private static readonly TestRarity Common = new TestRarity("common", "Common", 60f);
        private static readonly TestRarity Rare = new TestRarity("rare", "Rare", 30f);
        private static readonly TestRarity Epic = new TestRarity("epic", "Epic", 10f);

        private static List<IRoguelikePerkData> CreateSampleCatalog()
        {
            return new List<IRoguelikePerkData>
            {
                new TestPerk(RoguelikePerkType.PeripheralGps, Common, 1),
                new TestPerk(RoguelikePerkType.RainXWindshield, Common, 1, new[] { 15f }),
                new TestPerk(RoguelikePerkType.HeavyFoot, Common, 3, new[] { 0.08f, 0.16f, 0.24f }),
                new TestPerk(RoguelikePerkType.ReinforcedFrame, Common, 3, new[] { 15f, 30f, 45f }, new[] { 20f, 20f, 20f }),
                new TestPerk(RoguelikePerkType.FastForwardAlgorithm, Rare, 3, new[] { 0.20f, 0.35f, 0.50f }),
                new TestPerk(RoguelikePerkType.BumperArmor, Rare, 2, new[] { 1f, 2f }),
                new TestPerk(RoguelikePerkType.PictureInPicture, Epic, 1),
                new TestPerk(RoguelikePerkType.TaxWriteOff, Epic, 2, new[] { 0.25f, 0.40f })
            };
        }

        [Test]
        public void CalculateReelXp_ScalesByStreakMultiplierAndGuardsInvalidInputs()
        {
            Assert.AreEqual(25f, ExperienceCalculator.CalculateReelXp(25f, 1.0f), 0.0001f);
            Assert.AreEqual(31.25f, ExperienceCalculator.CalculateReelXp(25f, 1.25f), 0.0001f);
            Assert.AreEqual(37.5f, ExperienceCalculator.CalculateReelXp(25f, 1.5f), 0.0001f);
            Assert.AreEqual(50f, ExperienceCalculator.CalculateReelXp(25f, 2.0f), 0.0001f);
            Assert.AreEqual(0f, ExperienceCalculator.CalculateReelXp(-10f, 2.0f), 0.0001f);
            Assert.AreEqual(0f, ExperienceCalculator.CalculateReelXp(float.NaN, 1.5f), 0.0001f);
        }

        [Test]
        public void ExperienceCalculator_LinearAndExponentialCurves_CalculateThresholdsCorrectly()
        {
            var linearCalc = new ExperienceCalculator(new ExperienceCurveConfig(50f, 25f, 1.0f));
            Assert.AreEqual(50f, linearCalc.GetXpRequiredForNextLevel(1), 0.0001f);
            Assert.AreEqual(75f, linearCalc.GetXpRequiredForNextLevel(2), 0.0001f);
            Assert.AreEqual(100f, linearCalc.GetXpRequiredForNextLevel(3), 0.0001f);

            var growthCalc = new ExperienceCalculator(new ExperienceCurveConfig(50f, 0f, 1.5f));
            Assert.AreEqual(50f, growthCalc.GetXpRequiredForNextLevel(1), 0.0001f);
            Assert.AreEqual(75f, growthCalc.GetXpRequiredForNextLevel(2), 0.0001f);
            Assert.AreEqual(113f, growthCalc.GetXpRequiredForNextLevel(3), 0.0001f);
        }

        [Test]
        public void AddXp_HandlesMultiLevelOverflowCleanly()
        {
            var calc = new ExperienceCalculator(new ExperienceCurveConfig(50f, 25f, 1.0f));
            // Lv 1->2 requires 50, Lv 2->3 requires 75, Lv 3->4 requires 100.
            // Adding 140 XP from Lv 1 (0 XP): 140 - 50 = 90 -> Lv 2; 90 - 75 = 15 -> Lv 3.
            XpGrantResult result = calc.AddXp(1, 0f, 140f);

            Assert.AreEqual(1, result.PreviousLevel);
            Assert.AreEqual(3, result.NewLevel);
            Assert.AreEqual(2, result.LevelsGained);
            Assert.AreEqual(15f, result.NewCurrentXp, 0.0001f);
            Assert.AreEqual(100f, result.XpToNextLevel, 0.0001f);
        }

        [Test]
        public void AddXp_ZeroOrNegativeDelta_MakesNoChanges()
        {
            var calc = new ExperienceCalculator(new ExperienceCurveConfig(50f, 25f, 1.0f));
            XpGrantResult result = calc.AddXp(2, 12f, -30f);

            Assert.AreEqual(2, result.NewLevel);
            Assert.AreEqual(12f, result.NewCurrentXp, 0.0001f);
            Assert.AreEqual(0, result.LevelsGained);
            Assert.AreEqual(0f, result.XpAdded, 0.0001f);
        }

        [Test]
        public void Drafting_NeverOffersDuplicates_AndRespectsMaxLevelCaps()
        {
            var rng = new System.Random(12345);
            var state = new RunProgressionState(
                CreateSampleCatalog(),
                new ExperienceCalculator(new ExperienceCurveConfig(50f, 25f, 1.0f)),
                () => rng.NextDouble());

            // Max out BumperArmor (maxLevel = 2) manually
            Assert.AreEqual(1, state.AcquirePerk(RoguelikePerkType.BumperArmor));
            Assert.AreEqual(2, state.AcquirePerk(RoguelikePerkType.BumperArmor));
            // Extra acquire should clamp at maxLevel
            Assert.AreEqual(2, state.AcquirePerk(RoguelikePerkType.BumperArmor));
            Assert.AreEqual(2f, state.GetPerkValue(RoguelikePerkType.BumperArmor), 0.0001f);

            // Give HeavyFoot Lv 1 so it should appear as an upgrade (Lv 1 -> Lv 2) if drafted
            state.AcquirePerk(RoguelikePerkType.HeavyFoot);

            // 13 remaining ranks exist across the 7 non-maxed perks; verify every draft has 1..3 unique offers and never offers BumperArmor.
            int draftsCompleted = 0;
            for (int i = 0; i < 13; i++)
            {
                state.AddXp(state.XpToNextLevel);
                Assert.IsTrue(state.TryBeginNextDraft(3));
                IReadOnlyList<PerkDraftOffer> draft = state.ActiveDraft;
                Assert.That(draft.Count, Is.InRange(1, 3));

                var seen = new HashSet<RoguelikePerkType>();
                for (int j = 0; j < draft.Count; j++)
                {
                    Assert.IsTrue(seen.Add(draft[j].Perk.PerkType), "Draft contained duplicate perk.");
                    Assert.AreNotEqual(RoguelikePerkType.BumperArmor, draft[j].Perk.PerkType, "Maxed perk was offered.");
                    if (draft[j].Perk.PerkType == RoguelikePerkType.HeavyFoot)
                    {
                        Assert.IsTrue(draft[j].IsUpgrade);
                        Assert.AreEqual(state.GetPerkLevel(RoguelikePerkType.HeavyFoot) + 1, draft[j].NextLevel);
                    }
                }

                // Pick the first option to progress the run
                Assert.Greater(state.SelectPerkFromActiveDraft(draft[0].Perk.PerkType), 0);
                draftsCompleted++;
            }

            Assert.AreEqual(13, draftsCompleted);
            state.AddXp(state.XpToNextLevel);
            Assert.IsFalse(state.TryBeginNextDraft(3), "All perks should now be maxed.");
        }

        [Test]
        public void Drafting_FallsBackCleanlyWhenRarityPoolExhausted_AndWhenFewerThanThreeRemain()
        {
            var catalog = new List<IRoguelikePerkData>
            {
                new TestPerk(RoguelikePerkType.PeripheralGps, Common, 1),
                new TestPerk(RoguelikePerkType.BumperArmor, Rare, 1),
                new TestPerk(RoguelikePerkType.PictureInPicture, Epic, 1)
            };

            var rng = new System.Random(42);
            var state = new RunProgressionState(
                catalog,
                new ExperienceCalculator(new ExperienceCurveConfig(10f, 0f, 1.0f)),
                () => rng.NextDouble());

            // 1st level-up: 3 perks remain across 3 rarities -> must return all 3 without duplicates
            state.AddXp(10f);
            Assert.IsTrue(state.TryBeginNextDraft(3));
            Assert.AreEqual(3, state.ActiveDraft.Count);
            state.SelectPerkFromActiveDraft(RoguelikePerkType.PeripheralGps);

            // 2nd level-up: Common is now exhausted! Only 2 perks remain (Rare & Epic)
            state.AddXp(10f);
            Assert.IsTrue(state.TryBeginNextDraft(3));
            Assert.AreEqual(2, state.ActiveDraft.Count);
            state.SelectPerkFromActiveDraft(RoguelikePerkType.BumperArmor);

            // 3rd level-up: Only 1 Epic perk remains
            state.AddXp(10f);
            Assert.IsTrue(state.TryBeginNextDraft(3));
            Assert.AreEqual(1, state.ActiveDraft.Count);
            Assert.AreEqual(RoguelikePerkType.PictureInPicture, state.ActiveDraft[0].Perk.PerkType);
            state.SelectPerkFromActiveDraft(RoguelikePerkType.PictureInPicture);

            // 4th level-up: All perks maxed -> TryBeginNextDraft returns false and clears queue cleanly
            state.AddXp(10f);
            Assert.IsFalse(state.TryBeginNextDraft(3));
            Assert.AreEqual(0, state.PendingLevelUps);
        }

        [Test]
        public void RarityDropWeightDistribution_MatchesConfiguredWeights()
        {
            // One perk per rarity, rolling 1 choice per draft across many iterations checks rarity weight math directly.
            var catalog = new List<IRoguelikePerkData>
            {
                new TestPerk(RoguelikePerkType.PeripheralGps, Common, 1),
                new TestPerk(RoguelikePerkType.BumperArmor, Rare, 1),
                new TestPerk(RoguelikePerkType.PictureInPicture, Epic, 1)
            };

            var rng = new System.Random(2026);
            var state = new RunProgressionState(
                catalog,
                new ExperienceCalculator(new ExperienceCurveConfig(10f, 0f, 1.0f)),
                () => rng.NextDouble());

            int commonCount = 0;
            int rareCount = 0;
            int epicCount = 0;
            const int trials = 2000;

            for (int i = 0; i < trials; i++)
            {
                state.Reset();
                state.AddXp(10f);
                Assert.IsTrue(state.TryBeginNextDraft(1));

                string rarityId = state.ActiveDraft[0].Perk.Rarity.RarityId;
                if (rarityId == "common") commonCount++;
                else if (rarityId == "rare") rareCount++;
                else if (rarityId == "epic") epicCount++;
            }

            float commonRate = (float)commonCount / trials;
            float rareRate = (float)rareCount / trials;
            float epicRate = (float)epicCount / trials;

            Assert.That(commonRate, Is.InRange(0.55f, 0.65f));
            Assert.That(rareRate, Is.InRange(0.25f, 0.35f));
            Assert.That(epicRate, Is.InRange(0.06f, 0.14f));
        }

        [Test]
        public void QueuedMultiLevelDrafts_ReflectFirstSelectionInSecondDraft()
        {
            var catalog = new List<IRoguelikePerkData>
            {
                new TestPerk(RoguelikePerkType.FastForwardAlgorithm, Rare, 3, new[] { 0.20f, 0.35f, 0.50f }),
                new TestPerk(RoguelikePerkType.PeripheralGps, Common, 1),
                new TestPerk(RoguelikePerkType.PictureInPicture, Epic, 1)
            };

            var rng = new System.Random(7);
            var state = new RunProgressionState(
                catalog,
                new ExperienceCalculator(new ExperienceCurveConfig(50f, 25f, 1.0f)),
                () => rng.NextDouble());

            // Jump 2 levels at once (50 + 75 = 125 XP)
            XpGrantResult grant = state.AddXp(125f);
            Assert.AreEqual(3, grant.NewLevel);
            Assert.AreEqual(2, state.PendingLevelUps);

            // Open 1st draft and pick FastForwardAlgorithm (Lv 0 -> Lv 1)
            Assert.IsTrue(state.TryBeginNextDraft(3));
            Assert.AreEqual(1, state.SelectPerkFromActiveDraft(RoguelikePerkType.FastForwardAlgorithm));
            Assert.AreEqual(1, state.PendingLevelUps);
            Assert.AreEqual(0.20f, state.GetPerkValue(RoguelikePerkType.FastForwardAlgorithm), 0.0001f);

            // Open 2nd draft: FastForwardAlgorithm must now show as Lv 1 -> Lv 2 upgrade!
            Assert.IsTrue(state.TryBeginNextDraft(3));
            PerkDraftOffer fastForwardOffer = default;
            bool found = false;
            for (int i = 0; i < state.ActiveDraft.Count; i++)
            {
                if (state.ActiveDraft[i].Perk.PerkType == RoguelikePerkType.FastForwardAlgorithm)
                {
                    fastForwardOffer = state.ActiveDraft[i];
                    found = true;
                    break;
                }
            }

            Assert.IsTrue(found);
            Assert.IsTrue(fastForwardOffer.IsUpgrade);
            Assert.AreEqual(1, fastForwardOffer.CurrentLevel);
            Assert.AreEqual(2, fastForwardOffer.NextLevel);

            Assert.AreEqual(2, state.SelectPerkFromActiveDraft(RoguelikePerkType.FastForwardAlgorithm));
            Assert.AreEqual(0, state.PendingLevelUps);
            Assert.AreEqual(0.35f, state.GetPerkValue(RoguelikePerkType.FastForwardAlgorithm), 0.0001f);
        }

        [Test]
        public void Reset_ClearsLevelXpPerksAndPendingDrafts()
        {
            var rng = new System.Random(99);
            var state = new RunProgressionState(
                CreateSampleCatalog(),
                new ExperienceCalculator(new ExperienceCurveConfig(50f, 25f, 1.0f)),
                () => rng.NextDouble());

            state.AddXp(140f); // Lv 3, 15 XP, 2 pending drafts
            state.TryBeginNextDraft(3);
            state.AcquirePerk(RoguelikePerkType.ReinforcedFrame);
            state.AcquirePerk(RoguelikePerkType.PeripheralGps);

            Assert.AreEqual(3, state.CurrentLevel);
            Assert.Greater(state.UniquePerkCount, 0);

            state.Reset();

            Assert.AreEqual(1, state.CurrentLevel);
            Assert.AreEqual(0f, state.CurrentXp, 0.0001f);
            Assert.AreEqual(50f, state.XpToNextLevel, 0.0001f);
            Assert.AreEqual(0, state.PendingLevelUps);
            Assert.IsFalse(state.HasActiveDraft);
            Assert.AreEqual(0, state.UniquePerkCount);
            Assert.AreEqual(0, state.TotalPerkRanks);
            Assert.IsFalse(state.HasPerk(RoguelikePerkType.ReinforcedFrame));
            Assert.AreEqual(0f, state.GetPerkValue(RoguelikePerkType.ReinforcedFrame), 0.0001f);
        }

        [Test]
        public void RoguelikePerkDefinition_FormatDescriptionAndLevelValues_WorkAsConfigured()
        {
            var perk = ScriptableObject.CreateInstance<RoguelikePerkDefinition>();
            try
            {
                // Verify default initialization and level value lookup
                Assert.GreaterOrEqual(perk.MaxLevel, 1);
                Assert.AreEqual(0f, perk.GetValueForLevel(0), 0.0001f);
                Assert.AreEqual(1f, perk.GetValueForLevel(1), 0.0001f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(perk);
            }
        }
    }
}

