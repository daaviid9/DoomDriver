using System;

namespace DoomDriver.Traffic
{
    public enum LaneChangePhase
    {
        None,
        Signalling,
        Merging
    }

    /// <summary>
    /// Pure lane-change state: blinker first, then a smooth sideways move. It can be cancelled only while
    /// signalling; once the car moves sideways it always finishes.
    /// </summary>
    public struct LaneChangeManeuver
    {
        private float phaseTime;

        public LaneChangePhase Phase { get; private set; }
        public int FromLane { get; private set; }
        public int ToLane { get; private set; }
        /// <summary>True when roadworks ahead leave no choice.</summary>
        public bool IsForced { get; private set; }
        /// <summary>Sideways progress, 0 = old lane, 1 = new lane.</summary>
        public float Progress { get; private set; }

        public bool IsActive => Phase != LaneChangePhase.None;
        public float SignallingTime => Phase == LaneChangePhase.Signalling ? phaseTime : 0f;

        public static LaneChangeManeuver Begin(int fromLane, int toLane, bool isForced)
        {
            return new LaneChangeManeuver
            {
                Phase = LaneChangePhase.Signalling,
                FromLane = fromLane,
                ToLane = toLane,
                IsForced = isForced
            };
        }

        public void TickSignal(float dt)
        {
            if (Phase == LaneChangePhase.Signalling) phaseTime += dt;
        }

        public void StartMerging()
        {
            if (Phase != LaneChangePhase.Signalling) return;
            Phase = LaneChangePhase.Merging;
            phaseTime = 0f;
        }

        /// <summary>Advances the sideways move. Returns true when the car is centered in the new lane.</summary>
        public bool TickMerge(float dt, float mergeSeconds)
        {
            if (Phase != LaneChangePhase.Merging) return false;
            phaseTime += dt;
            Progress = SmoothStep(Math.Min(1f, phaseTime / mergeSeconds));
            return phaseTime >= mergeSeconds;
        }

        public void Cancel()
        {
            if (Phase == LaneChangePhase.Signalling) this = default;
        }

        public static float SmoothStep(float t) => t * t * (3f - 2f * t);
    }
}
