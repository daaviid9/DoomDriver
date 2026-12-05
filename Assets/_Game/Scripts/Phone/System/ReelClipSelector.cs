using System;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Pure C# helper for choosing the next reel clip index sequentially or randomly without immediate repeats.
    /// </summary>
    public sealed class ReelClipSelector
    {
        public int LastClipIndex { get; private set; } = -1;

        public int PickNextIndex(int clipCount, bool randomOrder, Func<int, int> randomIndexProvider = null)
        {
            if (clipCount <= 0)
            {
                LastClipIndex = -1;
                return -1;
            }

            if (clipCount == 1)
            {
                LastClipIndex = 0;
                return 0;
            }

            int index;
            if (randomOrder)
            {
                Func<int, int> provider = randomIndexProvider ?? DefaultRandomProvider;
                int guard = 0;
                do
                {
                    index = Math.Clamp(provider(clipCount), 0, clipCount - 1);
                    guard++;
                } while (index == LastClipIndex && guard < 16);

                if (index == LastClipIndex)
                {
                    index = (LastClipIndex + 1) % clipCount;
                }
            }
            else
            {
                index = (LastClipIndex + 1) % clipCount;
            }

            LastClipIndex = index;
            return index;
        }

        public void Reset()
        {
            LastClipIndex = -1;
        }

        private static readonly Random FallbackRandom = new Random();

        private static int DefaultRandomProvider(int maxExclusive)
        {
            return FallbackRandom.Next(0, maxExclusive);
        }
    }
}
