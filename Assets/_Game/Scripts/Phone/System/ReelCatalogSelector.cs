using System;
using System.Collections.Generic;
using DoomDriver.Economy;

namespace DoomDriver.Phone
{
    public readonly struct ReelCatalogEntry
    {
        public readonly int Index;
        public readonly DifficultyLevel MinDifficulty;
        public readonly string SeriesId;
        public readonly int PartIndex;

        public ReelCatalogEntry(int index, DifficultyLevel minDifficulty, string seriesId = "", int partIndex = 0)
        {
            Index = index;
            MinDifficulty = minDifficulty;
            SeriesId = seriesId ?? string.Empty;
            PartIndex = partIndex;
        }
    }

    /// <summary>
    /// Pure C# selector that filters eligible reels by active delivery difficulty,
    /// avoids immediate repeats, and chains multi-part series with a configurable probability.
    /// </summary>
    public sealed class ReelCatalogSelector
    {
        public const float DefaultSeriesContinuationChance = 0.7f;

        private readonly ReelClipSelector fallbackSelector = new ReelClipSelector();
        private readonly List<int> eligibleIndices = new List<int>();
        private readonly List<int> shuffleBag = new List<int>();
        private DifficultyLevel? lastBagDifficulty;
        private int lastBagEntryCount = -1;
        private string activeSeriesId = string.Empty;
        private int lastPartIndex = 0;
        private int lastSelectedIndex = -1;

        public string ActiveSeriesId => activeSeriesId;
        public int LastPartIndex => lastPartIndex;
        public int LastSelectedIndex => lastSelectedIndex;

        public int PickNextIndex(
            IReadOnlyList<ReelCatalogEntry> entries,
            DifficultyLevel activeDifficulty,
            bool randomOrder = true,
            float seriesContinuationChance = DefaultSeriesContinuationChance,
            Func<int, int> randomIntProvider = null,
            Func<float> randomFloat01Provider = null)
        {
            if (entries == null || entries.Count == 0)
            {
                Reset();
                return -1;
            }

            // 1. Try continuing active series (e.g. 70% chance) if next part exists and is eligible
            if (!string.IsNullOrEmpty(activeSeriesId))
            {
                int nextPartIndex = FindNextSeriesPart(entries, activeSeriesId, lastPartIndex + 1, activeDifficulty);
                if (nextPartIndex >= 0)
                {
                    float roll = randomFloat01Provider != null ? randomFloat01Provider() : (float)FallbackRandom.NextDouble();
                    if (roll <= Math.Clamp(seriesContinuationChance, 0f, 1f))
                    {
                        ReelCatalogEntry nextEntry = entries[nextPartIndex];
                        shuffleBag.Remove(nextPartIndex);
                        SelectEntry(nextEntry);
                        return nextEntry.Index;
                    }
                }
            }

            // 2. Build eligible pool matching current order difficulty (fallback to all entries if pool empty)
            eligibleIndices.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].MinDifficulty <= activeDifficulty)
                {
                    eligibleIndices.Add(i);
                }
            }

            if (eligibleIndices.Count == 0)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    eligibleIndices.Add(i);
                }
            }

            // 3. Pick from eligible pool using a Fisher-Yates shuffle bag so every reel plays before repeating
            int pickedPos;
            if (eligibleIndices.Count == 1)
            {
                pickedPos = eligibleIndices[0];
            }
            else if (randomOrder)
            {
                Func<int, int> intProvider = randomIntProvider ?? DefaultIntProvider;

                if (shuffleBag.Count == 0 || lastBagDifficulty != activeDifficulty || lastBagEntryCount != entries.Count)
                {
                    RefillShuffleBag(eligibleIndices, entries, intProvider);
                    lastBagDifficulty = activeDifficulty;
                    lastBagEntryCount = entries.Count;
                }

                pickedPos = shuffleBag[shuffleBag.Count - 1];
                shuffleBag.RemoveAt(shuffleBag.Count - 1);
            }
            else
            {
                int subIdx = fallbackSelector.PickNextIndex(eligibleIndices.Count, false);
                pickedPos = eligibleIndices[subIdx >= 0 ? subIdx : 0];
            }

            ReelCatalogEntry chosen = entries[pickedPos];
            SelectEntry(chosen);
            return chosen.Index;
        }

        private void RefillShuffleBag(List<int> pool, IReadOnlyList<ReelCatalogEntry> entries, Func<int, int> intProvider)
        {
            shuffleBag.Clear();
            for (int i = 0; i < pool.Count; i++)
            {
                shuffleBag.Add(pool[i]);
            }

            // Fisher-Yates shuffle
            for (int i = shuffleBag.Count - 1; i > 0; i--)
            {
                int j = Math.Clamp(intProvider(i + 1), 0, i);
                int tmp = shuffleBag[i];
                shuffleBag[i] = shuffleBag[j];
                shuffleBag[j] = tmp;
            }

            // Avoid immediate repeat across bag boundaries (last element is popped first)
            if (shuffleBag.Count > 1 && entries[shuffleBag[shuffleBag.Count - 1]].Index == lastSelectedIndex)
            {
                int swapIdx = 0;
                int tmp = shuffleBag[shuffleBag.Count - 1];
                shuffleBag[shuffleBag.Count - 1] = shuffleBag[swapIdx];
                shuffleBag[swapIdx] = tmp;
            }
        }

        public void Reset()
        {
            activeSeriesId = string.Empty;
            lastPartIndex = 0;
            lastSelectedIndex = -1;
            shuffleBag.Clear();
            lastBagDifficulty = null;
            lastBagEntryCount = -1;
            fallbackSelector.Reset();
        }

        private void SelectEntry(ReelCatalogEntry chosen)
        {
            lastSelectedIndex = chosen.Index;
            activeSeriesId = chosen.SeriesId;
            lastPartIndex = chosen.PartIndex;
        }

        private static int FindNextSeriesPart(
            IReadOnlyList<ReelCatalogEntry> entries,
            string seriesId,
            int targetPartIndex,
            DifficultyLevel activeDifficulty)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].SeriesId == seriesId &&
                    entries[i].PartIndex == targetPartIndex &&
                    entries[i].MinDifficulty <= activeDifficulty)
                {
                    return i;
                }
            }
            return -1;
        }

        private static readonly Random FallbackRandom = new Random();
        private static int DefaultIntProvider(int maxExclusive) => FallbackRandom.Next(0, maxExclusive);
    }
}
