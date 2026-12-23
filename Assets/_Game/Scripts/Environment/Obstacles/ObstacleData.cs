using System;
using UnityEngine;

public enum ObstacleType { Car, Barricade, Edge }

/// <summary>Where ObstacleSpawner may use a static prop. Set on the prefab.</summary>
[Flags]
public enum ObstaclePlacement
{
    None = 0,
    /// <summary>Small clutter at the curb.</summary>
    Gutter = 1,
    /// <summary>Large prop that closes a lane in roadworks.</summary>
    LaneBlocker = 2,
    /// <summary>Small marker (cone) between the lane blockers of roadworks.</summary>
    LaneMarker = 4,
    /// <summary>Warning sign, placed first in front of roadworks.</summary>
    WarningSign = 8
}

/// <summary>
/// Anything on the road the player can hit: static props and traffic cars. Holds the measured hitbox, the spawn
/// identity and the current speed that collisions and near-misses need.
/// </summary>
public class ObstacleData : MonoBehaviour
{
    private const float FallbackHalfExtent = 1f;
    private static int nextSpawnId = 1;

    public ObstacleType obstacleType;

    // Basic damage (if not overridden by player script)
    public int damageAmount = 100;

    [Header("Placement (static props)")]
    [SerializeField] private ObstaclePlacement placement = ObstaclePlacement.None;

    [Header("Perk Interaction")]
    [Tooltip("When true, this obstacle resists the Cone Crusher perk even if it is not a Car.")]
    [SerializeField] private bool preventConeCrusher = false;

    [Header("Audio")]
    public AudioClip engineLoop;
    [Range(0f, 1f)]
    public float engineVolume = 0.1f;

    public ObstaclePlacement Placement => placement;

    public bool IsCrushableNonTraffic => obstacleType != ObstacleType.Car && !preventConeCrusher;

    /// <summary>Obstacles spawned together (e.g. one roadwork site) share one id.</summary>
    public int SpawnGroupId { get; private set; }

    /// <summary>Unique per spawn, so a recycled car is never mistaken for its previous life.</summary>
    public int SpawnId { get; private set; }

    /// <summary>Speed in the player's driving direction (m/s). 0 for static obstacles.</summary>
    public float ForwardSpeed { get; set; }

    /// <summary>Half-width of the hit collider on X, measured at spawn.</summary>
    public float LateralHalfExtent { get; private set; } = FallbackHalfExtent;

    /// <summary>Half-length of the hit collider on Z, measured at spawn.</summary>
    public float LongitudinalHalfExtent { get; private set; } = FallbackHalfExtent;

    /// <summary>Hit-collider center relative to the transform pivot (prefab pivots are not always centered).</summary>
    public Vector3 ColliderCenterOffset { get; private set; }

    /// <summary>World-space center of the hit collider, without querying the collider.</summary>
    public Vector3 ColliderCenter => transform.position + ColliderCenterOffset;

    /// <summary>Raised instead of destroying the object when a pool owns it.</summary>
    public event Action<ObstacleData> OnDespawnRequested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSpawnIds() => nextSpawnId = 1;

    /// <summary>Marks the start of a new life on the road.</summary>
    public void BeginSpawn(int spawnGroupId)
    {
        SpawnGroupId = spawnGroupId;
        SpawnId = nextSpawnId++;
        ForwardSpeed = 0f;
    }

    /// <summary>
    /// Measures the root hit colliders, the same ones VehicleCollisionHandler reacts to. Call once while the
    /// object is active and unrotated, so per-frame systems never query components.
    /// </summary>
    public void MeasureColliders()
    {
        Collider[] colliders = GetComponents<Collider>();
        if (colliders.Length == 0) return;

        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++)
        {
            bounds.Encapsulate(colliders[i].bounds);
        }
        if (bounds.extents.x <= 0.01f) return;

        LateralHalfExtent = bounds.extents.x;
        LongitudinalHalfExtent = bounds.extents.z;
        ColliderCenterOffset = bounds.center - transform.position;
    }

    /// <summary>Takes the obstacle off the road: back to its pool, or destroyed when nobody owns it.</summary>
    public void Despawn()
    {
        if (OnDespawnRequested != null) OnDespawnRequested.Invoke(this);
        else Destroy(gameObject);
    }
}
