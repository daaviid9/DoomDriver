using UnityEngine;

public enum ObstacleType { Car, Barricade, Edge }

public class ObstacleData : MonoBehaviour
{
    public ObstacleType obstacleType;
    
    // Basic damage (if not overridden by player script)
    public int damageAmount = 100;

    [Header("Perk Interaction")]
    [Tooltip("When true, this obstacle resists the Cone Crusher perk even if it is not a Car.")]
    [SerializeField] private bool preventConeCrusher = false;

    public bool IsCrushableNonTraffic => obstacleType != ObstacleType.Car && !preventConeCrusher;

    /// <summary>Obstacles spawned together (e.g. a barricade wall) share one id.</summary>
    public int SpawnGroupId { get; private set; }

    /// <summary>Half-width of the hit collider on X, measured at spawn.</summary>
    public float LateralHalfExtent { get; private set; } = 1f;

    /// <summary>Half-length of the hit collider on Z, measured at spawn.</summary>
    public float LongitudinalHalfExtent { get; private set; } = 1f;

    /// <summary>Hit-collider center relative to the transform pivot (prefab pivots are not always centered).</summary>
    public Vector3 ColliderCenterOffset { get; private set; }

    /// <summary>World-space center of the hit collider, without querying the collider.</summary>
    public Vector3 ColliderCenter => transform.position + ColliderCenterOffset;

    public void SetSpawnInfo(int spawnGroupId, Vector3 colliderHalfExtents, Vector3 colliderCenterOffset)
    {
        SpawnGroupId = spawnGroupId;
        LateralHalfExtent = colliderHalfExtents.x;
        LongitudinalHalfExtent = colliderHalfExtents.z;
        ColliderCenterOffset = colliderCenterOffset;
    }

    [Header("Audio")]
    public AudioClip engineLoop;
    [Range(0f, 1f)]
    public float engineVolume = 0.1f;
}
