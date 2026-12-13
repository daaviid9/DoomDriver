using UnityEngine;

public enum ObstacleType { Car, Barricade, Edge }

public class ObstacleData : MonoBehaviour
{
    public ObstacleType obstacleType;
    
    // Basic damage (if not overridden by player script)
    public int damageAmount = 100;

    /// <summary>Obstacles spawned together (e.g. a barricade wall) share one id.</summary>
    public int SpawnGroupId { get; private set; }

    /// <summary>Half-width of the hit collider on X, measured at spawn.</summary>
    public float LateralHalfExtent { get; private set; } = 1f;

    /// <summary>Hit-collider center relative to the transform pivot (prefab pivots are not always centered).</summary>
    public Vector3 ColliderCenterOffset { get; private set; }

    /// <summary>World-space center of the hit collider, without querying the collider.</summary>
    public Vector3 ColliderCenter => transform.position + ColliderCenterOffset;

    public void SetSpawnInfo(int spawnGroupId, float lateralHalfExtent, Vector3 colliderCenterOffset)
    {
        SpawnGroupId = spawnGroupId;
        LateralHalfExtent = lateralHalfExtent;
        ColliderCenterOffset = colliderCenterOffset;
    }

    [Header("Audio")]
    public AudioClip engineLoop;
    [Range(0f, 1f)]
    public float engineVolume = 0.1f;
}
