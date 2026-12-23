using UnityEngine;
using DoomDriver.Progression;

/// <summary>
/// Detects collisions with road obstacles, applies damage to VehicleHealth,
/// requests speed penalties from WorldSpeedController, and fires collision events.
/// Strictly decoupled from VFX particles, animations, and audio.
/// </summary>
public class VehicleCollisionHandler : MonoBehaviour
{
    [Header("Default Damage by Category")]
    [Tooltip("Damage of a full-speed crash into traffic.")]
    [SerializeField] private int carDamage = 100;
    [SerializeField] private int barricadeDamage = 30;
    [Tooltip("Reduced damage applied to subsequent cones/barriers hit inside the same roadwork site.")]
    [SerializeField, Min(0)] private int repeatBarricadeDamage = 10;
    [SerializeField] private int edgeDamage = 15;

    [Header("Traffic Damage by Closing Speed")]
    [Tooltip("Damage of a gentle bump into a car, at or below Low Impact Speed.")]
    [SerializeField] private int minCarDamage = 25;
    [SerializeField, Min(0f)] private float lowImpactSpeed = 5f;
    [Tooltip("Closing speed from which a crash deals the full Car Damage.")]
    [SerializeField, Min(0f)] private float highImpactSpeed = 15f;

    [Header("Speed penalty")]
    [SerializeField] private int smallPenalty = 4;
    [SerializeField] private int highPenalty = 7;
    [SerializeField, Min(0)] private int repeatBarricadePenalty = 2;

    [Header("Side Boundaries")]
    [Tooltip("When enabled, hitting the left/right road edge or sidewalk applies curb bounce, crash feedback, and slowdown. Disable for forgiving side boundaries. Clutter lying at the curb always hurts.")]
    [SerializeField] private bool enableSideBoundaryDamage = false;

    public bool EnableSideBoundaryDamage => enableSideBoundaryDamage;

    public void SetSideBoundaryDamageEnabled(bool enabled)
    {
        enableSideBoundaryDamage = enabled;
    }

    private const int NoGroup = 0;

    private VehicleHealth health;
    private VehicleMovement movement;
    private int lastHitGroupId = NoGroup;

    /// <summary>
    /// Event fired when a minor obstacle (e.g. cone/curb) is hit.
    /// VehicleVFX listens to this to trigger the hop/bump animation.
    /// </summary>
    public event System.Action OnObstacleBump;

    /// <summary>
    /// Event fired on any obstacle collision. Passes (obstacleType, damage).
    /// </summary>
    public event System.Action<ObstacleType, int> OnObstacleHit;

    /// <summary>
    /// Event fired when Cone Crusher shatters a non-traffic obstacle with zero damage or slowdown.
    /// </summary>
    public event System.Action<ObstacleType> OnObstacleShattered;

    private void Awake()
    {
        if (health == null) health = GetComponent<VehicleHealth>();
        movement = GetComponent<VehicleMovement>();
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted += HandleDeliveryStarted;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
        }
    }

    private void HandleDeliveryStarted()
    {
        lastHitGroupId = NoGroup;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Obstacle")) return;

        ObstacleData data = other.GetComponent<ObstacleData>();
        // Without ObstacleData it is part of the road edge, not something that was spawned.
        if (data == null && !enableSideBoundaryDamage) return;

        int damage = edgeDamage;
        ObstacleType type = ObstacleType.Edge;
        bool isRepeatBarricade = false;

        if (data != null)
        {
            type = data.obstacleType;

            // The player cannot steer during a scripted turn (or the brief exit hand-off), so traffic collisions stay disabled here.
            if (type == ObstacleType.Car && movement != null && (movement.IsTurnManeuverActive || movement.IsInPostTurnGrace)) return;

            switch (type)
            {
                case ObstacleType.Car:
                    float ownSpeed = WorldSpeedController.Instance != null ? WorldSpeedController.Instance.CurrentSpeed : 0f;
                    damage = CollisionDamageRules.ScaleByClosingSpeed(
                        ownSpeed - data.ForwardSpeed, lowImpactSpeed, highImpactSpeed, minCarDamage, carDamage);
                    break;
                case ObstacleType.Barricade:
                    isRepeatBarricade = data.SpawnGroupId != NoGroup && data.SpawnGroupId == lastHitGroupId;
                    damage = CollisionDamageRules.ResolveBarricadeDamage(data.SpawnGroupId, lastHitGroupId, barricadeDamage, repeatBarricadeDamage);
                    break;
                case ObstacleType.Edge:
                    damage = edgeDamage;
                    break;
                default:
                    damage = data.damageAmount;
                    break;
            }
        }

        // Cone Crusher: non-traffic obstacles shatter harmlessly with zero HP loss and zero slowdown
        bool canCrush = RunProgressionManager.Instance != null
            && RunProgressionManager.Instance.HasPerk(RoguelikePerkType.ConeCrusher)
            && (data == null || data.IsCrushableNonTraffic);
        if (canCrush)
        {
            OnObstacleShattered?.Invoke(type);
            Remove(other, data);
            return;
        }

        if (type == ObstacleType.Barricade && data != null) lastHitGroupId = data.SpawnGroupId;

        // Resolve damage/shield before applying speed penalty so Bumper Armor prevents slowdown too
        if (health != null)
        {
            VehicleHealth.CollisionDamageOutcome outcome = health.TryApplyCollisionDamage(damage);
            if (outcome == VehicleHealth.CollisionDamageOutcome.AbsorbedByShield)
            {
                Remove(other, data);
                return;
            }
        }

        // Apply speed penalties via WorldSpeedController
        if (damage >= 50)
        {
            if (WorldSpeedController.Instance != null)
            {
                WorldSpeedController.Instance.ApplySpeedPenalty(smallPenalty);
            }
        }
        else
        {
            OnObstacleBump?.Invoke();

            if (WorldSpeedController.Instance != null)
            {
                WorldSpeedController.Instance.ApplySpeedPenalty(isRepeatBarricade ? repeatBarricadePenalty : highPenalty);
            }
        }

        // Fire collision event
        OnObstacleHit?.Invoke(type, damage);

        Remove(other, data);
    }

    private static void Remove(Collider other, ObstacleData data)
    {
        if (data != null) data.Despawn();
        else Destroy(other.gameObject);
    }
}
