using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.Environment
{
    /// <summary>
    /// Pure C# route sequence planner for EnvironmentSpawner.
    /// Manages the upcoming road chunk queue, turn-based route generation,
    /// recalculation chunk injection, and debug fallback sequences.
    /// </summary>
    public class RoutePlanQueue
    {
        private readonly Queue<RoadChunkType> plannedRouteQueue = new Queue<RoadChunkType>();
        private int debugTurnIndex = 0;
        private int currentStraightCounter = 0;

        public int Count => plannedRouteQueue.Count;
        public int DebugTurnIndex => debugTurnIndex;

        public void Clear()
        {
            plannedRouteQueue.Clear();
        }

        public void ResetAll()
        {
            plannedRouteQueue.Clear();
            currentStraightCounter = 0;
            debugTurnIndex = 0;
        }

        public void SetRoute(IEnumerable<RoadChunkType> routeSequence)
        {
            plannedRouteQueue.Clear();
            if (routeSequence == null) return;

            foreach (var chunkType in routeSequence)
            {
                plannedRouteQueue.Enqueue(chunkType);
            }
        }

        public const float DefaultMinFinalStraightDistance = 130f;

        public void ConfigureFromTurns(
            float totalDistance,
            int[] turnSequence,
            float defaultChunkLength,
            float initialLeadDistance = 0f,
            float minFinalStraightDistance = DefaultMinFinalStraightDistance)
        {
            plannedRouteQueue.Clear();

            float chunkLen = Mathf.Max(1f, defaultChunkLength);
            float lead = Mathf.Max(0f, initialLeadDistance);
            float reservedTail = Mathf.Max(chunkLen, minFinalStraightDistance);

            if (turnSequence == null || turnSequence.Length == 0)
            {
                int chunkCount = Mathf.Max(3, Mathf.CeilToInt(Mathf.Max(0f, totalDistance - lead) / chunkLen) + 2);
                for (int i = 0; i < chunkCount; i++)
                {
                    plannedRouteQueue.Enqueue(RoadChunkType.Straight);
                }
                return;
            }

            // Ensure the last turn starts at least reservedTail meters before totalDistance
            // so the intersection, turn maneuver, and post-turn straight runway clear the finish line.
            float maxLastTurnStartZ = totalDistance - reservedTail;
            float turnableSpan = maxLastTurnStartZ - lead;
            int slotsBeforeLastTurn = Mathf.FloorToInt(turnableSpan / chunkLen);

            int fittedTurns = 0;
            if (slotsBeforeLastTurn >= 1)
            {
                // Each turn needs at least 1 straight chunk before it: k turns require 2k - 1 slots before the last turn starts.
                int maxPossibleTurns = (slotsBeforeLastTurn + 1) / 2;
                fittedTurns = Mathf.Min(turnSequence.Length, maxPossibleTurns);
            }

            if (fittedTurns <= 0)
            {
                int fallbackCount = Mathf.Max(3, Mathf.CeilToInt(Mathf.Max(0f, totalDistance - lead) / chunkLen) + 2);
                for (int i = 0; i < fallbackCount; i++)
                {
                    plannedRouteQueue.Enqueue(RoadChunkType.Straight);
                }
                return;
            }

            int chunksPerTurn = Mathf.Max(1, (slotsBeforeLastTurn - (fittedTurns - 1)) / fittedTurns);

            int plannedChunks = 0;
            for (int t = 0; t < fittedTurns; t++)
            {
                for (int s = 0; s < chunksPerTurn; s++)
                {
                    plannedRouteQueue.Enqueue(RoadChunkType.Straight);
                    plannedChunks++;
                }

                RoadChunkType turnType = turnSequence[t] switch
                {
                    1 => RoadChunkType.TurnLeft,
                    2 => RoadChunkType.TurnRight,
                    _ => RoadChunkType.Straight
                };
                plannedRouteQueue.Enqueue(turnType);
                plannedChunks++;
            }

            int remainingChunksNeeded = Mathf.CeilToInt(Mathf.Max(0f, totalDistance - lead) / chunkLen) - plannedChunks;
            int minTailChunks = Mathf.CeilToInt(reservedTail / chunkLen);
            int tailStraightChunks = Mathf.Max(minTailChunks, remainingChunksNeeded) + 2;

            for (int s = 0; s < tailStraightChunks; s++)
            {
                plannedRouteQueue.Enqueue(RoadChunkType.Straight);
            }
        }

        public bool TryConsumeLeadingStraight()
        {
            if (plannedRouteQueue.Count > 0 && plannedRouteQueue.Peek() == RoadChunkType.Straight)
            {
                plannedRouteQueue.Dequeue();
                return true;
            }
            return false;
        }

        public void StripPendingTurns()
        {
            if (plannedRouteQueue.Count == 0) return;

            int count = plannedRouteQueue.Count;
            for (int i = 0; i < count; i++)
            {
                plannedRouteQueue.Dequeue();
                plannedRouteQueue.Enqueue(RoadChunkType.Straight);
            }
        }

        public static bool IsIntersectionSpawnSafe(float spawnZ, float finishZ, float minIntersectionToFinishDistance)
        {
            return (finishZ - spawnZ) >= minIntersectionToFinishDistance;
        }

        public static float CalculateClearanceAdjustment(
            float chunkStartZ,
            float finishZ,
            float preIntersectionBuffer,
            float minIntersectionToFinishDistance)
        {
            if (finishZ >= chunkStartZ - preIntersectionBuffer && finishZ < chunkStartZ + minIntersectionToFinishDistance)
            {
                return (chunkStartZ + minIntersectionToFinishDistance) - finishZ;
            }

            return 0f;
        }

        public void PrependRecalculationChunks(int extraStraightChunks)
        {
            var existingList = new List<RoadChunkType>(plannedRouteQueue);
            plannedRouteQueue.Clear();

            for (int i = 0; i < extraStraightChunks; i++)
            {
                plannedRouteQueue.Enqueue(RoadChunkType.Straight);
            }

            for (int i = 0; i < existingList.Count; i++)
            {
                plannedRouteQueue.Enqueue(existingList[i]);
            }
        }

        public RoadChunkType DequeueNext(
            bool useDebugSequence,
            int debugStraightsBetweenTurns,
            RoadChunkType[] debugTurnSequence,
            bool allowDebugFallback = true)
        {
            if (plannedRouteQueue.Count > 0)
            {
                return plannedRouteQueue.Dequeue();
            }

            if (useDebugSequence && allowDebugFallback)
            {
                if (currentStraightCounter < debugStraightsBetweenTurns)
                {
                    currentStraightCounter++;
                    return RoadChunkType.Straight;
                }

                currentStraightCounter = 0;
                if (debugTurnSequence != null && debugTurnSequence.Length > 0)
                {
                    RoadChunkType turn = debugTurnSequence[debugTurnIndex % debugTurnSequence.Length];
                    debugTurnIndex++;
                    return turn;
                }
            }

            return RoadChunkType.Straight;
        }

        public bool TryGetQueuedTurnDistance(float nextSpawnZ, float carZ, float defaultChunkLength, out float distanceMeters)
        {
            distanceMeters = 0f;
            if (plannedRouteQueue.Count == 0) return false;

            int straightCount = 0;
            foreach (var chunkType in plannedRouteQueue)
            {
                if (chunkType != RoadChunkType.Straight)
                {
                    const float defaultIntersectionCenterZ = 19f;
                    distanceMeters = Mathf.Max(0f, (nextSpawnZ - carZ) + (straightCount * defaultChunkLength) + defaultIntersectionCenterZ);
                    return true;
                }
                straightCount++;
            }

            return false;
        }
    }
}

