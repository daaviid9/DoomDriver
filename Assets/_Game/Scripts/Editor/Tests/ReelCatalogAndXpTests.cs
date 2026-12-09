using System.Collections.Generic;
using DoomDriver.Economy;
using DoomDriver.Phone;
using NUnit.Framework;

namespace DoomDriver.Tests
{
    public class ReelCatalogAndXpTests
    {
        [Test]
        public void XpCalculator_LongerClipsGrantHigherLengthTierMultiplier()
        {
            Assert.AreEqual(1.0f, ReelXpCalculator.GetLengthTierMultiplier(4f), 0.001f);
            Assert.AreEqual(1.25f, ReelXpCalculator.GetLengthTierMultiplier(8f), 0.001f);
            Assert.AreEqual(1.5f, ReelXpCalculator.GetLengthTierMultiplier(14f), 0.001f);
            Assert.AreEqual(1.8f, ReelXpCalculator.GetLengthTierMultiplier(24f), 0.001f);
        }

        [Test]
        public void XpCalculator_AppliesDurationLengthStreakAndSeriesBonus()
        {
            // 4s * 10 XP/s * 1.0 (short) * 1.0 (streak) = 40 XP
            var shortRes = ReelXpCalculator.Calculate(4f, 10f, 1.0f, true);
            Assert.AreEqual(40f, shortRes.FinalXp, 0.01f);
            Assert.IsFalse(shortRes.IsSeriesCompleted);

            // 8s * 10 XP/s * 1.25 (medium) * 1.5 (streak) = 150 XP
            var medRes = ReelXpCalculator.Calculate(8f, 10f, 1.5f, true);
            Assert.AreEqual(150f, medRes.FinalXp, 0.01f);

            // Series completion on final part adds +50% bonus: 100 * 1.5 = 150 XP
            var seriesRes = ReelXpCalculator.Calculate(
                durationSeconds: 10f,
                baseXpPerSecond: 10f,
                streakMultiplier: 1.0f,
                withoutInterruption: true,
                clipXpMultiplier: 1.0f,
                reelTitle: "InThisTown_P3",
                seriesId: "inthistown",
                partIndex: 3,
                totalPartsInSeries: 3,
                seriesCompletionBonusRatio: 0.5f);

            Assert.IsTrue(seriesRes.IsSeriesCompleted);
            // 10s -> 1.25x tier => core = 125, +50% = 187.5 -> rounded 188
            Assert.AreEqual(188f, seriesRes.FinalXp, 0.01f);
        }

        [Test]
        public void CatalogSelector_FiltersLongerReelsByOrderDifficulty()
        {
            var selector = new ReelCatalogSelector();
            var entries = new List<ReelCatalogEntry>
            {
                new ReelCatalogEntry(0, DifficultyLevel.Easy),
                new ReelCatalogEntry(1, DifficultyLevel.Medium),
                new ReelCatalogEntry(2, DifficultyLevel.Hard),
            };

            // On Easy orders, only index 0 is eligible
            for (int i = 0; i < 5; i++)
            {
                int idx = selector.PickNextIndex(entries, DifficultyLevel.Easy, randomOrder: true);
                Assert.AreEqual(0, idx);
            }

            // On Medium orders, index 2 (Hard) must never appear
            for (int i = 0; i < 10; i++)
            {
                int idx = selector.PickNextIndex(entries, DifficultyLevel.Medium, randomOrder: true);
                Assert.LessOrEqual(idx, 1);
            }
        }

        [Test]
        public void CatalogSelector_ContinuesSeriesWhenRollWithinChance()
        {
            var selector = new ReelCatalogSelector();
            var entries = new List<ReelCatalogEntry>
            {
                new ReelCatalogEntry(0, DifficultyLevel.Easy, "town", 1),
                new ReelCatalogEntry(1, DifficultyLevel.Easy, "town", 2),
                new ReelCatalogEntry(2, DifficultyLevel.Easy),
            };

            // Pick part 1 explicitly (intProvider returns 0)
            int first = selector.PickNextIndex(entries, DifficultyLevel.Easy, randomOrder: true, randomIntProvider: _ => 0);
            Assert.AreEqual(0, first);

            // Roll 0.5 <= 0.7 -> must advance to part 2 (index 1)
            int second = selector.PickNextIndex(
                entries,
                DifficultyLevel.Easy,
                randomOrder: true,
                seriesContinuationChance: 0.7f,
                randomIntProvider: _ => 2,
                randomFloat01Provider: () => 0.5f);
            Assert.AreEqual(1, second);
        }
    }
}
