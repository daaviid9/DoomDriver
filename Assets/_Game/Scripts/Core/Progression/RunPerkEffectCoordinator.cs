using System.Collections.Generic;
using DoomDriver.Economy;
using DoomDriver.Environment;
using UnityEngine;

namespace DoomDriver.Progression
{
    /// <summary>
    /// Coordinates reactive and stateful roguelike Algorithm Perk effects cleanly via IRunPerkEffect strategies.
    /// Lives alongside RunProgressionManager under Managers; keeps RunProgressionManager pure and free of gameplay coupling.
    /// </summary>
    public class RunPerkEffectCoordinator : MonoBehaviour
    {
        [Header("Scene References (Optional - Auto-Resolved Once)")]
        [SerializeField] private RunProgressionManager progressionManager;
        [SerializeField] private ReelsManager reelsManager;
        [SerializeField] private VehicleHealth vehicleHealth;
        [SerializeField] private WorldSpeedController speedController;
        [SerializeField] private DeliveryProgressTracker progressTracker;
        [SerializeField] private VehicleWindshieldWeather windshieldWeather;
        [SerializeField] private WindshieldRainEffect windshieldRainEffect;

        private readonly Dictionary<RoguelikePerkType, IRunPerkEffect> effects = new Dictionary<RoguelikePerkType, IRunPerkEffect>();
        private readonly List<ITickablePerkEffect> tickableEffects = new List<ITickablePerkEffect>();
        private readonly List<IDeliveryLifecyclePerkEffect> deliveryLifecycleEffects = new List<IDeliveryLifecyclePerkEffect>();

        private MonetizedBrainrotEffect monetizedBrainrotEffect;
        private PostReelAdrenalineEffect postReelAdrenalineEffect;
        private VipExpressEffect vipExpressEffect;

        private bool effectsInitialized;
        private bool subscribed;

        private void Awake()
        {
            ResolveDependencies();
            BuildEffects();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            BuildEffects();
            Subscribe();
        }

        private void Start()
        {
            ResolveDependencies();
            BuildEffects();
            Subscribe();
            SyncOwnedPerks();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (tickableEffects.Count == 0) return;

            float dt = Time.deltaTime;
            for (int i = 0; i < tickableEffects.Count; i++)
            {
                if (tickableEffects[i].NeedsTick)
                {
                    tickableEffects[i].Tick(dt);
                }
            }
        }

        private void ResolveDependencies()
        {
            if (progressionManager == null) progressionManager = GetComponent<RunProgressionManager>() ?? RunProgressionManager.Instance;
            if (reelsManager == null) reelsManager = FindFirstObjectByType<ReelsManager>();
            if (vehicleHealth == null) vehicleHealth = FindFirstObjectByType<VehicleHealth>();
            if (speedController == null) speedController = WorldSpeedController.Instance ?? FindFirstObjectByType<WorldSpeedController>();
            if (progressTracker == null) progressTracker = DeliveryProgressTracker.Instance ?? FindFirstObjectByType<DeliveryProgressTracker>();
            if (windshieldWeather == null) windshieldWeather = FindFirstObjectByType<VehicleWindshieldWeather>();
            if (windshieldRainEffect == null) windshieldRainEffect = FindFirstObjectByType<WindshieldRainEffect>();
        }

        private void BuildEffects()
        {
            if (effectsInitialized) return;

            RegisterEffect(new FastForwardAlgorithmEffect(reelsManager));
            RegisterEffect(new AlgorithmOverdriveEffect(reelsManager));
            RegisterEffect(new HeavyFootEffect(speedController));
            RegisterEffect(new ReinforcedFrameEffect(vehicleHealth));
            RegisterEffect(new BumperArmorEffect(vehicleHealth));
            RegisterEffect(new RainXWindshieldEffect(windshieldWeather, windshieldRainEffect));

            monetizedBrainrotEffect = new MonetizedBrainrotEffect();
            RegisterEffect(monetizedBrainrotEffect);

            postReelAdrenalineEffect = new PostReelAdrenalineEffect(speedController, progressTracker);
            RegisterEffect(postReelAdrenalineEffect);

            vipExpressEffect = new VipExpressEffect(progressionManager);
            RegisterEffect(vipExpressEffect);

            effectsInitialized = true;
        }

        private void RegisterEffect(IRunPerkEffect effect)
        {
            effects[effect.PerkType] = effect;

            if (effect is ITickablePerkEffect tickable)
            {
                tickableEffects.Add(tickable);
            }

            if (effect is IDeliveryLifecyclePerkEffect lifecycle)
            {
                deliveryLifecycleEffects.Add(lifecycle);
            }
        }

        private void Subscribe()
        {
            if (subscribed) return;

            if (progressionManager != null)
            {
                progressionManager.OnPerkAcquired += HandlePerkAcquired;
                progressionManager.OnProgressionReset += HandleProgressionReset;
            }

            if (reelsManager != null)
            {
                reelsManager.OnReelCompleted += HandleReelCompleted;
            }

            if (progressTracker != null)
            {
                progressTracker.OnTargetDistanceReached += HandleTargetDistanceReached;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryStarted += HandleDeliveryStarted;
                GameManager.Instance.OnDeliveryCompleted += HandleDeliveryEnded;
                GameManager.Instance.OnDeliveryFailed += HandleDeliveryEnded;
                GameManager.Instance.OnOrderSelectionStarted += HandleDeliveryEnded;
            }

            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;

            if (progressionManager != null)
            {
                progressionManager.OnPerkAcquired -= HandlePerkAcquired;
                progressionManager.OnProgressionReset -= HandleProgressionReset;
            }

            if (reelsManager != null)
            {
                reelsManager.OnReelCompleted -= HandleReelCompleted;
            }

            if (progressTracker != null)
            {
                progressTracker.OnTargetDistanceReached -= HandleTargetDistanceReached;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
                GameManager.Instance.OnDeliveryCompleted -= HandleDeliveryEnded;
                GameManager.Instance.OnDeliveryFailed -= HandleDeliveryEnded;
                GameManager.Instance.OnOrderSelectionStarted -= HandleDeliveryEnded;
            }

            subscribed = false;
        }

        private void SyncOwnedPerks()
        {
            if (progressionManager == null || progressionManager.OwnedPerks == null) return;

            foreach (var kvp in progressionManager.OwnedPerks)
            {
                if (kvp.Value > 0)
                {
                    HandlePerkAcquired(kvp.Key, kvp.Value);
                }
            }
        }

        private void HandlePerkAcquired(RoguelikePerkType perkType, int newLevel)
        {
            if (!effects.TryGetValue(perkType, out IRunPerkEffect effect) || progressionManager == null)
                return;

            float primary = progressionManager.GetPerkValue(perkType);
            float secondary = progressionManager.GetPerkSecondaryValue(perkType);
            effect.OnPerkLevelChanged(newLevel, primary, secondary);
        }

        private void HandleProgressionReset()
        {
            foreach (var kvp in effects)
            {
                kvp.Value.OnReset();
            }
        }

        private void HandleReelCompleted(bool withoutInterruption)
        {
            monetizedBrainrotEffect?.HandleReelCompleted();
            postReelAdrenalineEffect?.HandleReelCompleted();
        }

        private void HandleTargetDistanceReached(DeliveryOrder order, bool isOvertime, float overtimePenalty, float elapsedSeconds)
        {
            monetizedBrainrotEffect?.HandleDeliveryCompleted();
            vipExpressEffect?.HandleDeliveryTargetReached(order, isOvertime, elapsedSeconds);
        }

        private void HandleDeliveryStarted()
        {
            for (int i = 0; i < deliveryLifecycleEffects.Count; i++)
            {
                deliveryLifecycleEffects[i].OnDeliveryStarted();
            }
        }

        private void HandleDeliveryEnded()
        {
            for (int i = 0; i < deliveryLifecycleEffects.Count; i++)
            {
                deliveryLifecycleEffects[i].OnDeliveryEnded();
            }
        }
    }
}

