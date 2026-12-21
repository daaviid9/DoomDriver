using System;

namespace DoomDriver.Traffic
{
    public enum TurnSignal
    {
        None,
        Left,
        Right,
        Hazard
    }

    /// <summary>Pure blinker timing: lit for the first half of each period, so the first flash is immediate.</summary>
    public static class TurnSignalPattern
    {
        public static bool IsLit(float elapsedSeconds, float flashesPerSecond)
        {
            if (flashesPerSecond <= 0f) return true;
            double phase = Math.Max(0f, elapsedSeconds) * (double)flashesPerSecond;
            return phase - Math.Floor(phase) < 0.5;
        }

        public static TurnSignal Toward(int fromLane, int toLane)
        {
            return toLane < fromLane ? TurnSignal.Left : toLane > fromLane ? TurnSignal.Right : TurnSignal.None;
        }
    }
}
