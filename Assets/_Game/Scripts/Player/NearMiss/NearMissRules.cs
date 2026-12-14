using System;

namespace DoomDriver.NearMiss
{
    public enum NearMissTier
    {
        None = 0,
        Close = 1,
        Razor = 2
    }

    /// <summary>Why an approach did or did not count (for logs / tuning).</summary>
    public enum NearMissVerdict
    {
        Counted = 0,
        NeverOnPath = 1,
        Collision = 2,
        EscapedTooEarly = 3,
        TooSlow = 4
    }

    /// <summary>Immutable detection tunables (built from NearMissConfig).</summary>
    public readonly struct NearMissDetectionSettings
    {
        public float ThreatWindowSeconds { get; }
        public float MinPathOverlap { get; }
        public float CloseEscapeSeconds { get; }
        public float RazorEscapeSeconds { get; }
        public float MinSpeed { get; }

        public NearMissDetectionSettings(
            float threatWindowSeconds,
            float minPathOverlap,
            float closeEscapeSeconds,
            float razorEscapeSeconds,
            float minSpeed)
        {
            if (threatWindowSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(threatWindowSeconds));
            if (minPathOverlap < 0f) throw new ArgumentOutOfRangeException(nameof(minPathOverlap));
            if (closeEscapeSeconds <= 0f || closeEscapeSeconds > threatWindowSeconds) throw new ArgumentOutOfRangeException(nameof(closeEscapeSeconds));
            if (razorEscapeSeconds < 0f || razorEscapeSeconds > closeEscapeSeconds) throw new ArgumentOutOfRangeException(nameof(razorEscapeSeconds));
            if (minSpeed < 0f) throw new ArgumentOutOfRangeException(nameof(minSpeed));

            ThreatWindowSeconds = threatWindowSeconds;
            MinPathOverlap = minPathOverlap;
            CloseEscapeSeconds = closeEscapeSeconds;
            RazorEscapeSeconds = razorEscapeSeconds;
            MinSpeed = minSpeed;
        }
    }

    /// <summary>
    /// Pure near-miss geometry (no MonoBehaviour, EditMode-testable).
    /// A near-miss = the obstacle was on the player's straight-ahead path (the car's width projected
    /// forward overlaps the obstacle's hitbox by at least MinPathOverlap, inside the reaction window),
    /// the player left that path without hitting it, and did so late. The metric is TIME: how many
    /// seconds before bumper contact (player front reaches obstacle rear) the player fully left the path.
    /// </summary>
    public static class NearMissRules
    {
        /// <summary>Side-to-side gap between body edges. Negative = the bodies overlap on X by that much.</summary>
        public static float LateralGap(float playerX, float playerHalfWidth, float obstacleX, float obstacleHalfWidth)
        {
            return Math.Abs(obstacleX - playerX) - (playerHalfWidth + obstacleHalfWidth);
        }

        /// <summary>Distance along Z from the player's front bumper to the obstacle's rear. Positive = still ahead.</summary>
        public static float BumperGap(float playerFrontZ, float obstacleRearZ)
        {
            return obstacleRearZ - playerFrontZ;
        }

        /// <summary>
        /// True when the obstacle is ahead within the reaction window (time to bumper contact) and the
        /// player's straight-ahead path overlaps its hitbox by at least the minimum overlap.
        /// </summary>
        public static bool IsOnPath(in NearMissDetectionSettings settings, float bumperGap, float forwardSpeed, float lateralGap)
        {
            if (bumperGap <= 0f || forwardSpeed <= 0f) return false;
            if (lateralGap >= 0f || -lateralGap < settings.MinPathOverlap) return false;

            return bumperGap <= forwardSpeed * settings.ThreatWindowSeconds;
        }

        /// <summary>Where between the previous sample (0) and the current one (1) a linearly changing value hit zero.</summary>
        public static float ZeroCrossingFraction(float previous, float current)
        {
            float delta = previous - current;
            if (Math.Abs(delta) < 1e-6f) return 1f;

            float fraction = previous / delta;
            return fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
        }

        public static float Interpolate(float previous, float current, float fraction)
        {
            return previous + (current - previous) * fraction;
        }

        /// <summary>Final verdict at bumper contact.</summary>
        public static NearMissVerdict Judge(
            in NearMissDetectionSettings settings,
            bool wasOnPath,
            bool hasEscaped,
            float escapeSecondsBeforeContact,
            float contactGap,
            float forwardSpeed,
            out NearMissTier tier)
        {
            tier = NearMissTier.None;

            if (!wasOnPath) return NearMissVerdict.NeverOnPath;
            if (!hasEscaped || contactGap < 0f) return NearMissVerdict.Collision;
            if (forwardSpeed < settings.MinSpeed) return NearMissVerdict.TooSlow;
            if (escapeSecondsBeforeContact > settings.CloseEscapeSeconds) return NearMissVerdict.EscapedTooEarly;

            tier = escapeSecondsBeforeContact <= settings.RazorEscapeSeconds ? NearMissTier.Razor : NearMissTier.Close;
            return NearMissVerdict.Counted;
        }
    }

    /// <summary>Result of feeding one frame sample into a NearMissApproach.</summary>
    public readonly struct NearMissEvaluation
    {
        public bool IsResolved { get; }
        public NearMissVerdict Verdict { get; }
        public NearMissTier Tier { get; }
        /// <summary>Seconds between fully leaving the path and bumper contact (NaN if never escaped).</summary>
        public float EscapeSecondsBeforeContact { get; }
        public float ContactGap { get; }

        public NearMissEvaluation(bool isResolved, NearMissVerdict verdict, NearMissTier tier, float escapeSecondsBeforeContact, float contactGap)
        {
            IsResolved = isResolved;
            Verdict = verdict;
            Tier = tier;
            EscapeSecondsBeforeContact = escapeSecondsBeforeContact;
            ContactGap = contactGap;
        }

        public static readonly NearMissEvaluation Pending =
            new NearMissEvaluation(false, NearMissVerdict.NeverOnPath, NearMissTier.None, float.NaN, float.NaN);
    }

    /// <summary>
    /// Pure per-obstacle state machine, fed one sample per frame while the obstacle approaches.
    /// Tracks whether it was ever on the player's path, interpolates the exact moment the player fully
    /// left the path (re-entering resets it) and the exact bumper-contact moment, then resolves once.
    /// </summary>
    public struct NearMissApproach
    {
        private bool hasPrevious;
        private bool wasOnPath;
        private bool hasEscaped;
        private float escapeTime;
        private float previousTime;
        private float previousBumperGap;
        private float previousLateralGap;

        public float LastSampleTime => previousTime;

        public NearMissEvaluation Sample(in NearMissDetectionSettings settings, float time, float bumperGap, float lateralGap, float forwardSpeed)
        {
            if (bumperGap <= 0f)
            {
                return hasPrevious
                    ? ResolveContact(settings, time, bumperGap, lateralGap, forwardSpeed)
                    : new NearMissEvaluation(true, NearMissVerdict.NeverOnPath, NearMissTier.None, float.NaN, lateralGap);
            }

            if (NearMissRules.IsOnPath(settings, bumperGap, forwardSpeed, lateralGap))
            {
                wasOnPath = true;
                hasEscaped = false;
            }
            else if (lateralGap < 0f)
            {
                // Still (partly) on a collision course: any earlier escape no longer counts.
                hasEscaped = false;
            }
            else if (wasOnPath && !hasEscaped)
            {
                MarkEscape(time, lateralGap);
            }

            Remember(time, bumperGap, lateralGap);
            return NearMissEvaluation.Pending;
        }

        private NearMissEvaluation ResolveContact(in NearMissDetectionSettings settings, float time, float bumperGap, float lateralGap, float forwardSpeed)
        {
            float t = NearMissRules.ZeroCrossingFraction(previousBumperGap, bumperGap);
            float contactTime = NearMissRules.Interpolate(previousTime, time, t);
            float contactGap = NearMissRules.Interpolate(previousLateralGap, lateralGap, t);

            // The escape can also happen inside the last frame, just before contact.
            if (wasOnPath && !hasEscaped && contactGap >= 0f) MarkEscape(time, lateralGap);

            float escapeSeconds = hasEscaped ? Math.Max(0f, contactTime - escapeTime) : float.NaN;
            NearMissVerdict verdict = NearMissRules.Judge(settings, wasOnPath, hasEscaped, escapeSeconds, contactGap, forwardSpeed, out NearMissTier tier);
            return new NearMissEvaluation(true, verdict, tier, escapeSeconds, contactGap);
        }

        private void MarkEscape(float time, float lateralGap)
        {
            escapeTime = hasPrevious && previousLateralGap < 0f
                ? NearMissRules.Interpolate(previousTime, time, NearMissRules.ZeroCrossingFraction(previousLateralGap, lateralGap))
                : time;
            hasEscaped = true;
        }

        private void Remember(float time, float bumperGap, float lateralGap)
        {
            hasPrevious = true;
            previousTime = time;
            previousBumperGap = bumperGap;
            previousLateralGap = lateralGap;
        }
    }
}
