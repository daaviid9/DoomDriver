using DoomDriver.Economy;
using UnityEngine;

namespace DoomDriver.Progression
{
    public sealed class MonetizedBrainrotEffect : IDeliveryLifecyclePerkEffect
    {
        public const float MaxPayoutPerDelivery = 8.0f;

        private float payoutPerReel;
        private float pendingPayout;
        private bool isActive;

        public RoguelikePerkType PerkType => RoguelikePerkType.MonetizedBrainrot;
        public float PendingPayout => pendingPayout;

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            isActive = newLevel > 0 && primaryValue > 0f;
            payoutPerReel = Mathf.Max(0f, primaryValue);
        }

        public void HandleReelCompleted()
        {
            if (!isActive || payoutPerReel <= 0f) return;

            float remaining = Mathf.Max(0f, MaxPayoutPerDelivery - pendingPayout);
            if (remaining <= 0f) return;

            float added = Mathf.Min(payoutPerReel, remaining);
            pendingPayout += added;
            Debug.Log($"<color=#34D399>[MonetizedBrainrot]</color> Reel banked +{added:F2}€ (pending {pendingPayout:F2}/{MaxPayoutPerDelivery:F2}€ — paid on delivery).");
        }

        public void HandleDeliveryCompleted()
        {
            if (pendingPayout <= 0f) return;

            float payout = Mathf.Round(pendingPayout * 100f) / 100f;
            pendingPayout = 0f;

            if (WalletManager.Instance != null)
            {
                WalletManager.Instance.AddFunds(payout);
            }

            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.RecordBonusEarnings(payout);
            }

            Debug.Log($"<color=#34D399>[MonetizedBrainrot]</color> Delivery completed — paid out +{payout:F2}€!");
        }

        public void OnDeliveryStarted()
        {
            pendingPayout = 0f;
        }

        public void OnDeliveryEnded()
        {
            pendingPayout = 0f;
        }

        public void OnReset()
        {
            isActive = false;
            payoutPerReel = 0f;
            pendingPayout = 0f;
        }
    }

    public sealed class PostReelAdrenalineEffect : ITickablePerkEffect, IDeliveryLifecyclePerkEffect
    {
        private const float AdrenalineTimerScale = 0.7f;

        private readonly WorldSpeedController speedController;
        private readonly DeliveryProgressTracker progressTracker;

        private bool isActive;
        private float durationSeconds;
        private float speedBoostPercent;
        private float remainingTimer;

        public RoguelikePerkType PerkType => RoguelikePerkType.PostReelAdrenaline;
        public bool NeedsTick => remainingTimer > 0f;
        public float RemainingTimer => remainingTimer;

        public PostReelAdrenalineEffect(WorldSpeedController speedController, DeliveryProgressTracker progressTracker)
        {
            this.speedController = speedController;
            this.progressTracker = progressTracker;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            isActive = newLevel > 0;
            durationSeconds = Mathf.Max(0f, primaryValue);
            speedBoostPercent = secondaryValue > 0f ? secondaryValue : 20f;
        }

        public void HandleReelCompleted()
        {
            if (!isActive || durationSeconds <= 0f) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DeliveryActive) return;

            remainingTimer = durationSeconds;
            speedController?.SetAdrenalineBonusPercent(speedBoostPercent);
            progressTracker?.SetTimerRateMultiplier(AdrenalineTimerScale);
            Debug.Log($"<color=#FBBF24>[PostReelAdrenaline]</color> Adrenaline surge! +{speedBoostPercent:0}% speed & {AdrenalineTimerScale:0.0}x timer for {durationSeconds:0.#}s.");
        }

        public void Tick(float deltaTime)
        {
            if (remainingTimer <= 0f) return;
            if (PauseController.Instance != null && PauseController.Instance.IsPaused) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DeliveryActive)
            {
                ClearBuff();
                return;
            }

            remainingTimer -= deltaTime;
            if (remainingTimer <= 0f)
            {
                ClearBuff();
            }
        }

        public void OnDeliveryStarted()
        {
            ClearBuff();
        }

        public void OnDeliveryEnded()
        {
            ClearBuff();
        }

        public void OnReset()
        {
            isActive = false;
            durationSeconds = 0f;
            speedBoostPercent = 0f;
            ClearBuff();
        }

        private void ClearBuff()
        {
            remainingTimer = 0f;
            speedController?.SetAdrenalineBonusPercent(0f);
            progressTracker?.SetTimerRateMultiplier(1f);
        }
    }

    public sealed class VipExpressEffect : IRunPerkEffect
    {
        private readonly RunProgressionManager progressionManager;
        private bool isActive;
        private float thresholdPercent = 35f;

        public RoguelikePerkType PerkType => RoguelikePerkType.VipExpress;

        public VipExpressEffect(RunProgressionManager progressionManager)
        {
            this.progressionManager = progressionManager;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            isActive = newLevel > 0;
            thresholdPercent = primaryValue > 0f ? primaryValue : 35f;
        }

        public void HandleDeliveryTargetReached(DeliveryOrder order, bool isOvertime, float elapsedSeconds)
        {
            if (!isActive || progressionManager == null) return;

            float timeLimit = order != null ? order.TimeLimit : 45f;
            if (RunPerkRules.IsVipExpressEligible(isOvertime, elapsedSeconds, timeLimit, thresholdPercent))
            {
                Debug.Log("<color=#A855F7>[VipExpress]</color> Fast delivery bonus triggered: 2x TimeTip + 1 full reel XP burst!");
                progressionManager.GrantReelXpBurst(1f);
            }
        }

        public void OnReset()
        {
            isActive = false;
            thresholdPercent = 35f;
        }
    }
}

