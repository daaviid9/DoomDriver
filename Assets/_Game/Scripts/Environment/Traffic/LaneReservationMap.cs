using System.Collections.Generic;

namespace DoomDriver.Traffic
{
    public enum LaneOccupant
    {
        Static,
        Vehicle,
        Player
    }

    /// <summary>One stretch of road taken by an obstacle, a traffic car or the player.</summary>
    public readonly struct LaneSpan
    {
        public int LaneMask { get; }
        public float MinZ { get; }
        public float MaxZ { get; }
        public float Speed { get; }
        public int OwnerId { get; }
        public LaneOccupant Occupant { get; }
        /// <summary>0 = shared road, -1 / +1 = left / right fork branch.</summary>
        public int Branch { get; }

        public float MidZ => (MinZ + MaxZ) * 0.5f;

        public LaneSpan(int laneMask, float minZ, float maxZ, float speed, int ownerId, LaneOccupant occupant, int branch = 0)
        {
            LaneMask = laneMask;
            MinZ = minZ;
            MaxZ = maxZ;
            Speed = speed;
            OwnerId = ownerId;
            Occupant = occupant;
            Branch = branch;
        }
    }

    /// <summary>
    /// Pure lane-occupancy model shared by moving traffic and static obstacles, rebuilt every frame from live
    /// positions (no allocations after warm-up). Answers who is ahead / behind in a lane and which lanes are free.
    /// </summary>
    public sealed class LaneReservationMap
    {
        public const int NoOwner = 0;

        private readonly List<LaneSpan> spans = new List<LaneSpan>(64);

        public int Count => spans.Count;

        public void Clear() => spans.Clear();

        public void Add(in LaneSpan span)
        {
            if (span.LaneMask != 0) spans.Add(span);
        }

        /// <summary>Nearest occupant ahead of the body in this lane (its middle is in front of the body's middle).</summary>
        public bool TryFindAhead(int lane, float midZ, int branch, int ignoreOwner, out LaneSpan ahead)
        {
            bool found = false;
            ahead = default;
            for (int i = 0; i < spans.Count; i++)
            {
                LaneSpan span = spans[i];
                if (!Matches(span, lane, branch, ignoreOwner) || span.MidZ < midZ) continue;
                if (found && span.MinZ >= ahead.MinZ) continue;

                ahead = span;
                found = true;
            }
            return found;
        }

        public bool TryFindBehind(int lane, float midZ, int branch, int ignoreOwner, out LaneSpan behind)
        {
            bool found = false;
            behind = default;
            for (int i = 0; i < spans.Count; i++)
            {
                LaneSpan span = spans[i];
                if (!Matches(span, lane, branch, ignoreOwner) || span.MidZ >= midZ) continue;
                if (found && span.MaxZ <= behind.MaxZ) continue;

                behind = span;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// Distance from the front bumper to the nearest thing that will not move out of the way
        /// (roadworks, or a car stuck behind them). PositiveInfinity when the lane is open.
        /// </summary>
        public float DistanceToBlock(int lane, float frontZ, int branch, int ignoreOwner, float stuckSpeed)
        {
            float distance = float.PositiveInfinity;
            for (int i = 0; i < spans.Count; i++)
            {
                LaneSpan span = spans[i];
                if (!Matches(span, lane, branch, ignoreOwner)) continue;
                if (span.Occupant == LaneOccupant.Player || span.Speed > stuckSpeed || span.MaxZ < frontZ) continue;

                float gap = span.MinZ > frontZ ? span.MinZ - frontZ : 0f;
                if (gap < distance) distance = gap;
            }
            return distance;
        }

        /// <summary>Lanes with no occupant at all inside the Z range.</summary>
        public int FreeLaneMask(float minZ, float maxZ, int branch = 0, int ignoreOwner = NoOwner)
        {
            int taken = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                LaneSpan span = spans[i];
                if (!Conflicts(span, branch, ignoreOwner) || span.MaxZ < minZ || span.MinZ > maxZ) continue;
                taken |= span.LaneMask;
            }
            return RoadLanes.AllMask & ~taken;
        }

        /// <summary>Lanes blocked by static obstacles inside the Z range.</summary>
        public int StaticLaneMask(float minZ, float maxZ)
        {
            int taken = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                LaneSpan span = spans[i];
                if (span.Occupant != LaneOccupant.Static || span.MaxZ < minZ || span.MinZ > maxZ) continue;
                taken |= span.LaneMask;
            }
            return taken;
        }

        /// <summary>
        /// Lanes blocked by static obstacles or stuck/stopped vehicles inside the Z range.
        /// Ignores the player and normally moving traffic.
        /// </summary>
        public int BlockedLaneMask(float minZ, float maxZ, float stuckSpeed)
        {
            int taken = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                LaneSpan span = spans[i];
                if (span.Occupant == LaneOccupant.Player || span.MaxZ < minZ || span.MinZ > maxZ) continue;
                if (span.Occupant == LaneOccupant.Static || span.Speed <= stuckSpeed)
                {
                    taken |= span.LaneMask;
                }
            }
            return taken;
        }

        private static bool Matches(in LaneSpan span, int lane, int branch, int ignoreOwner)
        {
            return RoadLanes.Contains(span.LaneMask, lane) && Conflicts(span, branch, ignoreOwner);
        }

        // Cars on different fork branches never meet; anything on the shared road (0) concerns everyone.
        private static bool Conflicts(in LaneSpan span, int branch, int ignoreOwner)
        {
            if (ignoreOwner != NoOwner && span.OwnerId == ignoreOwner) return false;
            return span.Branch == 0 || branch == 0 || span.Branch == branch;
        }
    }
}
