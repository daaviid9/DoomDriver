using System;
using DoomDriver.Environment;
using UnityEngine;

namespace DoomDriver.Progression
{
    public sealed class FastForwardAlgorithmEffect : IRunPerkEffect
    {
        private readonly ReelsManager reelsManager;

        public RoguelikePerkType PerkType => RoguelikePerkType.FastForwardAlgorithm;

        public FastForwardAlgorithmEffect(ReelsManager reelsManager)
        {
            this.reelsManager = reelsManager;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            if (reelsManager == null) return;
            reelsManager.SetDurationScale(RunPerkRules.GetEffectiveReelDurationScale(primaryValue));
        }

        public void OnReset()
        {
            if (reelsManager == null) return;
            reelsManager.SetDurationScale(1f);
        }
    }

    public sealed class AlgorithmOverdriveEffect : IRunPerkEffect
    {
        private readonly ReelsManager reelsManager;

        public RoguelikePerkType PerkType => RoguelikePerkType.AlgorithmOverdrive;

        public AlgorithmOverdriveEffect(ReelsManager reelsManager)
        {
            this.reelsManager = reelsManager;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            if (reelsManager == null) return;
            reelsManager.SetStreakMultipliers(RunPerkRules.AlgorithmOverdriveStreakMultipliers);
            reelsManager.SetStreakReleaseGraceSeconds(Mathf.Max(0f, primaryValue));
        }

        public void OnReset()
        {
            if (reelsManager == null) return;
            reelsManager.SetStreakMultipliers(reelsManager.DefaultStreakMultipliers);
            reelsManager.SetStreakReleaseGraceSeconds(reelsManager.DefaultStreakReleaseGraceSeconds);
        }
    }

    public sealed class HeavyFootEffect : IRunPerkEffect
    {
        private readonly WorldSpeedController speedController;

        public RoguelikePerkType PerkType => RoguelikePerkType.HeavyFoot;

        public HeavyFootEffect(WorldSpeedController speedController)
        {
            this.speedController = speedController;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            if (speedController == null) return;
            speedController.SetHeavyFootBonusPercent(primaryValue);
        }

        public void OnReset()
        {
            if (speedController == null) return;
            speedController.SetHeavyFootBonusPercent(0f);
        }
    }

    public sealed class ReinforcedFrameEffect : IRunPerkEffect
    {
        private readonly VehicleHealth vehicleHealth;
        private int lastAppliedLevel;

        public RoguelikePerkType PerkType => RoguelikePerkType.ReinforcedFrame;

        public ReinforcedFrameEffect(VehicleHealth vehicleHealth)
        {
            this.vehicleHealth = vehicleHealth;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            if (vehicleHealth == null) return;

            vehicleHealth.SetBonusMaxHealth(Mathf.RoundToInt(primaryValue));

            if (newLevel > lastAppliedLevel)
            {
                int healAmount = Mathf.RoundToInt(secondaryValue);
                if (healAmount > 0)
                {
                    vehicleHealth.Heal(healAmount);
                }
            }

            lastAppliedLevel = newLevel;
        }

        public void OnReset()
        {
            lastAppliedLevel = 0;
            if (vehicleHealth == null) return;
            vehicleHealth.SetBonusMaxHealth(0);
        }
    }

    public sealed class BumperArmorEffect : IRunPerkEffect
    {
        private readonly VehicleHealth vehicleHealth;

        public RoguelikePerkType PerkType => RoguelikePerkType.BumperArmor;

        public BumperArmorEffect(VehicleHealth vehicleHealth)
        {
            this.vehicleHealth = vehicleHealth;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            if (vehicleHealth == null) return;
            int shields = Mathf.Max(newLevel, Mathf.RoundToInt(primaryValue));
            vehicleHealth.SetPerkShieldCapacity(shields);
        }

        public void OnReset()
        {
            if (vehicleHealth == null) return;
            vehicleHealth.SetPerkShieldCapacity(0);
        }
    }

    public sealed class RainXWindshieldEffect : IRunPerkEffect
    {
        private readonly VehicleWindshieldWeather windshieldWeather;
        private readonly WindshieldRainEffect rainEffect;

        public RoguelikePerkType PerkType => RoguelikePerkType.RainXWindshield;

        public RainXWindshieldEffect(VehicleWindshieldWeather windshieldWeather, WindshieldRainEffect rainEffect)
        {
            this.windshieldWeather = windshieldWeather;
            this.rainEffect = rainEffect;
        }

        public void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue)
        {
            windshieldWeather?.SetPerkRainOcclusionMultiplier(0f);
            rainEffect?.SetWindshieldDropletMultiplier(0f);
        }

        public void OnReset()
        {
            windshieldWeather?.SetPerkRainOcclusionMultiplier(1f);
            rainEffect?.SetWindshieldDropletMultiplier(1f);
        }
    }
}

