using System;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Pure C# playback timer and interruption tracker for a single reel session.
    /// Keeps pause/resume progress and uninterrupted-completion rules testable in EditMode.
    /// </summary>
    public sealed class ReelPlaybackTracker
    {
        public const float MinDuration = 0.01f;

        public float Duration { get; private set; }
        public float ElapsedTime { get; private set; }
        public bool HasActiveClip { get; private set; }
        public bool WasInterrupted { get; private set; }
        public bool IsCompleted { get; private set; }

        public float NormalizedProgress =>
            Duration > 0f ? Math.Clamp(ElapsedTime / Duration, 0f, 1f) : 0f;

        public ReelPlaybackTracker(float duration)
        {
            Duration = Math.Max(MinDuration, duration);
        }

        public void SetDuration(float duration)
        {
            Duration = Math.Max(MinDuration, duration);
        }

        /// <summary>
        /// Starts a new clip if none is active, or resumes the existing paused clip.
        /// Returns true when a fresh clip must be selected and started; false when resuming.
        /// </summary>
        public bool BeginOrResume()
        {
            if (!HasActiveClip)
            {
                HasActiveClip = true;
                ElapsedTime = 0f;
                WasInterrupted = false;
                IsCompleted = false;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Pauses playback while preserving elapsed progress and marks the current reel as interrupted.
        /// </summary>
        public void Pause()
        {
            if (!HasActiveClip || IsCompleted)
                return;

            WasInterrupted = true;
        }

        /// <summary>
        /// Advances reel time by deltaTime. Returns true once when the reel completes.
        /// </summary>
        public bool Tick(float deltaTime, out bool withoutInterruption)
        {
            if (!HasActiveClip || IsCompleted || deltaTime <= 0f)
            {
                withoutInterruption = false;
                return false;
            }

            ElapsedTime += deltaTime;
            if (ElapsedTime >= Duration)
            {
                ElapsedTime = Duration;
                IsCompleted = true;
                withoutInterruption = !WasInterrupted;
                return true;
            }

            withoutInterruption = false;
            return false;
        }

        /// <summary>
        /// Prepares tracker state for the next reel after a swipe transition.
        /// If the phone is currently lowered, marks the newly queued reel as paused/interrupted.
        /// </summary>
        public void BeginNextReel(bool isCurrentlyActive)
        {
            HasActiveClip = true;
            ElapsedTime = 0f;
            IsCompleted = false;
            WasInterrupted = !isCurrentlyActive;
        }

        /// <summary>
        /// Clears active clip and timer state when leaving an active delivery.
        /// </summary>
        public void ResetSession()
        {
            HasActiveClip = false;
            ElapsedTime = 0f;
            WasInterrupted = false;
            IsCompleted = false;
        }
    }
}
