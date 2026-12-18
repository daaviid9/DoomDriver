using System.Collections.Generic;
using DoomDriver.Environment;
using NUnit.Framework;

namespace DoomDriver.Tests
{
    public class RoutePlanQueueTests
    {
        private const float ChunkLength = 44.75f;
        private const float InitialLead = 39.5f;
        private const float MinFinalRunway = 130f;

        private static List<RoadChunkType> DrainQueue(RoutePlanQueue queue)
        {
            var items = new List<RoadChunkType>(queue.Count);
            while (queue.Count > 0)
            {
                items.Add(queue.DequeueNext(useDebugSequence: false, debugStraightsBetweenTurns: 1, debugTurnSequence: null, allowDebugFallback: false));
            }
            return items;
        }

        [Test]
        public void ConfigureFromTurns_ShortOrder_ReservesFinalStraightRunwayBeforeFinish()
        {
            var queue = new RoutePlanQueue();
            queue.ConfigureFromTurns(300f, new[] { 1, 2 }, ChunkLength, InitialLead, MinFinalRunway);

            List<RoadChunkType> chunks = DrainQueue(queue);
            int lastTurnIndex = chunks.FindLastIndex(t => t != RoadChunkType.Straight);

            Assert.GreaterOrEqual(lastTurnIndex, 0, "Expected at least one turn to fit on a 300m route.");
            float lastTurnStartZ = InitialLead + lastTurnIndex * ChunkLength;
            Assert.LessOrEqual(lastTurnStartZ, 300f - MinFinalRunway + 0.01f);

            int trailingStraights = chunks.Count - 1 - lastTurnIndex;
            Assert.GreaterOrEqual(trailingStraights, 3);
        }

        [Test]
        public void ConfigureFromTurns_MediumAndHardOrders_FitAllTurnsWithCleanTail()
        {
            foreach ((float dist, int[] turns) in new[]
            {
                (600f, new[] { 1, 2, 1 }),
                (1100f, new[] { 1, 2, 1, 2, 1 })
            })
            {
                var queue = new RoutePlanQueue();
                queue.ConfigureFromTurns(dist, turns, ChunkLength, InitialLead, MinFinalRunway);

                List<RoadChunkType> chunks = DrainQueue(queue);
                int actualTurns = chunks.FindAll(t => t != RoadChunkType.Straight).Count;
                Assert.AreEqual(turns.Length, actualTurns, $"All turns should fit for {dist}m.");

                int lastTurnIndex = chunks.FindLastIndex(t => t != RoadChunkType.Straight);
                float lastTurnStartZ = InitialLead + lastTurnIndex * ChunkLength;
                Assert.LessOrEqual(lastTurnStartZ, dist - MinFinalRunway + 0.01f);
            }
        }

        [Test]
        public void ConfigureFromTurns_TinyOrder_ProducesOnlyStraights()
        {
            var queue = new RoutePlanQueue();
            queue.ConfigureFromTurns(150f, new[] { 1, 2 }, ChunkLength, InitialLead, MinFinalRunway);

            List<RoadChunkType> chunks = DrainQueue(queue);
            Assert.IsFalse(chunks.Exists(t => t != RoadChunkType.Straight));
        }

        [Test]
        public void DequeueNext_DisallowsDebugTurnsWhenFallbackDisabled()
        {
            var queue = new RoutePlanQueue();
            var debugTurns = new[] { RoadChunkType.YFork };

            for (int i = 0; i < 6; i++)
            {
                RoadChunkType next = queue.DequeueNext(useDebugSequence: true, debugStraightsBetweenTurns: 1, debugTurnSequence: debugTurns, allowDebugFallback: false);
                Assert.AreEqual(RoadChunkType.Straight, next);
            }
        }

        [Test]
        public void StripPendingTurns_ReplacesRemainingTurnsWithStraights()
        {
            var queue = new RoutePlanQueue();
            queue.SetRoute(new[] { RoadChunkType.Straight, RoadChunkType.TurnLeft, RoadChunkType.TurnRight });

            queue.StripPendingTurns();

            List<RoadChunkType> chunks = DrainQueue(queue);
            Assert.AreEqual(3, chunks.Count);
            Assert.IsFalse(chunks.Exists(t => t != RoadChunkType.Straight));
        }

        [Test]
        public void TryConsumeLeadingStraight_ConsumesOnlyLeadingStraights()
        {
            var queue = new RoutePlanQueue();
            queue.SetRoute(new[] { RoadChunkType.Straight, RoadChunkType.TurnLeft });

            Assert.IsTrue(queue.TryConsumeLeadingStraight());
            Assert.IsFalse(queue.TryConsumeLeadingStraight());
            Assert.AreEqual(1, queue.Count);
            Assert.AreEqual(RoadChunkType.TurnLeft, queue.DequeueNext(false, 1, null, false));
        }

        [Test]
        public void IsIntersectionSpawnSafe_AndClearanceAdjustment_ProtectIntersectionZone()
        {
            Assert.IsTrue(RoutePlanQueue.IsIntersectionSpawnSafe(spawnZ: 100f, finishZ: 230f, minIntersectionToFinishDistance: 130f));
            Assert.IsFalse(RoutePlanQueue.IsIntersectionSpawnSafe(spawnZ: 100f, finishZ: 229f, minIntersectionToFinishDistance: 130f));
            Assert.IsFalse(RoutePlanQueue.IsIntersectionSpawnSafe(spawnZ: 100f, finishZ: 90f, minIntersectionToFinishDistance: 130f));

            // Finish line landing right on the intersection or right after it gets pushed past chunkStartZ + 130m.
            float onIntersectionAdjust = RoutePlanQueue.CalculateClearanceAdjustment(chunkStartZ: 100f, finishZ: 120f, preIntersectionBuffer: 20f, minIntersectionToFinishDistance: 130f);
            Assert.AreEqual(110f, onIntersectionAdjust, 0.001f);

            float rightAfterAdjust = RoutePlanQueue.CalculateClearanceAdjustment(chunkStartZ: 100f, finishZ: 160f, preIntersectionBuffer: 20f, minIntersectionToFinishDistance: 130f);
            Assert.AreEqual(70f, rightAfterAdjust, 0.001f);

            // Finish line well ahead of or well past the intersection needs zero adjustment.
            Assert.AreEqual(0f, RoutePlanQueue.CalculateClearanceAdjustment(100f, 70f, 20f, 130f), 0.001f);
            Assert.AreEqual(0f, RoutePlanQueue.CalculateClearanceAdjustment(100f, 230f, 20f, 130f), 0.001f);
        }
    }
}

