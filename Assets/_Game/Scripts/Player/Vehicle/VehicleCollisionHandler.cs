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
    [SerializeField] private int carDamage = 40;
    [SerializeField] private int barricadeDamage = 30;
    [SerializeField] private int edgeDamage = 15;

    [Header("Speed penalty")]
    [SerializeField] private int smallPenalty = 4;
    [SerializeField] private int highPenalty = 7;

    [Header("Side Boundaries")]
    [Tooltip("When enabled, hitting the left/right road edge or sidewalk applies curb bounce, crash feedback, and edge damage. Disable for forgiving side boundaries.")]
    [SerializeField] private bool enableSideBoundaryDamage = false;

    public bool EnableSideBoundaryDamage => enableSideBoundaryDamage;

    public void SetSideBoundaryDamageEnabled(bool enabled)
    {
        enableSideBoundaryDamage = enabled;
    }

    private VehicleHealth health;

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
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Obstacle")) return;

        ObstacleData data = other.GetComponent<ObstacleData>();
        int damage = edgeDamage;
        ObstacleType type = ObstacleType.Edge;

        if (data != null)
        {
            type = data.obstacleType;
            switch (type)
            {
                case ObstacleType.Car:
                    damage = carDamage;
                    break;
                case ObstacleType.Barricade:
                    damage = barricadeDamage;
                    break;
                case ObstacleType.Edge:
                    damage = edgeDamage;
                    break;
                default:
                    damage = data.damageAmount;
                    break;
            }
        }

        // Ignore side/curb edge collisions when side boundary damage is disabled
        if (type == ObstacleType.Edge && !enableSideBoundaryDamage)
        {
            return;
        }

        // Cone Crusher: non-traffic obstacles shatter harmlessly with zero HP loss and zero slowdown
        bool canCrush = RunProgressionManager.Instance != null
            && RunProgressionManager.Instance.HasPerk(RoguelikePerkType.ConeCrusher)
            && (data == null || data.IsCrushableNonTraffic);
        if (canCrush)
        {
            OnObstacleShattered?.Invoke(type);
            Destroy(other.gameObject);
            return;
        }

        // Resolve damage/shield before applying speed penalty so Bumper Armor prevents slowdown too
        if (health != null)
        {
            VehicleHealth.CollisionDamageOutcome outcome = health.TryApplyCollisionDamage(damage);
            if (outcome == VehicleHealth.CollisionDamageOutcome.AbsorbedByShield)
            {
                Destroy(other.gameObject);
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
                WorldSpeedController.Instance.ApplySpeedPenalty(highPenalty);
            }
        }

        // Fire collision event
        OnObstacleHit?.Invoke(type, damage);

        // Destroy the obstacle GameObject
        Destroy(other.gameObject);
    }
}
